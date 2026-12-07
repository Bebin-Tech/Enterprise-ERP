using System.Security.Claims;
using BebinEnterprise.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace BebinEnterprise.API.Authorization;

public sealed record PermissionRequirement(string Permission, string Scope) : IAuthorizationRequirement;
public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
    public override Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (!policyName.StartsWith("permission:", StringComparison.Ordinal)) return base.GetPolicyAsync(policyName);
        var parts = policyName.Split(':');
        if (parts.Length != 3) return Task.FromResult<AuthorizationPolicy?>(null);
        return Task.FromResult<AuthorizationPolicy?>(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().RequireClaim("aud", "bebin-company").AddRequirements(new PermissionRequirement(parts[1], parts[2])).Build());
    }
}
public sealed class PermissionHandler(PermissionService permissions, IHttpContextAccessor http) : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (!Guid.TryParse(context.User.FindFirstValue("sub"), out var user) || !Guid.TryParse(context.User.FindFirstValue("company"), out var company)) return;
        var grants = await permissions.Effective(user, company, http.HttpContext?.RequestAborted ?? CancellationToken.None);
        if (grants.TryGetValue(requirement.Permission, out var scopes) && scopes.Contains(requirement.Scope)) context.Succeed(requirement);
        // Branch/department policies remain denied until an actual resource and trusted assignments are available in Phase 4.
    }
}
