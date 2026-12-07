using BebinEnterprise.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BebinEnterprise.API.Configuration;

public static class PlatformBootstrap
{
    public static async Task RunAsync(IServiceProvider services, string email)
    {
        var password = Environment.GetEnvironmentVariable("BEBIN_BOOTSTRAP_PASSWORD") ?? throw new InvalidOperationException("Use the operator bootstrap script with a secure password argument.");
        if (password.Length is < 12 or > 128 || !System.Net.Mail.MailAddress.TryCreate(email, out _)) throw new InvalidOperationException("Check the bootstrap email/password requirements.");
        using var scope = services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ControlDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<EnterpriseUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        await using var transaction = await database.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        if (await database.UserRoles.AnyAsync()) throw new InvalidOperationException("A platform administrator already exists. Bootstrap is one-time only.");
        if (await users.FindByEmailAsync(email) is not null) throw new InvalidOperationException("Bootstrap requires a new operator account.");
        if (!await roles.RoleExistsAsync("SuperAdmin")) AuthService.Require(await roles.CreateAsync(new IdentityRole<Guid> { Id = Guid.NewGuid(), Name = "SuperAdmin" }));
        var user = new EnterpriseUser { Id = Guid.NewGuid(), UserName = email, Email = email, EmailConfirmed = true };
        AuthService.Require(await users.CreateAsync(user, password));
        AuthService.Require(await users.AddToRoleAsync(user, "SuperAdmin"));
        database.SecurityEvents.Add(new SecurityEvent { UserId = user.Id, Action = "platform.bootstrap", Subject = "Operator-provisioned administrator" });
        await database.SaveChangesAsync(); await transaction.CommitAsync();
        Console.WriteLine("Platform administrator created. Sign in and configure MFA immediately.");
    }
}
