using FluentValidation;

namespace BebinEnterprise.Application.Contracts;

public sealed record RegisterCompanyRequest(string CompanyName, string CompanySlug, string Email, string Password, string TimeZone, string Currency);
public sealed record LoginRequest(string Email, string Password, string? MfaCode = null, string? RecoveryCode = null);
public sealed record EmailTokenRequest(string Email, string Token);
public sealed record EmailRequest(string Email);
public sealed record ResetPasswordRequest(string Email, string Token, string Password);
public sealed record CompanySelectionRequest(Guid MembershipId);
public sealed record PasswordRequest(string Password);
public sealed record ConfirmMfaRequest(string Password, string Code);
public sealed record InvitationRequest(string Email, string RoleCode);
public sealed record AcceptInvitationRequest(string Token, string Password);
public sealed record CompanyStateRequest(string Reason, string Version);
public sealed record PermissionGrantDto(string Permission, string Scope);
public sealed record CreateRoleRequest(string Name, PermissionGrantDto[] Permissions);
public sealed record AssignRoleRequest(Guid UserId, Guid RoleId);
public sealed record MembershipDto(Guid Id, Guid CompanyId, string CompanyName, string Status);
public sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt, string Audience, Guid? CompanyId);
public sealed record AuthIssue(AuthResponse Response, string RefreshToken, DateTimeOffset RefreshExpiresAt);

public sealed class RegisterCompanyValidator : AbstractValidator<RegisterCompanyRequest>
{
    public RegisterCompanyValidator()
    {
        RuleFor(x => x.CompanyName).NotEmpty().MaximumLength(160);
        RuleFor(x => x.CompanySlug).Matches("^[a-z0-9][a-z0-9-]{2,62}$");
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(254);
        RuleFor(x => x.Password).MinimumLength(12).MaximumLength(128);
        RuleFor(x => x.Currency).Matches("^[A-Z]{3}$");
        RuleFor(x => x.TimeZone).NotEmpty().MaximumLength(100).Must(value =>
        {
            try { _ = TimeZoneInfo.FindSystemTimeZoneById(value); return true; }
            catch (TimeZoneNotFoundException) { return false; }
            catch (InvalidTimeZoneException) { return false; }
        });
    }
}
