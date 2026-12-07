using System.Security.Claims;
using BebinEnterprise.Application.Contracts;
using BebinEnterprise.Domain.Modules.Identity;
using BebinEnterprise.Infrastructure.Identity;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BebinEnterprise.API.Controllers;

public static class AuthenticationEndpoints
{
    public static Guid UserId(HttpContext context) => Guid.Parse(context.User.FindFirstValue("sub")!);
    public static Guid FamilyId(HttpContext context) => Guid.Parse(context.User.FindFirstValue("sid")!);
    private const string RefreshCookie = "__Host-bebin-refresh";
    public static IResult Issue(HttpContext context, AuthIssue issue)
    {
        context.Response.Cookies.Append(RefreshCookie, issue.RefreshToken, new CookieOptions { HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = "/", Expires = issue.RefreshExpiresAt });
        return Results.Ok(issue.Response);
    }
    public static void ClearCookie(HttpContext context) => context.Response.Cookies.Delete(RefreshCookie, new CookieOptions { HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = "/" });

    public static RouteGroupBuilder WithCsrf(this RouteGroupBuilder group) => group.AddEndpointFilter(async (context, next) =>
    {
        var http = context.HttpContext;
        var options = http.RequestServices.GetRequiredService<AuthOptions>();
        var origin = http.Request.Headers.Origin.ToString();
        if (!options.AllowedOrigins.Contains(origin, StringComparer.Ordinal)) return Results.Problem(statusCode: 403, title: "Request origin is not permitted.");
        try { await http.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(http); }
        catch (AntiforgeryValidationException) { return Results.Problem(statusCode: 403, title: "Refresh the page and try again."); }
        return await next(context);
    });

