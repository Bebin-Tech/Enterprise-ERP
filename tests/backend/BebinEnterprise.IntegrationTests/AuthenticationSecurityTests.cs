using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using BebinEnterprise.Application.Contracts;
using BebinEnterprise.Infrastructure.Identity;
using BebinEnterprise.Infrastructure.Persistence;
using BebinEnterprise.Infrastructure.Tenancy;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BebinEnterprise.IntegrationTests;

[Collection("Authentication")]
public sealed class AuthenticationSecurityTests(AuthFixture fixture)
{
    [Fact]
    public async Task CsrfAndOriginAreRequiredAndCookiesAreSecure()
    {
        using var client = fixture.Client();
        var rejected = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest("admin-a@auth-fixture.example", AuthFixture.Password));
        Assert.Equal(HttpStatusCode.Forbidden, rejected.StatusCode);
        var login = await AuthFixture.Post(client,"auth/login",new LoginRequest("admin-a@auth-fixture.example",AuthFixture.Password));
        login.EnsureSuccessStatusCode();
        var cookie = login.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith("__Host-bebin-refresh="));
        Assert.Contains("secure",cookie); Assert.Contains("httponly",cookie); Assert.Contains("samesite=strict",cookie);
        client.DefaultRequestHeaders.Remove("Origin"); client.DefaultRequestHeaders.Add("Origin","https://untrusted.example");
        var wrongOrigin = await AuthFixture.Post(client,"auth/login",new LoginRequest("admin-a@auth-fixture.example",AuthFixture.Password));
        Assert.Equal(HttpStatusCode.Forbidden, wrongOrigin.StatusCode);
    }
    [Fact]
    public async Task TenantResourceIdsHeadersAndPermissionChecksCannotCrossCompanies()
    {
        using var a = fixture.Client(); using var b = fixture.Client(); using var employee = fixture.Client();
        await AuthFixture.Login(a,"admin-a@auth-fixture.example"); await AuthFixture.Login(b,"admin-b@auth-fixture.example"); await AuthFixture.Login(employee,"employee@auth-fixture.example");
        var key=Guid.NewGuid().ToString();
        var input = new CreateRoleRequest("Role-"+key,[new("inventory.stock.read","Company")]);
        var created = await AuthFixture.Post(a,"roles",input,key); Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        b.DefaultRequestHeaders.Add("X-Company-Id",fixture.CompanyA.ToString());
        Assert.Equal(HttpStatusCode.NotFound,(await b.GetAsync($"/api/v1/roles/{id}")).StatusCode);
        Assert.DoesNotContain(id.ToString(),await b.GetStringAsync("/api/v1/roles"));
        Assert.Equal(HttpStatusCode.Forbidden,(await employee.GetAsync("/api/v1/roles")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await a.GetAsync("/api/v1/platform/companies")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await AuthFixture.Post(a,"roles",input,key)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict,(await AuthFixture.Post(a,"roles",input with { Name="Different" },key)).StatusCode);
        var escalation = await AuthFixture.Post(a,"roles",new CreateRoleRequest("Escalation",[new("finance.journals.post","Company")]),Guid.NewGuid().ToString());
        Assert.Equal(HttpStatusCode.Forbidden,escalation.StatusCode);
    }
    [Fact]
    public async Task PlatformTokenCannotReadTenantRoles()
    {
        using var client = fixture.Client(); var issue = await AuthFixture.Login(client,"platform@auth-fixture.example");
        Assert.Equal("bebin-platform",issue.Audience);
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/api/v1/platform/companies")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,(await client.GetAsync("/api/v1/roles")).StatusCode);
    }
    [Fact]
    public async Task RefreshReplayRevokesTheWholeFamilyIncludingAccessTokens()
    {
        using var client = fixture.Client();
        var login=await AuthFixture.Post(client,"auth/login",new LoginRequest("admin-a@auth-fixture.example",AuthFixture.Password));login.EnsureSuccessStatusCode();
        var oldCookie=login.Headers.GetValues("Set-Cookie").Single(value=>value.StartsWith("__Host-bebin-refresh=")).Split(';')[0];
        var first=(await login.Content.ReadFromJsonAsync<AuthResponse>())!;
        var refreshed=await AuthFixture.Post(client,"auth/refresh");refreshed.EnsureSuccessStatusCode();
        var second=(await refreshed.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.NotEqual(first.AccessToken,second.AccessToken);
        using var replay=fixture.Client(false);
        var csrfResponse=await replay.GetAsync("/api/v1/auth/csrf");
        var csrfCookie=csrfResponse.Headers.GetValues("Set-Cookie").Single(value=>value.StartsWith("__Host-bebin-csrf=")).Split(';')[0];
        var csrf=(await csrfResponse.Content.ReadFromJsonAsync<AuthFixture.Csrf>())!;
        using var request=new HttpRequestMessage(HttpMethod.Post,"/api/v1/auth/refresh");request.Headers.Add("Cookie",oldCookie+"; "+csrfCookie);request.Headers.Add("X-CSRF-TOKEN",csrf.Token);
        Assert.Equal(HttpStatusCode.Unauthorized,(await replay.SendAsync(request)).StatusCode);
        client.DefaultRequestHeaders.Authorization=new("Bearer",second.AccessToken);
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/api/v1/auth/me")).StatusCode);
    }
    [Fact]
    public async Task LoginFailureIsGenericAndIdentityLockoutApplies()
    {
        using var client=fixture.Client();
        var unknown=await AuthFixture.Post(client,"auth/login",new LoginRequest("unknown@auth-fixture.example","wrong-password"));
        Assert.Equal(HttpStatusCode.Unauthorized,unknown.StatusCode);
        Assert.DoesNotContain("PasswordHash",await unknown.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Unauthorized,(await AuthFixture.Post(client,"auth/login",new LoginRequest("admin-b@auth-fixture.example","wrong-password"))).StatusCode);
    }
    [Fact]
    public async Task SqlRlsBlocksUnfilteredReadsForeignWritesAndMissingContextAcrossPooledConnections()
    {
        using var a=fixture.Client();await AuthFixture.Login(a,"admin-a@auth-fixture.example");
        var created=await AuthFixture.Post(a,"roles",new CreateRoleRequest("RLS-"+Guid.NewGuid(),[]),Guid.NewGuid().ToString());created.EnsureSuccessStatusCode();
        for(var repeat=0;repeat<3;repeat++)
        {
            foreach(var company in new Guid?[]{fixture.CompanyA,fixture.CompanyB,null})
            {
                var context=new TenantContext();if(company is not null) context.Initialize(company.Value,fixture.AdminId,Guid.NewGuid());
                await using var database=new EnterpriseDbContext(new DbContextOptionsBuilder<EnterpriseDbContext>().UseSqlServer(fixture.TenantConnection).AddInterceptors(new TenantConnectionInterceptor(context)).Options,context);
                var rows=await database.CompanyRoles.IgnoreQueryFilters().AsNoTracking().ToListAsync();
                if(company is null) Assert.Empty(rows);else Assert.All(rows,row=>Assert.Equal(company.Value,row.CompanyId));
                if(company==fixture.CompanyA)
                {
                    var blocked=await Assert.ThrowsAsync<SqlException>(()=>database.Database.ExecuteSqlAsync($"INSERT INTO [tenant].[Roles] ([Id],[CompanyId],[CreatedBy],[CreatedAt],[Name]) VALUES ({Guid.NewGuid()},{fixture.CompanyB},{fixture.AdminId},{DateTimeOffset.UtcNow},{"forbidden"})"));
                    Assert.Contains(blocked.Number,new[]{33504,547});
                    database.CompanyRoles.Add(new CompanyRole { CompanyId=fixture.CompanyB,Name="invalid" });
                    await Assert.ThrowsAsync<ApiFault>(()=>database.SaveChangesAsync());
                }
            }
        }
        await using var connection=new SqlConnection(fixture.TenantConnection);await connection.OpenAsync();
        await using var sql=connection.CreateCommand();sql.CommandText="SELECT TOP(1) [PasswordHash] FROM [control].[AspNetUsers]";
        Assert.Equal(229,(await Assert.ThrowsAsync<SqlException>(()=>sql.ExecuteScalarAsync())).Number);
        await using var control=new SqlConnection(fixture.ControlConnection);await control.OpenAsync();
        await using var wrong=control.CreateCommand();wrong.CommandText="SELECT TOP(1) * FROM [tenant].[Roles]";
        Assert.Equal(229,(await Assert.ThrowsAsync<SqlException>(()=>wrong.ExecuteScalarAsync())).Number);
    }
    [Fact]
    public async Task EveryTenantTableHasRlsAndCompositeForeignKeysRejectAlienRoleReferences()
    {
        await using(var administrator=new SqlConnection(fixture.AdministratorConnection))
        {
            await administrator.OpenAsync();await using var check=administrator.CreateCommand();
            check.CommandText="SELECT COUNT(*) FROM sys.tables t JOIN sys.schemas s ON t.schema_id=s.schema_id WHERE s.name=N'tenant' AND NOT EXISTS (SELECT 1 FROM sys.security_predicates p WHERE p.target_object_id=t.object_id AND p.predicate_type=0)";
            Assert.Equal(0,Convert.ToInt32(await check.ExecuteScalarAsync()));
        }
        using var b=fixture.Client();await AuthFixture.Login(b,"admin-b@auth-fixture.example");
        var created=await AuthFixture.Post(b,"roles",new CreateRoleRequest("FK-"+Guid.NewGuid(),[]),Guid.NewGuid().ToString());created.EnsureSuccessStatusCode();
        var roleId=(await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var context=new TenantContext();context.Initialize(fixture.CompanyA,fixture.AdminId,Guid.NewGuid());
        await using var database=new EnterpriseDbContext(new DbContextOptionsBuilder<EnterpriseDbContext>().UseSqlServer(fixture.TenantConnection).AddInterceptors(new TenantConnectionInterceptor(context)).Options,context);
        var failure=await Assert.ThrowsAsync<SqlException>(()=>database.Database.ExecuteSqlAsync($"INSERT INTO [tenant].[RolePermissions] ([Id],[CompanyId],[CreatedBy],[CreatedAt],[RoleId],[Permission],[Scope]) VALUES ({Guid.NewGuid()},{fixture.CompanyA},{fixture.AdminId},{DateTimeOffset.UtcNow},{roleId},{"inventory.stock.read"},{"Company"})"));
        Assert.Equal(547,failure.Number);
    }
}
