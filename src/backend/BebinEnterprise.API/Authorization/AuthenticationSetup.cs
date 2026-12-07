using System.Security.Claims;
using BebinEnterprise.Infrastructure.Identity;
using BebinEnterprise.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace BebinEnterprise.API.Authorization;

public static class AuthenticationSetup
{
    public static IServiceCollection AddEnterpriseAuthentication(this IServiceCollection services, AuthOptions options, TokenIssuer issuer)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(jwt =>
        {
            jwt.MapInboundClaims = false;
            jwt.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true, ValidIssuer = options.Issuer, ValidateAudience = true,
                ValidAudiences = ["bebin-company", "bebin-selection", "bebin-platform"],
                ValidateLifetime = true, ValidateIssuerSigningKey = true, IssuerSigningKey = issuer.Key,
                ValidAlgorithms = [SecurityAlgorithms.RsaSha256], ClockSkew = TimeSpan.FromSeconds(15)
            };
            jwt.Events = new JwtBearerEvents
            {
                OnTokenValidated = async context =>
                {
                    var principal = context.Principal!;
                    var database = context.HttpContext.RequestServices.GetRequiredService<ControlDbContext>();
                    if (!Guid.TryParse(principal.FindFirstValue("sub"), out var userId) || !Guid.TryParse(principal.FindFirstValue("sid"), out var familyId)) { context.Fail("Invalid session."); return; }
                    var family = await database.SessionFamilies.AsNoTracking().SingleOrDefaultAsync(x => x.Id == familyId && x.UserId == userId, context.HttpContext.RequestAborted);
                    var user = await database.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == userId, context.HttpContext.RequestAborted);
                    if (family is null || user is null || user.IsDisabled || !user.EmailConfirmed || family.RevokedAt is not null || family.ExpiresAt <= DateTimeOffset.UtcNow
                        || family.StampHash != TokenIssuer.Hash(user.SecurityStamp ?? "") || family.StampHash != principal.FindFirstValue("sv") || family.Audience != principal.FindFirstValue("aud")) { context.Fail("Session is no longer valid."); return; }
                    if (family.Audience == "bebin-company")
                    {
                        var member = await database.Memberships.AsNoTracking().SingleOrDefaultAsync(x => x.Id == family.MembershipId && x.UserId == userId && x.IsActive, context.HttpContext.RequestAborted);
                        if (member is null || member.CompanyId.ToString() != principal.FindFirstValue("company") || member.Id.ToString() != principal.FindFirstValue("membership") || member.AuthorizationVersion.ToString(System.Globalization.CultureInfo.InvariantCulture) != principal.FindFirstValue("av")
                            || !await database.Companies.AnyAsync(x => x.Id == member.CompanyId && x.Status == "Active", context.HttpContext.RequestAborted)) { context.Fail("Membership is no longer valid."); return; }
                        context.HttpContext.RequestServices.GetRequiredService<TenantContext>().Initialize(member.CompanyId, userId, member.Id);
                    }
                    else if (family.Audience == "bebin-platform")
                    {
                        if (!await context.HttpContext.RequestServices.GetRequiredService<UserManager<EnterpriseUser>>().IsInRoleAsync(user, "SuperAdmin")) context.Fail("Platform access revoked.");
                    }
                    else if (family.MembershipId is not null || principal.HasClaim(c => c.Type == "company")) context.Fail("Invalid selection session.");
                },
                OnChallenge = async context =>
                {
                    context.HandleResponse(); context.Response.Headers.WWWAuthenticate = "Bearer";
                    await Results.Problem(statusCode: 401, title: "Authentication is required.").ExecuteAsync(context.HttpContext);
                },
                OnForbidden = context => Results.Problem(statusCode: 403, title: "You do not have permission for this action.").ExecuteAsync(context.HttpContext)
            };
        });
        services.AddAuthorization(authorization =>
        {
            authorization.AddPolicy("Platform", policy => policy.RequireAuthenticatedUser().RequireClaim("aud", "bebin-platform"));
            authorization.AddPolicy("Company", policy => policy.RequireAuthenticatedUser().RequireClaim("aud", "bebin-company"));
        });
        services.AddHttpContextAccessor();
        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddScoped<IAuthorizationHandler, PermissionHandler>();
        services.AddAntiforgery(antiforgery =>
        {
            antiforgery.HeaderName = "X-CSRF-TOKEN";
            antiforgery.Cookie.Name = "__Host-bebin-csrf";
            antiforgery.Cookie.Path = "/";
            antiforgery.Cookie.HttpOnly = true;
            antiforgery.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            antiforgery.Cookie.SameSite = SameSiteMode.Strict;
        });
        return services;
    }
}