    public static void MapAuthenticationEndpoints(this WebApplication app)
    {
        var auth = app.MapGroup("/api/v1/auth").AddEndpointFilter((context,next) =>
            context.HttpContext.Request.IsHttps ? next(context) : ValueTask.FromResult<object?>(Results.Problem(statusCode:400,title:"Use HTTPS for authentication.")));
        auth.MapGet("/csrf", (HttpContext context, IAntiforgery antiforgery) => Results.Ok(new { token = antiforgery.GetAndStoreTokens(context).RequestToken })).RequireRateLimiting("public");
        var commands = auth.MapGroup("").WithCsrf().RequireRateLimiting("auth");
        commands.MapPost("/register-company", async (RegisterCompanyRequest request, AuthService service, CancellationToken cancellation) =>
        {
            await service.Register(request, cancellation);
            return Results.Accepted(value: new { message = "If the details can be registered, a verification email will arrive. Company activation is required before access." });
        });
        commands.MapPost("/verify-email", async (EmailTokenRequest request, AuthService service, CancellationToken cancellation) => { await service.Verify(request, cancellation); return Results.Ok(new { message = "Email verified. A platform administrator must activate the company." }); });
        commands.MapPost("/login", async (LoginRequest request, HttpContext context, AuthService service, CancellationToken cancellation) =>
        {
            if (request.Email.Length > 254 || request.Password.Length is < 1 or > 128 || request.MfaCode?.Length > 20 || request.RecoveryCode?.Length > 100) throw AuthService.Unauthorized();
            return Issue(context, await service.Login(request, cancellation));
        });
        commands.MapPost("/refresh", async (HttpContext context, AuthService service, CancellationToken cancellation) =>
        {
            if (!context.Request.Cookies.TryGetValue(RefreshCookie, out var refresh)) throw AuthService.Unauthorized();
            try { return Issue(context, await service.Refresh(refresh, cancellation)); }
            catch (ApiFault) { ClearCookie(context); throw; }
        });
        commands.MapPost("/forgot-password", async (EmailRequest request, AuthService service, CancellationToken cancellation) =>
        {
            if (request.Email.Length > 254) throw new ApiFault(400, "email.invalid", "Check the supplied details.");
            await service.ForgotPassword(request.Email, cancellation);
            return Results.Accepted(value: new { message = "If an eligible account exists, a password-reset email will arrive." });
        });
        commands.MapPost("/resend-verification", async (EmailRequest request, AuthService service, CancellationToken cancellation) =>
        {
            if (request.Email.Length > 254) throw new ApiFault(400,"email.invalid","Check the supplied details.");
            await service.ResendVerification(request.Email,cancellation);
            return Results.Accepted(value:new {message="If an unverified account exists, a verification email will arrive."});
        });
        commands.MapPost("/reset-password", async (ResetPasswordRequest request, AuthService service, CancellationToken cancellation) =>
        {
            if (request.Password.Length is < 12 or > 128) throw new ApiFault(400, "password.invalid", "Use a password between 12 and 128 characters.");
            await service.ResetPassword(request, cancellation); return Results.Ok(new { message = "Password reset. Sign in again." });
        });
        commands.MapPost("/select-company", async (CompanySelectionRequest request, HttpContext context, AuthService service, CancellationToken cancellation) =>
            Issue(context, await service.SelectCompany(UserId(context), FamilyId(context), request.MembershipId, cancellation))).RequireAuthorization();
        commands.MapPost("/logout", async (HttpContext context, AuthService service, CancellationToken cancellation) =>
        {
            if (context.User.Identity?.IsAuthenticated == true) await service.Revoke(UserId(context), FamilyId(context), cancellation);
            else if (context.Request.Cookies.TryGetValue(RefreshCookie,out var refresh)) await service.LogoutCookie(refresh,cancellation);
            ClearCookie(context); return Results.NoContent();
        });
        commands.MapPost("/logout-all", async (HttpContext context, AuthService service, CancellationToken cancellation) =>
        {
            await service.Revoke(UserId(context), null, cancellation); ClearCookie(context); return Results.NoContent();
        }).RequireAuthorization();
        auth.MapGet("/memberships", async (HttpContext context, ControlDbContext database, CancellationToken cancellation) =>
        {
            var user = UserId(context);
            return Results.Ok(await (from membership in database.Memberships.AsNoTracking() join company in database.Companies on membership.CompanyId equals company.Id where membership.UserId == user && membership.IsActive select new MembershipDto(membership.Id, company.Id, company.Name, company.Status)).ToListAsync(cancellation));
        }).RequireAuthorization();
        auth.MapGet("/me", async (HttpContext context, ControlDbContext database, PermissionService permissions, CancellationToken cancellation) =>
        {
            var user = UserId(context);
            var email = await database.Users.Where(x => x.Id == user).Select(x => x.Email).SingleAsync(cancellation);
            var company = context.User.FindFirstValue("company");
            var grants = company is null ? [] : await permissions.Effective(user, Guid.Parse(company), cancellation);
            return Results.Ok(new { id = user, email, companyId = company, audience = context.User.FindFirstValue("aud"), permissions = grants });
        }).RequireAuthorization();
        auth.MapGet("/sessions", async (HttpContext context, ControlDbContext database, CancellationToken cancellation) =>
        {
            var user = UserId(context);
            return Results.Ok(await database.SessionFamilies.AsNoTracking().Where(x => x.UserId == user && x.RevokedAt == null).OrderByDescending(x => x.CreatedAt).Take(100).Select(x => new { x.Id, x.CreatedAt, x.ExpiresAt, x.Audience }).ToListAsync(cancellation));
        }).RequireAuthorization();
        commands.MapDelete("/sessions/{id:guid}", async (Guid id, HttpContext context, AuthService service, CancellationToken cancellation) => { await service.Revoke(UserId(context), id, cancellation); return Results.NoContent(); }).RequireAuthorization();

        commands.MapPost("/mfa/setup", async (PasswordRequest request, HttpContext context, UserManager<EnterpriseUser> users, ControlDbContext database) =>
        {
            var user = await users.FindByIdAsync(UserId(context).ToString()) ?? throw AuthService.Unauthorized();
            if (!await users.CheckPasswordAsync(user, request.Password)) throw AuthService.Unauthorized();
            if (user.TwoFactorEnabled) throw new ApiFault(409, "mfa.enabled", "MFA is already enabled.");
            var secret = await users.GetAuthenticatorKeyAsync(user);
            if (secret is null)
            {
                AuthService.Require(await users.ResetAuthenticatorKeyAsync(user)); secret = await users.GetAuthenticatorKeyAsync(user);
                var family = await database.SessionFamilies.SingleAsync(x => x.Id == FamilyId(context) && x.UserId == user.Id);
                family.StampHash = TokenIssuer.Hash(user.SecurityStamp ?? "");
                database.SecurityEvents.Add(new SecurityEvent { UserId=user.Id,Action="mfa.enrollment.started",Subject="Current session reauthenticated" });
                await database.SaveChangesAsync();
            }
            return Results.Ok(new { secret, authenticatorUri = $"otpauth://totp/BEBIN%20ENTERPRISE:{Uri.EscapeDataString(user.Email!)}?secret={secret}&issuer=BEBIN%20ENTERPRISE&digits=6" });
        }).RequireAuthorization();
        commands.MapPost("/mfa/confirm", async (ConfirmMfaRequest request, HttpContext context, UserManager<EnterpriseUser> users, AuthService service, CancellationToken cancellation) =>
        {
            var user = await users.FindByIdAsync(UserId(context).ToString()) ?? throw AuthService.Unauthorized();
            if (!await users.CheckPasswordAsync(user, request.Password) || !await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, request.Code.Replace(" ", ""))) throw AuthService.Unauthorized();
            AuthService.Require(await users.SetTwoFactorEnabledAsync(user, true));
            var codes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
            await users.UpdateSecurityStampAsync(user); await service.Revoke(user.Id, null, cancellation); ClearCookie(context);
            return Results.Ok(new { recoveryCodes = codes, message = "Save these recovery codes securely. Sign in again with MFA." });
        }).RequireAuthorization();
        commands.MapPost("/mfa/recovery-codes", async (ConfirmMfaRequest request, HttpContext context, UserManager<EnterpriseUser> users, AuthService service, ControlDbContext database) =>
        {
            var user = await users.FindByIdAsync(UserId(context).ToString()) ?? throw AuthService.Unauthorized();
            if (!user.TwoFactorEnabled || !await users.CheckPasswordAsync(user, request.Password) || !await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, request.Code.Replace(" ", ""))) throw AuthService.Unauthorized();
            var recoveryCodes = await users.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
            service.Audit("mfa.recovery.regenerated",user.Id); await database.SaveChangesAsync();
            return Results.Ok(new { recoveryCodes });
        }).RequireAuthorization();
        MapInvitations(commands);
    }
    private static void MapInvitations(RouteGroupBuilder commands)
    {
        commands.MapPost("/invitations", async (InvitationRequest request, HttpContext context, ControlDbContext database, PermissionService permissions, EmailQueue emails, AuthService service, CancellationToken cancellation) =>
        {
            var company = Guid.Parse(context.User.FindFirstValue("company")!);
            if (!PermissionCatalog.CompanyRoles.Contains(request.RoleCode) || !System.Net.Mail.MailAddress.TryCreate(request.Email, out _) || request.Email.Length > 254) throw new ApiFault(400, "invitation.invalid", "Check the email and company role.");
            var own = await permissions.Effective(UserId(context), company, cancellation);
            var templateDelegator = await database.Memberships.AnyAsync(x => x.UserId == UserId(context) && x.CompanyId == company && x.IsActive && x.RoleCode == "CompanyAdmin",cancellation);
            if (!templateDelegator && PermissionCatalog.Template(request.RoleCode).Any(pair => !own.TryGetValue(pair.Key, out var scopes) || !(scopes.Contains("Company") || scopes.Contains(pair.Value)))) throw new ApiFault(403, "grant.escalation", "You cannot delegate these permissions.");
            var raw = TokenIssuer.RandomToken();
            database.Invitations.Add(new Invitation { CompanyId = company, Email = request.Email, RoleCode = request.RoleCode, TokenHash = TokenIssuer.Hash(raw), ExpiresAt = DateTimeOffset.UtcNow.AddDays(2) });
            emails.Enqueue(request.Email, "Join your company workspace", "auth/accept-invitation", new Dictionary<string, string> { ["token"] = raw });
            service.Audit("invitation.created", UserId(context), company);
            await database.SaveChangesAsync(cancellation); return Results.Accepted();
        }).RequireAuthorization("permission:identity.users.invite:Company");
        commands.MapPost("/accept-invitation", async (AcceptInvitationRequest request, ControlDbContext database, UserManager<EnterpriseUser> users, AuthService service, CancellationToken cancellation) =>
        {
            if (request.Token.Length > 256 || request.Password.Length is < 12 or > 128) throw AuthService.Unauthorized();
            var hash = TokenIssuer.Hash(request.Token);
            await using var transaction = await database.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellation);
            var invitation = await database.Invitations.FromSql($"SELECT * FROM [control].[Invitations] WITH (UPDLOCK,ROWLOCK) WHERE [TokenHash]={hash}").SingleOrDefaultAsync(cancellation);
            if (invitation is null || invitation.AcceptedAt is not null || invitation.ExpiresAt <= DateTimeOffset.UtcNow || !await database.Companies.AnyAsync(x => x.Id == invitation.CompanyId && x.Status == "Active", cancellation)) throw AuthService.Unauthorized();
            var user = await users.FindByEmailAsync(invitation.Email);
            if (user is null)
            {
                user = new EnterpriseUser { Id = Guid.NewGuid(), UserName = invitation.Email, Email = invitation.Email, EmailConfirmed = true };
                AuthService.Require(await users.CreateAsync(user, request.Password));
            }
            else if (user.IsDisabled || !await users.CheckPasswordAsync(user, request.Password)) throw AuthService.Unauthorized();
            if (await database.Memberships.AnyAsync(x => x.CompanyId == invitation.CompanyId && x.UserId == user.Id, cancellation)) throw new ApiFault(409, "membership.exists", "This account already has a company membership.");
            database.Memberships.Add(new CompanyMembership { UserId = user.Id, CompanyId = invitation.CompanyId, RoleCode = invitation.RoleCode });
            invitation.AcceptedAt = DateTimeOffset.UtcNow; service.Audit("invitation.accepted", user.Id, invitation.CompanyId);
            await database.SaveChangesAsync(cancellation); await transaction.CommitAsync(cancellation); return Results.Ok(new { message = "Invitation accepted. Sign in to continue." });
        });
    }
}
