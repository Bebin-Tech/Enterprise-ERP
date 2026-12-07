using System.Net;
using System.Net.Http.Json;
using BebinEnterprise.Application.Abstractions;
using BebinEnterprise.Application.Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BebinEnterprise.IntegrationTests;

public sealed class ApiFoundationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> factory;
    public ApiFoundationTests(WebApplicationFactory<Program> factory) => this.factory = factory.WithWebHostBuilder(builder => builder.UseEnvironment("Development"));

    [Fact]
    public async Task LivenessDoesNotRequireDatabaseQuery()
    {
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Contains("no-store", response.Headers.CacheControl!.ToString());
    }

    [Fact]
    public async Task ReadyAndStatusUseMigratedSqlServer()
    {
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready")).StatusCode);
        var status = await client.GetFromJsonAsync<SystemStatus>("/api/v1/system/status");
        Assert.NotNull(status);
        Assert.Equal("ready", status.DatabaseStatus);
        Assert.Equal("BEBIN ENTERPRISE", status.Product);
        Assert.True(status.CheckedAt > DateTimeOffset.UtcNow.AddMinutes(-1));
    }

    [Fact]
    public async Task DependencyFailureReturnsUnavailableWithoutInternalDetails()
    {
        using var unavailable = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IDatabaseReadiness>();
            services.AddScoped<IDatabaseReadiness, UnavailableDatabase>();
        }));
        using var client = unavailable.CreateClient();
        var response = await client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("traceId", body);
        Assert.DoesNotContain("secret-connection-value", body);
    }

    [Fact]
    public async Task UnknownRouteUsesProblemDetails()
    {
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/api/v1/does-not-exist");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task PublicEndpointsEnforceRateLimit()
    {
        using var isolated = factory.WithWebHostBuilder(_ => { });
        using var client = isolated.CreateClient();
        HttpResponseMessage? response = null;
        for (var request = 0; request < 61; request++)
        {
            response?.Dispose();
            response = await client.GetAsync("/api/v1/system/status");
        }
        using (response)
        {
            Assert.NotNull(response);
            Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
            Assert.NotNull(response.Headers.RetryAfter);
        }
    }

    [Fact]
    public async Task UntrustedOriginDoesNotReceiveCorsPermission()
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health/live");
        request.Headers.Add("Origin", "https://untrusted.example");
        using var response = await client.SendAsync(request);
        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task AuthenticationCommandsHaveTheirOwnDefaultRateLimit()
    {
        using var isolated = factory.WithWebHostBuilder(_ => { });
        using var client = isolated.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("Origin", "https://127.0.0.1:5173");
        var token = await client.GetFromJsonAsync<AuthFixture.Csrf>("/api/v1/auth/csrf");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN",token!.Token);
        for(var attempt=0;attempt<20;attempt++)
        {
            using var accepted = await client.PostAsJsonAsync("/api/v1/auth/forgot-password", new EmailRequest("unknown-rate-limit@fixture.example"));
            Assert.Equal(HttpStatusCode.Accepted,accepted.StatusCode);
        }
        using var rejected = await client.PostAsJsonAsync("/api/v1/auth/forgot-password",new EmailRequest("unknown-rate-limit@fixture.example"));
        Assert.Equal(HttpStatusCode.TooManyRequests,rejected.StatusCode);
    }

    [Fact]
    public async Task OpenApiIsAvailableInDevelopmentOnly()
    {
        using var development = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await development.GetAsync("/openapi/v1.json")).StatusCode);
        using var production = factory.WithWebHostBuilder(builder => builder.UseEnvironment("Production").UseSetting("Auth:SmtpTls", "true"));
        using var client = production.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/openapi/v1.json")).StatusCode);
    }

    private sealed class UnavailableDatabase : IDatabaseReadiness
    {
        public Task<bool> IsReadyAsync(CancellationToken cancellationToken) => throw new InvalidOperationException("secret-connection-value");
    }
}
