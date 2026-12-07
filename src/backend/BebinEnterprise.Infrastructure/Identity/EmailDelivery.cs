using System.Net;
using System.Text.Json;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MimeKit;

namespace BebinEnterprise.Infrastructure.Identity;

public sealed record EmailPayload(string To, string Subject, string Link);
public sealed class EmailQueue(ControlDbContext database, IDataProtectionProvider protection, AuthOptions options)
{
    public void Enqueue(string email, string subject, string route, IDictionary<string, string> values)
    {
        var fragment = string.Join('&', values.Select(pair => $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value)}"));
        // Tokens are placed in a URL fragment, never in server request/access logs or Referer headers.
        var message = new EmailPayload(email, subject, $"{options.PublicOrigin}/{route}#{fragment}");
        database.EmailOutbox.Add(new EmailOutboxMessage { ProtectedPayload = protection.CreateProtector("Bebin.EmailOutbox.v1").Protect(JsonSerializer.Serialize(message)) });
    }
}

public sealed class EmailDispatcher(IServiceScopeFactory scopes, AuthOptions options, ILogger<EmailDispatcher> logger, IDataProtectionProvider protection) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await Deliver(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception) { logger.LogWarning("Email dispatch failed: {ExceptionType}", exception.GetType().Name); }
            try { await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
    private async Task Deliver(CancellationToken cancellation)
    {
        using var scope = scopes.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ControlDbContext>();
        EmailOutboxMessage? row;
        await using (var transaction = await database.Database.BeginTransactionAsync(cancellation))
        {
            var now = DateTimeOffset.UtcNow;
            row = await database.EmailOutbox.FromSql($"SELECT TOP(1) * FROM [control].[EmailOutbox] WITH (UPDLOCK, READPAST, ROWLOCK) WHERE [DeliveredAt] IS NULL AND [Attempts] < 8 AND [AvailableAt] <= {now} AND ([LeaseUntil] IS NULL OR [LeaseUntil] < {now}) ORDER BY [CreatedAt]").SingleOrDefaultAsync(cancellation);
            if (row is null) { await transaction.CommitAsync(cancellation); return; }
            row.LeaseUntil = now.AddMinutes(2); row.Attempts++;
            await database.SaveChangesAsync(cancellation); await transaction.CommitAsync(cancellation);
        }
        try
        {
            var payload = JsonSerializer.Deserialize<EmailPayload>(protection.CreateProtector("Bebin.EmailOutbox.v1").Unprotect(row.ProtectedPayload))!;
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress("BEBIN ENTERPRISE", options.FromEmail));
            message.To.Add(MailboxAddress.Parse(payload.To)); message.Subject = payload.Subject;
            message.Body = new TextPart("plain") { Text = $"{payload.Subject}\n\nOpen this link to continue:\n{payload.Link}\n\nIf you did not request this, ignore this email." };
            using var client = new SmtpClient { Timeout = 20000 };
            await client.ConnectAsync(options.SmtpHost, options.SmtpPort, options.SmtpTls ? SecureSocketOptions.StartTls : SecureSocketOptions.None, cancellation);
            if (options.SmtpUser is not null) await client.AuthenticateAsync(options.SmtpUser, options.SmtpPassword ?? throw new InvalidOperationException("SMTP credentials are incomplete."), cancellation);
            await client.SendAsync(new MailKit.SendRequest(message), cancellation); await client.DisconnectAsync(true, cancellation);
            row.DeliveredAt = DateTimeOffset.UtcNow;
        }
        catch (Exception exception) when (!cancellation.IsCancellationRequested)
        {
            row.AvailableAt = DateTimeOffset.UtcNow.AddSeconds(Math.Min(1800, Math.Pow(2, row.Attempts) * 5));
            logger.LogWarning("Email job {JobId} attempt {Attempt} failed: {ExceptionType}", row.Id, row.Attempts, exception.GetType().Name);
        }
        row.LeaseUntil = null; await database.SaveChangesAsync(cancellation);
    }
}
