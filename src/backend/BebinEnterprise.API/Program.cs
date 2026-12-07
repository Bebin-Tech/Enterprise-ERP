using System.Reflection;
using System.Threading.RateLimiting;
using BebinEnterprise.API.Middleware;
using BebinEnterprise.Application.Abstractions;
using BebinEnterprise.Application.Contracts;
using BebinEnterprise.Infrastructure;
using FluentValidation;
using Serilog;
using BebinEnterprise.API.Authorization;
using BebinEnterprise.API.Controllers;
using BebinEnterprise.Infrastructure.Identity;
using Microsoft.AspNetCore.HttpOverrides;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.ConfigureKestrel(server => server.Limits.MaxRequestBodySize = 32768);
builder.Services.ConfigureHttpJsonOptions(json =>
{
    json.SerializerOptions.RespectNullableAnnotations = true;
    json.SerializerOptions.RespectRequiredConstructorParameters = true;
    json.SerializerOptions.UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow;
    json.SerializerOptions.MaxDepth = 16;
});
builder.Services.Configure<ForwardedHeadersOptions>(forwarded =>
{
    forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedFor;
    forwarded.ForwardLimit = 1;
    forwarded.KnownProxies.Add(System.Net.IPAddress.Loopback);
    forwarded.KnownProxies.Add(System.Net.IPAddress.IPv6Loopback);
    var proxyNetwork = builder.Configuration["Auth:TrustedProxyNetwork"];
    if (!string.IsNullOrWhiteSpace(proxyNetwork)) forwarded.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(proxyNetwork));
});
builder.Host.UseSerilog((context, configuration) => configuration.ReadFrom.Configuration(context.Configuration).WriteTo.Console());
var connection = builder.Configuration.GetConnectionString("SqlServer");
if (string.IsNullOrWhiteSpace(connection)) throw new InvalidOperationException("Configure ConnectionStrings__SqlServer using the development environment script or secret store.");
var readinessOptions = new ReadinessOptions(builder.Configuration.GetValue("Readiness:TimeoutSeconds", 5));
new ReadinessOptionsValidator().ValidateAndThrow(readinessOptions);
builder.Services.AddSingleton(readinessOptions);
builder.Services.AddValidatorsFromAssemblyContaining<ReadinessOptionsValidator>();
builder.Services.AddInfrastructure(connection);
var authOptions = builder.Configuration.GetSection("Auth").Get<AuthOptions>() ?? throw new InvalidOperationException("Configure the Auth section through local scripts or a secret store.");
if (!Uri.TryCreate(authOptions.PublicOrigin, UriKind.Absolute, out var publicOrigin) || publicOrigin.Scheme != "https") throw new InvalidOperationException("Authentication requires an HTTPS public origin.");
if (publicOrigin.AbsolutePath != "/" || publicOrigin.Query.Length != 0 || publicOrigin.Fragment.Length != 0 || authOptions.AllowedOrigins is null || !authOptions.AllowedOrigins.Contains(authOptions.PublicOrigin, StringComparer.Ordinal) || authOptions.AllowedOrigins.Any(origin => !Uri.TryCreate(origin,UriKind.Absolute,out var parsed) || parsed.Scheme != "https" || parsed.AbsolutePath != "/" || parsed.Query.Length != 0 || parsed.Fragment.Length != 0)) throw new InvalidOperationException("Configure explicit HTTPS origins without paths, query strings or fragments.");
if (string.IsNullOrWhiteSpace(authOptions.SmtpHost) || authOptions.SmtpPort is < 1 or > 65535 || !System.Net.Mail.MailAddress.TryCreate(authOptions.FromEmail,out _)) throw new InvalidOperationException("Configure a valid SMTP host, port and sender address.");
if (!builder.Environment.IsDevelopment() && !authOptions.SmtpTls) throw new InvalidOperationException("Production SMTP must require TLS.");
var controlConnection = builder.Configuration.GetConnectionString("Control") ?? throw new InvalidOperationException("Configure the separate control SQL connection.");
builder.Services.AddIdentityInfrastructure(controlConnection, authOptions);
var tokenIssuer = new TokenIssuer(authOptions);
builder.Services.AddSingleton(tokenIssuer);
builder.Services.AddEnterpriseAuthentication(authOptions, tokenIssuer);
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
    context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier);
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddCors(options => options.AddPolicy("Development", policy =>
    policy.WithOrigins(authOptions.AllowedOrigins).WithMethods("GET").WithHeaders("Content-Type", "Authorization")));
