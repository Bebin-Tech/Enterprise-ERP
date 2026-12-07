using System.Data;
using BebinEnterprise.Application.Contracts;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BebinEnterprise.Infrastructure.Identity;

public sealed class AuthService(ControlDbContext database, UserManager<EnterpriseUser> users, SignInManager<EnterpriseUser> signIn,
    TokenIssuer tokens, EmailQueue emails)
{
    public static ApiFault Unauthorized() => new(401, "auth.failed", "Sign-in could not be completed. Check your credentials, email verification and company access.");
    public void Audit(string action, Guid? userId = null, Guid? companyId = null, string subject = "") => database.SecurityEvents.Add(new SecurityEvent { Action = action, UserId = userId, CompanyId = companyId, Subject = subject });
    public static void Require(IdentityResult result)
    {
        if (!result.Succeeded) throw new ApiFault(400, "identity.invalid", "The request could not be accepted. Check the password requirements and supplied details.");
    }
    public async Task Register(RegisterCompanyRequest request, CancellationToken cancellation)
    {
        await new RegisterCompanyValidator().ValidateAndThrowAsync(request, cancellation);
        foreach (var validator in users.PasswordValidators) Require(await validator.ValidateAsync(users, new EnterpriseUser { UserName = request.Email, Email = request.Email }, request.Password));
        // Generic acknowledgement for existing accounts prevents email enumeration. Existing users add companies through their verified session later.
        if (await users.FindByEmailAsync(request.Email) is not null) return;
        await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellation);
        var user = new EnterpriseUser { Id = Guid.NewGuid(), UserName = request.Email, Email = request.Email };
        Require(await users.CreateAsync(user, request.Password));
        var company = new Company { Name = request.CompanyName.Trim(), Slug = request.CompanySlug, TimeZone = request.TimeZone, Currency = request.Currency };
        database.Companies.Add(company);
        database.Memberships.Add(new CompanyMembership { UserId = user.Id, CompanyId = company.Id, RoleCode = "CompanyAdmin" });
        var token = await users.GenerateEmailConfirmationTokenAsync(user);
        emails.Enqueue(request.Email, "Verify your email", "auth/verify-email", new Dictionary<string, string> { ["email"] = request.Email, ["token"] = token });
        Audit("company.registered", user.Id, company.Id);
        await database.SaveChangesAsync(cancellation); await transaction.CommitAsync(cancellation);
    }
    public async Task Verify(EmailTokenRequest request, CancellationToken cancellation)
    {
        var user = await users.FindByEmailAsync(request.Email) ?? throw Unauthorized();
        if (user.EmailConfirmed) throw Unauthorized();
        Require(await users.ConfirmEmailAsync(user, request.Token));
        Audit("email.verified", user.Id); await database.SaveChangesAsync(cancellation);
    }
    public async Task<AuthIssue> Login(LoginRequest request, CancellationToken cancellation)
    {
        var user = await users.FindByEmailAsync(request.Email);
        if (user is null)
        {
            _ = users.PasswordHasher.VerifyHashedPassword(new EnterpriseUser(),tokens.DummyPasswordHash,request.Password);
            Audit("login.failed", subject: TokenIssuer.Hash(request.Email.Trim().ToUpperInvariant())); await database.SaveChangesAsync(cancellation); throw Unauthorized();
        }
        var result = await signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        var validMfa = result.Succeeded && (!user.TwoFactorEnabled || (request.MfaCode is not null && await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, request.MfaCode.Replace(" ", "")))
            || (request.RecoveryCode is not null && (await users.RedeemTwoFactorRecoveryCodeAsync(user, request.RecoveryCode)).Succeeded));
        if (!result.Succeeded || !validMfa || !user.EmailConfirmed || user.IsDisabled)
        {
            if (result.Succeeded && !validMfa) await users.AccessFailedAsync(user);
            Audit("login.failed", user.Id); await database.SaveChangesAsync(cancellation); throw Unauthorized();
        }
        Require(await users.ResetAccessFailedCountAsync(user));
        var active = await (from membership in database.Memberships join company in database.Companies on membership.CompanyId equals company.Id
                            where membership.UserId == user.Id && membership.IsActive && company.Status == "Active" select membership).ToListAsync(cancellation);
        var platform = await users.IsInRoleAsync(user, "SuperAdmin");
        var membershipChoice = !platform && active.Count == 1 ? active[0] : null;
        await using var transaction = await database.Database.BeginTransactionAsync(cancellation);
        var issue = await NewSession(user, membershipChoice, platform ? "bebin-platform" : membershipChoice is null ? "bebin-selection" : "bebin-company", cancellation);
        Audit("login.succeeded", user.Id, membershipChoice?.CompanyId); await database.SaveChangesAsync(cancellation);
        await transaction.CommitAsync(cancellation);
        return issue;
    }
    private async Task<AuthIssue> NewSession(EnterpriseUser user, CompanyMembership? membership, string audience, CancellationToken cancellation)
    {
        await using var transaction = database.Database.CurrentTransaction is null ? await database.Database.BeginTransactionAsync(cancellation) : null;
        if (membership is not null)
        {
            var companyId=membership.CompanyId; var membershipId=membership.Id;
            var company=await database.Companies.FromSql($"SELECT * FROM [control].[Companies] WITH (UPDLOCK,HOLDLOCK) WHERE [Id]={companyId}").AsNoTracking().SingleAsync(cancellation);
            membership=await database.Memberships.FromSql($"SELECT * FROM [control].[Memberships] WITH (UPDLOCK,HOLDLOCK) WHERE [Id]={membershipId} AND [UserId]={user.Id}").AsNoTracking().SingleAsync(cancellation);
            if(company.Status!="Active"||!membership.IsActive)throw Unauthorized();
        }
        var family = new SessionFamily { UserId = user.Id, MembershipId = membership?.Id, Audience = audience, StampHash = TokenIssuer.Hash(user.SecurityStamp ?? "") };
        database.SessionFamilies.Add(family);
        var issue = AddRefresh(user, family, membership);
        await database.SaveChangesAsync(cancellation);
        if(transaction is not null)await transaction.CommitAsync(cancellation);
        return issue;
    }
    private AuthIssue AddRefresh(EnterpriseUser user, SessionFamily family, CompanyMembership? membership)
    {
        var raw = TokenIssuer.RandomToken();
        var expiry = new[] { DateTimeOffset.UtcNow.AddDays(7), family.ExpiresAt }.Min();
        database.RefreshSessions.Add(new RefreshSession { FamilyId = family.Id, TokenHash = TokenIssuer.Hash(raw), ExpiresAt = expiry });
        return new AuthIssue(tokens.Issue(user, family, membership), raw, expiry);
    }
    public async Task<AuthIssue> Refresh(string rawToken, CancellationToken cancellation)
    {
        if (rawToken.Length > 256) throw Unauthorized();
        var hash = TokenIssuer.Hash(rawToken);
        await using var transaction = await database.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellation);
        var row = await database.RefreshSessions.FromSql($"SELECT * FROM [control].[RefreshSessions] WITH (UPDLOCK, ROWLOCK) WHERE [TokenHash]={hash}").SingleOrDefaultAsync(cancellation);
        if (row is null) throw Unauthorized();
        var family = await database.SessionFamilies.SingleAsync(x => x.Id == row.FamilyId, cancellation);
        if (row.UsedAt is not null)
        {
            family.RevokedAt = DateTimeOffset.UtcNow; Audit("refresh.replay", family.UserId);
            await database.SaveChangesAsync(cancellation); await transaction.CommitAsync(cancellation); throw Unauthorized();
        }
        var user = await users.FindByIdAsync(family.UserId.ToString());
        if (user is null || family.RevokedAt is not null || family.ExpiresAt <= DateTimeOffset.UtcNow || row.ExpiresAt <= DateTimeOffset.UtcNow || user.IsDisabled || family.StampHash != TokenIssuer.Hash(user.SecurityStamp ?? "")) throw Unauthorized();
        CompanyMembership? membership = null;
        if (family.MembershipId is not null) membership = await ActiveMembership(family.UserId, family.MembershipId.Value, cancellation);
        row.UsedAt = DateTimeOffset.UtcNow;
        var issue = AddRefresh(user, family, membership);
        await database.SaveChangesAsync(cancellation); await transaction.CommitAsync(cancellation); return issue;
    }
    public async Task<CompanyMembership> ActiveMembership(Guid userId, Guid membershipId, CancellationToken cancellation)
    {
        var member = await database.Memberships.SingleOrDefaultAsync(x => x.Id == membershipId && x.UserId == userId && x.IsActive, cancellation) ?? throw Unauthorized();
        if (!await database.Companies.AnyAsync(x => x.Id == member.CompanyId && x.Status == "Active", cancellation)) throw Unauthorized();
        return member;
    }
    public async Task<AuthIssue> SelectCompany(Guid userId, Guid familyId, Guid membershipId, CancellationToken cancellation)
    {
        var membership = await ActiveMembership(userId, membershipId, cancellation);
        var user = await users.FindByIdAsync(userId.ToString()) ?? throw Unauthorized();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellation);
        var previous = await database.SessionFamilies.SingleAsync(x => x.Id == familyId && x.UserId == userId, cancellation);
        previous.RevokedAt = DateTimeOffset.UtcNow;
        var issue = await NewSession(user, membership, "bebin-company", cancellation);
        Audit("company.selected", userId, membership.CompanyId); await database.SaveChangesAsync(cancellation); await transaction.CommitAsync(cancellation); return issue;
    }
    public async Task Revoke(Guid userId, Guid? familyId, CancellationToken cancellation)
    {
        await using var transaction = database.Database.CurrentTransaction is null ? await database.Database.BeginTransactionAsync(cancellation) : null;
        await database.SessionFamilies.Where(x => x.UserId == userId && (familyId == null || x.Id == familyId)).ExecuteUpdateAsync(set => set.SetProperty(x => x.RevokedAt, DateTimeOffset.UtcNow), cancellation);
        Audit("sessions.revoked", userId); await database.SaveChangesAsync(cancellation);
        if (transaction is not null) await transaction.CommitAsync(cancellation);
    }
    public async Task LogoutCookie(string rawToken, CancellationToken cancellation)
    {
        if (rawToken.Length > 256) return;
        var hash = TokenIssuer.Hash(rawToken);
        var family = await (from refresh in database.RefreshSessions join session in database.SessionFamilies on refresh.FamilyId equals session.Id where refresh.TokenHash == hash select session).SingleOrDefaultAsync(cancellation);
        if (family is not null) await Revoke(family.UserId, family.Id, cancellation);
    }
    public async Task ForgotPassword(string email, CancellationToken cancellation)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is null || !user.EmailConfirmed || user.IsDisabled) return;
        emails.Enqueue(email, "Reset your password", "auth/reset-password", new Dictionary<string, string> { ["email"] = email, ["token"] = await users.GeneratePasswordResetTokenAsync(user) });
        await database.SaveChangesAsync(cancellation);
    }
    public async Task ResendVerification(string email, CancellationToken cancellation)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is null || user.EmailConfirmed || user.IsDisabled) return;
        var subject = TokenIssuer.Hash(email.Trim().ToUpperInvariant());
        if (await database.SecurityEvents.AnyAsync(x => x.Action == "email.verification.requested" && x.Subject == subject && x.CreatedAt > DateTimeOffset.UtcNow.AddMinutes(-1), cancellation)) return;
        emails.Enqueue(email, "Verify your email", "auth/verify-email", new Dictionary<string,string> { ["email"] = email, ["token"] = await users.GenerateEmailConfirmationTokenAsync(user) });
        Audit("email.verification.requested",user.Id,subject:subject); await database.SaveChangesAsync(cancellation);
    }
    public async Task ResetPassword(ResetPasswordRequest request, CancellationToken cancellation)
    {
        var user = await users.FindByEmailAsync(request.Email) ?? throw Unauthorized();
        await using var transaction = await database.Database.BeginTransactionAsync(cancellation);
        if (!(await users.ResetPasswordAsync(user, request.Token, request.Password)).Succeeded) throw Unauthorized();
        await Revoke(user.Id, null, cancellation); Audit("password.reset", user.Id);
        await database.SaveChangesAsync(cancellation); await transaction.CommitAsync(cancellation);
    }
}
