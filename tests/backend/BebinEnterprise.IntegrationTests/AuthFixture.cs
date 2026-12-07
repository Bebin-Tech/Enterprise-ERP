using System.Net.Http.Json;
using System.Security.Authentication;
using BebinEnterprise.Application.Contracts;
using BebinEnterprise.Infrastructure.Identity;
using BebinEnterprise.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BebinEnterprise.IntegrationTests;

[CollectionDefinition("Authentication")]
public sealed class AuthCollection : ICollectionFixture<AuthFixture>;

public sealed class AuthFixture : IAsyncLifetime
{
    // Explicit fictional test fixture; never seeded into the development application database.
    public const string Password = "T3st!SecurePassword2026";
    public WebApplicationFactory<Program> Factory { get; private set; } = null!;
    public string AdministratorConnection { get; private set; } = "";
    public string TenantConnection { get; private set; } = "";
    public string ControlConnection { get; private set; } = "";
    public Guid CompanyA { get; private set; }
    public Guid CompanyB { get; private set; }
    public Guid EmployeeId { get; private set; }
    public Guid AdminId { get; private set; }

    public async Task InitializeAsync()
    {
        var name = "BebinEnterprise_Phase3Tests_" + Guid.NewGuid().ToString("N");
        var root = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ConnectionStrings__SqlServer"))
        {
            InitialCatalog = name, UserID = "sa", Password = Environment.GetEnvironmentVariable("MSSQL_SA_PASSWORD")
        };
        AdministratorConnection = root.ConnectionString;
        await using (var control = new ControlDbContext(new DbContextOptionsBuilder<ControlDbContext>().UseSqlServer(AdministratorConnection, sql => sql.MigrationsHistoryTable("__ControlMigrationsHistory", "control")).Options)) await control.Database.MigrateAsync();
        await using (var tenant = new EnterpriseDbContext(new DbContextOptionsBuilder<EnterpriseDbContext>().UseSqlServer(AdministratorConnection, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "system")).Options)) await tenant.Database.MigrateAsync();
        await using (var sql = new SqlConnection(AdministratorConnection))
        {
            await sql.OpenAsync();
            await using var command = sql.CreateCommand();
            command.CommandText = """
                CREATE USER [bebin_control] FOR LOGIN [bebin_control];
                CREATE USER [bebin_app] FOR LOGIN [bebin_app];
                GRANT SELECT ON SCHEMA::[system] TO [bebin_app];
                GRANT SELECT,INSERT ON SCHEMA::[tenant] TO [bebin_app];
                GRANT DELETE ON [tenant].[UserRoles] TO [bebin_app];
                GRANT EXECUTE ON [control].[BumpAuthorizationVersion] TO [bebin_app];
                GRANT SELECT ON SCHEMA::[control] TO [bebin_control];
                GRANT INSERT ON [control].[SecurityEvents] TO [bebin_control];
                """;
            foreach (var table in new[] { "AspNetUsers", "AspNetRoles", "AspNetUserRoles", "AspNetUserClaims", "AspNetRoleClaims", "AspNetUserLogins", "AspNetUserTokens", "Companies", "Memberships", "SessionFamilies", "RefreshSessions", "EmailOutbox", "Invitations" }) command.CommandText += $"\nGRANT INSERT,UPDATE,DELETE ON [control].[{table}] TO [bebin_control];";
            await command.ExecuteNonQueryAsync();
        }
        root.UserID = "bebin_app"; root.Password = Environment.GetEnvironmentVariable("BEBIN_APP_PASSWORD"); TenantConnection = root.ConnectionString;
        root.UserID = "bebin_control"; root.Password = Environment.GetEnvironmentVariable("BEBIN_CONTROL_PASSWORD"); ControlConnection = root.ConnectionString;
        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.UseEnvironment("Development").UseSetting("ConnectionStrings:SqlServer", TenantConnection).UseSetting("ConnectionStrings:Control", ControlConnection).UseSetting("RateLimiting:AuthPermitLimit","500").UseSetting("RateLimiting:PublicPermitLimit","1000"));
        using var scope = Factory.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<ControlDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<EnterpriseUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        async Task<EnterpriseUser> AddUser(string email)
        {
            var user = new EnterpriseUser { Id = Guid.NewGuid(), UserName = email, Email = email, EmailConfirmed = true };
            AuthService.Require(await users.CreateAsync(user, Password)); return user;
        }
        var adminA = await AddUser("admin-a@auth-fixture.example"); AdminId = adminA.Id;
        var adminB = await AddUser("admin-b@auth-fixture.example");
        var employee = await AddUser("employee@auth-fixture.example"); EmployeeId = employee.Id;
        var platform = await AddUser("platform@auth-fixture.example");
        AuthService.Require(await roles.CreateAsync(new IdentityRole<Guid> { Id = Guid.NewGuid(), Name = "SuperAdmin" }));
        AuthService.Require(await users.AddToRoleAsync(platform, "SuperAdmin"));
        var a = new Company { Name = "Fixture Company A", Slug = "fixture-a", Status = "Active", Currency = "INR", TimeZone = "Asia/Kolkata" }; CompanyA = a.Id;
        var b = new Company { Name = "Fixture Company B", Slug = "fixture-b", Status = "Active", Currency = "INR", TimeZone = "Asia/Kolkata" }; CompanyB = b.Id;
        database.Companies.AddRange(a,b);
        database.Memberships.AddRange(new CompanyMembership { CompanyId = a.Id, UserId = adminA.Id, RoleCode = "CompanyAdmin" }, new CompanyMembership { CompanyId = b.Id, UserId = adminB.Id, RoleCode = "CompanyAdmin" }, new CompanyMembership { CompanyId = a.Id, UserId = employee.Id, RoleCode = "Employee" });
        await database.SaveChangesAsync();
    }
    public HttpClient Client(bool cookies = true)
    {
        var client = Factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), HandleCookies = cookies });
        client.DefaultRequestHeaders.Add("Origin", "https://127.0.0.1:5173"); return client;
    }
    public async Task<(Guid UserId, Guid MembershipId, string Email)> AddMember(string role = "Employee", Guid? company = null)
    {
        using var scope=Factory.Services.CreateScope();
        var users=scope.ServiceProvider.GetRequiredService<UserManager<EnterpriseUser>>();
        var database=scope.ServiceProvider.GetRequiredService<ControlDbContext>();
        var email=Guid.NewGuid().ToString("N")+"@auth-fixture.example";
        var user=new EnterpriseUser {Id=Guid.NewGuid(),UserName=email,Email=email,EmailConfirmed=true};
        AuthService.Require(await users.CreateAsync(user,Password));
        var membership=new CompanyMembership {CompanyId=company??CompanyA,UserId=user.Id,RoleCode=role};
        database.Memberships.Add(membership);await database.SaveChangesAsync();return(user.Id,membership.Id,email);
    }
    public static async Task<HttpResponseMessage> Post(HttpClient client, string route, object? body = null, string? key = null)
    {
        var csrf = await client.GetFromJsonAsync<Csrf>("/api/v1/auth/csrf");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/" + route) { Content = JsonContent.Create(body ?? new { }) };
        request.Headers.Add("X-CSRF-TOKEN", csrf!.Token);
        if (key is not null) request.Headers.Add("Idempotency-Key", key);
        return await client.SendAsync(request);
    }
    public static async Task<AuthResponse> Login(HttpClient client, string email)
    {
        var response = await Post(client, "auth/login", new LoginRequest(email, Password));
        response.EnsureSuccessStatusCode();
        var issue = (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",issue.AccessToken); return issue;
    }
    public static async Task<HttpResponseMessage> Delete(HttpClient client,string route)
    {
        var csrf=await client.GetFromJsonAsync<Csrf>("/api/v1/auth/csrf");
        using var request=new HttpRequestMessage(HttpMethod.Delete,"/api/v1/"+route);request.Headers.Add("X-CSRF-TOKEN",csrf!.Token);return await client.SendAsync(request);
    }
    public async Task DisposeAsync()
    {
        await Factory.DisposeAsync();
        await using var database = new ControlDbContext(new DbContextOptionsBuilder<ControlDbContext>().UseSqlServer(AdministratorConnection).Options);
        Assert.StartsWith("BebinEnterprise_Phase3Tests_", database.Database.GetDbConnection().Database);
        await database.Database.EnsureDeletedAsync();
    }
    public sealed record Csrf(string Token);
}