builder.Services.AddRateLimiter(options =>
{
    var publicLimit = builder.Configuration.GetValue("RateLimiting:PublicPermitLimit", 60);
    var authLimit = builder.Configuration.GetValue("RateLimiting:AuthPermitLimit", 20);
    if (publicLimit is < 1 or > 1000 || authLimit is < 1 or > 1000) throw new InvalidOperationException("Rate limit budgets must be between 1 and 1000 requests per minute.");
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("public", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = publicLimit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.AddPolicy("auth", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions { PermitLimit = authLimit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.OnRejected = async (context, cancellation) =>
    {
        context.HttpContext.Response.Headers.RetryAfter = "60";
        await Results.Problem(statusCode: 429, title: "Too many requests.").ExecuteAsync(context.HttpContext);
    };
});
var app = builder.Build();
if (args.Length == 2 && args[0] == "--bootstrap-admin")
{
    await BebinEnterprise.API.Configuration.PlatformBootstrap.RunAsync(app.Services, args[1]);
    return;
}
app.UseForwardedHeaders();
app.UseExceptionHandler();
app.Use(async (context, next) =>
{
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
    context.Response.Headers.CacheControl = "no-cache, no-store";
    context.Response.Headers.Pragma = "no-cache";
    await next(context);
});
app.UseStatusCodePages(async context =>
{
    await Results.Problem(statusCode: context.HttpContext.Response.StatusCode).ExecuteAsync(context.HttpContext);
});
if (!app.Environment.IsDevelopment()) { app.UseHsts(); app.UseHttpsRedirection(); }
if (app.Environment.IsDevelopment())
{
    app.UseCors("Development");
    app.MapOpenApi();
    app.UseWhen(context => context.Request.Path.StartsWithSegments("/swagger"), swagger =>
        swagger.Use(async (context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                context.Response.Headers.ContentSecurityPolicy = "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'none'";
                return Task.CompletedTask;
            });
            await next(context);
        }));
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "BEBIN ENTERPRISE v1"));
}
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapAuthenticationEndpoints();
app.MapTenantSecurityEndpoints();
app.MapGet("/health/live", () => Results.Ok(new { status = "healthy" })).WithName("Liveness");
app.MapGet("/health/ready", async (IDatabaseReadiness database, ReadinessOptions options, CancellationToken cancellation) =>
{
    var ready = await CheckReadiness(database, options, cancellation);
    return ready ? Results.Ok(new { status = "ready" }) : Results.Problem(statusCode: 503, title: "Database is not ready.");
}).WithName("Readiness").RequireRateLimiting("public");
app.MapGet("/api/v1/system/status", async (IDatabaseReadiness database, ReadinessOptions options, CancellationToken cancellation) =>
{
    var ready = await CheckReadiness(database, options, cancellation);
    var status = new SystemStatus("BEBIN ENTERPRISE", typeof(Program).Assembly.GetName().Version?.ToString() ?? "unknown", ready ? "ready" : "unavailable", DateTimeOffset.UtcNow);
    return Results.Json(status, statusCode: ready ? 200 : 503);
}).WithName("SystemStatus").RequireRateLimiting("public");
app.Run();

static async Task<bool> CheckReadiness(IDatabaseReadiness database, ReadinessOptions options, CancellationToken cancellation)
{
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
    timeout.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
    try { return await database.IsReadyAsync(timeout.Token); }
    catch (OperationCanceledException) when (!cancellation.IsCancellationRequested) { return false; }
    catch (Exception) when (!cancellation.IsCancellationRequested) { return false; }
}

public partial class Program;
