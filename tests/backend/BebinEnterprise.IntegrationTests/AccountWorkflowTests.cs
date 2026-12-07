using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using BebinEnterprise.Application.Contracts;
using BebinEnterprise.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BebinEnterprise.IntegrationTests;

[Collection("Authentication")]
public sealed class AccountWorkflowTests(AuthFixture fixture)
{
    [Fact]
    public async Task RegistrationDeliversRealEmailAndRequiresVerificationAndActivation()
    {
        var unique=Guid.NewGuid().ToString("N");var email=$"register-{unique}@auth-fixture.example";
        using var client=fixture.Client();
        var response=await AuthFixture.Post(client,"auth/register-company",new RegisterCompanyRequest("Registered fixture",unique,email,AuthFixture.Password,"Asia/Kolkata","INR"));
        Assert.Equal(HttpStatusCode.Accepted,response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await AuthFixture.Post(client,"auth/login",new LoginRequest(email,AuthFixture.Password))).StatusCode);
        using var mail=new HttpClient {BaseAddress=new Uri("http://127.0.0.1:18025")};
        string? token=null;
        for(var attempt=0;attempt<30&&token is null;attempt++)
        {
            var list=await mail.GetFromJsonAsync<JsonElement>("/api/v1/messages");
            foreach(var message in list.GetProperty("messages").EnumerateArray())
            {
                if(!message.GetProperty("To").EnumerateArray().Any(recipient=>recipient.GetProperty("Address").GetString()==email))continue;
                var body=await mail.GetFromJsonAsync<JsonElement>("/api/v1/message/"+message.GetProperty("ID").GetString());
                var text=body.GetProperty("Text").GetString()!;
                var link=text.Split('\n').First(line=>line.StartsWith("https://",StringComparison.Ordinal));
                var fragment=new Uri(link.Trim()).Fragment.TrimStart('#');
                token=fragment.Split('&').Where(part=>part.StartsWith("token=",StringComparison.Ordinal)).Select(part=>Uri.UnescapeDataString(part[6..])).Single();break;
            }
            if(token is null)await Task.Delay(1000);
        }
        Assert.NotNull(token);
        Assert.Equal(HttpStatusCode.OK,(await AuthFixture.Post(client,"auth/verify-email",new EmailTokenRequest(email,token))).StatusCode);
        var selection=await AuthFixture.Login(client,email);Assert.Equal("bebin-selection",selection.Audience);
        var memberships=(await client.GetFromJsonAsync<MembershipDto[]>("/api/v1/auth/memberships"))!;var membership=Assert.Single(memberships);
        Assert.Equal("PendingVerification",membership.Status);
        Assert.Equal(HttpStatusCode.Unauthorized,(await AuthFixture.Post(client,"auth/select-company",new CompanySelectionRequest(membership.Id))).StatusCode);
        using var platform=fixture.Client();await AuthFixture.Login(platform,"platform@auth-fixture.example");
        var companies=(await platform.GetFromJsonAsync<JsonElement>("/api/v1/platform/companies")).EnumerateArray();var company=companies.Single(company=>company.GetProperty("id").GetGuid()==membership.CompanyId);
        Assert.Equal(HttpStatusCode.NoContent,(await AuthFixture.Post(platform,$"platform/companies/{membership.CompanyId}/activate",new CompanyStateRequest("Verified fixture registration",company.GetProperty("version").GetString()!))).StatusCode);
        var selected=await AuthFixture.Post(client,"auth/select-company",new CompanySelectionRequest(membership.Id));selected.EnsureSuccessStatusCode();
        var issue=(await selected.Content.ReadFromJsonAsync<AuthResponse>())!;client.DefaultRequestHeaders.Authorization=new("Bearer",issue.AccessToken);
        Assert.Equal(HttpStatusCode.OK,(await client.GetAsync("/api/v1/company")).StatusCode);
        var updated=(await platform.GetFromJsonAsync<JsonElement>("/api/v1/platform/companies")).EnumerateArray().Single(company=>company.GetProperty("id").GetGuid()==membership.CompanyId);
        Assert.Equal(HttpStatusCode.NoContent,(await AuthFixture.Post(platform,$"platform/companies/{membership.CompanyId}/suspend",new CompanyStateRequest("Suspension test",updated.GetProperty("version").GetString()!))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/api/v1/company")).StatusCode);
        client.DefaultRequestHeaders.Authorization=null;
        Assert.Equal(HttpStatusCode.Unauthorized,(await AuthFixture.Post(client,"auth/refresh")).StatusCode);
    }
    [Fact]
    public async Task RoleAssignmentInvalidatesOldTokensAndRefreshLoadsCurrentGrants()
    {
        var target=await fixture.AddMember();using var admin=fixture.Client();using var employee=fixture.Client();
        await AuthFixture.Login(admin,"admin-a@auth-fixture.example");await AuthFixture.Login(employee,target.Email);
        var role=await AuthFixture.Post(admin,"roles",new CreateRoleRequest("Grant-"+Guid.NewGuid(),[new("identity.roles.read","Company")]),Guid.NewGuid().ToString());role.EnsureSuccessStatusCode();
        var id=(await role.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.Forbidden,(await employee.GetAsync("/api/v1/roles")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,(await AuthFixture.Post(admin,"role-grants",new AssignRoleRequest(target.UserId,id))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await employee.GetAsync("/api/v1/auth/me")).StatusCode);
        employee.DefaultRequestHeaders.Authorization=null;
        var refreshed=await AuthFixture.Post(employee,"auth/refresh");refreshed.EnsureSuccessStatusCode();
        employee.DefaultRequestHeaders.Authorization=new("Bearer",(await refreshed.Content.ReadFromJsonAsync<AuthResponse>())!.AccessToken);
        Assert.Equal(HttpStatusCode.OK,(await employee.GetAsync("/api/v1/roles")).StatusCode);
        var assignments=(await admin.GetFromJsonAsync<JsonElement>("/api/v1/role-grants")).EnumerateArray();var assignment=assignments.Single(value=>value.GetProperty("membershipId").GetGuid()==target.MembershipId);
        Assert.Equal(HttpStatusCode.NoContent,(await AuthFixture.Delete(admin,"role-grants/"+assignment.GetProperty("id").GetGuid())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await employee.GetAsync("/api/v1/auth/me")).StatusCode);
        employee.DefaultRequestHeaders.Authorization=null;
        var afterRevoke=await AuthFixture.Post(employee,"auth/refresh");afterRevoke.EnsureSuccessStatusCode();employee.DefaultRequestHeaders.Authorization=new("Bearer",(await afterRevoke.Content.ReadFromJsonAsync<AuthResponse>())!.AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden,(await employee.GetAsync("/api/v1/roles")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,(await AuthFixture.Post(admin,$"users/{target.UserId}/disable")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await employee.GetAsync("/api/v1/auth/me")).StatusCode);
    }
    [Fact]
    public async Task MultiCompanySelectionIsBoundToTheSameUserAndRevokesPreviousAudience()
    {
        var target=await fixture.AddMember();
        using(var scope=fixture.Factory.Services.CreateScope())
        {
            var control=scope.ServiceProvider.GetRequiredService<ControlDbContext>();control.Memberships.Add(new CompanyMembership {CompanyId=fixture.CompanyB,UserId=target.UserId,RoleCode="Employee"});await control.SaveChangesAsync();
        }
        using var client=fixture.Client();var selection=await AuthFixture.Login(client,target.Email);Assert.Null(selection.CompanyId);
        var memberships=(await client.GetFromJsonAsync<MembershipDto[]>("/api/v1/auth/memberships"))!;Assert.Equal(2,memberships.Length);
        var chosen=await AuthFixture.Post(client,"auth/select-company",new CompanySelectionRequest(target.MembershipId));chosen.EnsureSuccessStatusCode();
        var issue=(await chosen.Content.ReadFromJsonAsync<AuthResponse>())!;
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/api/v1/auth/me")).StatusCode);
        client.DefaultRequestHeaders.Authorization=new("Bearer",issue.AccessToken);
        var other=memberships.Single(member=>member.CompanyId==fixture.CompanyB);
        var switched=await AuthFixture.Post(client,"auth/select-company",new CompanySelectionRequest(other.Id));switched.EnsureSuccessStatusCode();
        var second=(await switched.Content.ReadFromJsonAsync<AuthResponse>())!;Assert.Equal(fixture.CompanyB,second.CompanyId);
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/api/v1/auth/me")).StatusCode);
    }
    [Fact]
    public async Task PasswordResetRevokesSessionsAndOldPassword()
    {
        var member=await fixture.AddMember();using var client=fixture.Client();await AuthFixture.Login(client,member.Email);
        string token;
        using(var scope=fixture.Factory.Services.CreateScope())
        {
            var users=scope.ServiceProvider.GetRequiredService<UserManager<EnterpriseUser>>();var user=(await users.FindByIdAsync(member.UserId.ToString()))!;token=await users.GeneratePasswordResetTokenAsync(user);
        }
        const string replacement="A-new!SecurePassword2026";
        Assert.Equal(HttpStatusCode.OK,(await AuthFixture.Post(client,"auth/reset-password",new ResetPasswordRequest(member.Email,token,replacement))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/api/v1/auth/me")).StatusCode);
        client.DefaultRequestHeaders.Authorization=null;
        Assert.Equal(HttpStatusCode.Unauthorized,(await AuthFixture.Post(client,"auth/login",new LoginRequest(member.Email,AuthFixture.Password))).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await AuthFixture.Post(client,"auth/login",new LoginRequest(member.Email,replacement))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await AuthFixture.Post(client,"auth/reset-password",new ResetPasswordRequest(member.Email,token,replacement))).StatusCode);
    }
    [Fact]
    public async Task AuthenticatorAndSingleUseRecoveryCodesProtectLogin()
    {
        var member=await fixture.AddMember();using var client=fixture.Client();await AuthFixture.Login(client,member.Email);
        var setup=await AuthFixture.Post(client,"auth/mfa/setup",new PasswordRequest(AuthFixture.Password));setup.EnsureSuccessStatusCode();
        var secret=(await setup.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("secret").GetString()!;
        client.DefaultRequestHeaders.Authorization=null;
        var refreshed=await AuthFixture.Post(client,"auth/refresh");refreshed.EnsureSuccessStatusCode();client.DefaultRequestHeaders.Authorization=new("Bearer",(await refreshed.Content.ReadFromJsonAsync<AuthResponse>())!.AccessToken);
        var confirmed=await AuthFixture.Post(client,"auth/mfa/confirm",new ConfirmMfaRequest(AuthFixture.Password,Totp(secret)));confirmed.EnsureSuccessStatusCode();
        var codes=(await confirmed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("recoveryCodes").EnumerateArray().Select(value=>value.GetString()!).ToArray();Assert.Equal(10,codes.Length);
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.GetAsync("/api/v1/auth/me")).StatusCode);client.DefaultRequestHeaders.Authorization=null;
        Assert.Equal(HttpStatusCode.Unauthorized,(await AuthFixture.Post(client,"auth/login",new LoginRequest(member.Email,AuthFixture.Password))).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await AuthFixture.Post(client,"auth/login",new LoginRequest(member.Email,AuthFixture.Password,Totp(secret)))).StatusCode);
        Assert.Equal(HttpStatusCode.OK,(await AuthFixture.Post(client,"auth/login",new LoginRequest(member.Email,AuthFixture.Password,RecoveryCode:codes[0]))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await AuthFixture.Post(client,"auth/login",new LoginRequest(member.Email,AuthFixture.Password,RecoveryCode:codes[0]))).StatusCode);
    }
    [Fact]
    public async Task RepeatedBadPasswordsLockTheAccount()
    {
        var member=await fixture.AddMember();using var client=fixture.Client();
        for(var attempt=0;attempt<5;attempt++)Assert.Equal(HttpStatusCode.Unauthorized,(await AuthFixture.Post(client,"auth/login",new LoginRequest(member.Email,"bad-password"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await AuthFixture.Post(client,"auth/login",new LoginRequest(member.Email,AuthFixture.Password))).StatusCode);
        using var scope=fixture.Factory.Services.CreateScope();var users=scope.ServiceProvider.GetRequiredService<UserManager<EnterpriseUser>>();var user=(await users.FindByIdAsync(member.UserId.ToString()))!;Assert.True(await users.IsLockedOutAsync(user));
    }
    [Fact]
    public async Task InvitationToApprovedTemplateIsSingleUseAndNeverGrantsPlatformAccess()
    {
        using var admin=fixture.Client();await AuthFixture.Login(admin,"admin-a@auth-fixture.example");
        var email=Guid.NewGuid().ToString("N")+"@invite-fixture.example";
        Assert.Equal(HttpStatusCode.BadRequest,(await AuthFixture.Post(admin,"auth/invitations",new InvitationRequest(email,"SuperAdmin"))).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted,(await AuthFixture.Post(admin,"auth/invitations",new InvitationRequest(email,"FinanceManager"))).StatusCode);
        // Inspect the encrypted durable job through the trusted test host, not through a production API.
        string? token=null;
        using(var scope=fixture.Factory.Services.CreateScope())
        {
            var control=scope.ServiceProvider.GetRequiredService<ControlDbContext>();
            var protection=scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>();
            var protector=protection.CreateProtector("Bebin.EmailOutbox.v1");
            foreach(var row in await control.EmailOutbox.AsNoTracking().ToListAsync())
            {
                var payload=JsonSerializer.Deserialize<EmailPayload>(Microsoft.AspNetCore.DataProtection.DataProtectionCommonExtensions.Unprotect(protector,row.ProtectedPayload))!;
                if(payload.To!=email)continue;
                token=new Uri(payload.Link).Fragment.TrimStart('#').Split('&').Where(value=>value.StartsWith("token=",StringComparison.Ordinal)).Select(value=>Uri.UnescapeDataString(value[6..])).Single();
            }
        }
        Assert.NotNull(token);using var invitee=fixture.Client();
        var input=new AcceptInvitationRequest(token,AuthFixture.Password);
        Assert.Equal(HttpStatusCode.OK,(await AuthFixture.Post(invitee,"auth/accept-invitation",input)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,(await AuthFixture.Post(invitee,"auth/accept-invitation",input)).StatusCode);
        var issue=await AuthFixture.Login(invitee,email);Assert.Equal(fixture.CompanyA,issue.CompanyId);
        Assert.Equal(HttpStatusCode.Forbidden,(await invitee.GetAsync("/api/v1/platform/companies")).StatusCode);
    }
    private static string Totp(string secret)
    {
        const string alphabet="ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";var bytes=new List<byte>();var buffer=0;var bits=0;
        foreach(var character in secret){buffer=(buffer<<5)|alphabet.IndexOf(char.ToUpperInvariant(character));bits+=5;if(bits>=8){bits-=8;bytes.Add((byte)(buffer>>bits));}}
        var counter=BitConverter.GetBytes(DateTimeOffset.UtcNow.ToUnixTimeSeconds()/30);if(BitConverter.IsLittleEndian)Array.Reverse(counter);
        var hash=HMACSHA1.HashData(bytes.ToArray(),counter);var offset=hash[^1]&15;var binary=((hash[offset]&127)<<24)|(hash[offset+1]<<16)|(hash[offset+2]<<8)|hash[offset+3];return(binary%1000000).ToString("D6",System.Globalization.CultureInfo.InvariantCulture);
    }
}
