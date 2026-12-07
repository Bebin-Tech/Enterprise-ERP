using System.Reflection;
using System.Threading.RateLimiting;
using BebinEnterprise.API.Middleware;
using BebinEnterprise.Application.Abstractions;
using BebinEnterprise.Application.Contracts;
using BebinEnterprise.Infrastructure;
using FluentValidation;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog((context, configuration) => configuration.ReadFrom.Configuration(context.Configuration).WriteTo.Console());
var connection = builder.Configuration.GetConnectionString("SqlServer");
if (string.IsNullOrWhiteSpace(connection)) throw new InvalidOperationException("Configure ConnectionStrings__SqlServer using the development environment script or secret store.");
var readinessOptions = new ReadinessOptions(builder.Configuration.GetValue("Readiness:TimeoutSeconds", 5));
new ReadinessOptionsValidator().ValidateAndThrow(readinessOptions);
builder.Services.AddSingleton(readinessOptions);
builder.Services.AddValidatorsFromAssemblyContaining<ReadinessOptionsValidator>();
builder.Services.AddInfrastructure(connection);
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
    context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier);
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddOpenApi();
builder.Services.AddCors(options => options.AddPolicy("Development", policy =>
    policy.WithOrigins("http://127.0.0.1:5173", "http://localhost:5173").WithMethods("GET").WithHeaders("Content-Type")));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("public", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.OnRejected = async (context, cancellation) =>
    {
        context.HttpContext.Response.Headers.RetryAfter = "60";
        await Results.Problem(statusCode: 429, title: "Too many requests.").ExecuteAsync(context.HttpContext);
    };
});
var app = builder.Build();
app.UseExceptionHandler();
app.Use(async (context, next) =>
{
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    context.Response.Headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
    context.Response.Headers.CacheControl = "no-store";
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
