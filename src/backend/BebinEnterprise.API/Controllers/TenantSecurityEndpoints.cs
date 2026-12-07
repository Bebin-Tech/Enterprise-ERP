using System.Security.Claims;
using System.Text.Json;
using BebinEnterprise.Application.Contracts;
using BebinEnterprise.Domain.Modules.Identity;
using BebinEnterprise.Infrastructure.Identity;
using BebinEnterprise.Infrastructure.Persistence;
using BebinEnterprise.Infrastructure.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace BebinEnterprise.API.Controllers;

public static class TenantSecurityEndpoints
{
    public static void MapTenantSecurityEndpoints(this WebApplication app)
    {
        var company = app.MapGroup("/api/v1").RequireAuthorization("Company");
        company.MapGet("/company", async (TenantContext tenant, ControlDbContext control, CancellationToken cancellation) => Results.Ok(await control.Companies.AsNoTracking().Where(x => x.Id == tenant.CompanyId).Select(x => new { x.Id, x.Name, x.Slug, x.Currency, x.TimeZone, x.Status }).SingleAsync(cancellation))).RequireAuthorization("permission:organization.company.read:Company");
        company.MapGet("/permissions", () => Results.Ok(PermissionCatalog.All)).RequireAuthorization("permission:identity.roles.read:Company");
        company.MapGet("/role-templates", () => Results.Ok(PermissionCatalog.CompanyRoles)).RequireAuthorization("permission:identity.roles.read:Company");
        company.MapGet("/roles", async (EnterpriseDbContext database, CancellationToken cancellation) => Results.Ok(await database.CompanyRoles.AsNoTracking().OrderBy(x => x.Name).Take(100).Select(x => new { x.Id, x.Name, x.CreatedAt, version = Convert.ToBase64String(x.Version) }).ToListAsync(cancellation))).RequireAuthorization("permission:identity.roles.read:Company");
        company.MapGet("/roles/{id:guid}", async (Guid id, EnterpriseDbContext database, CancellationToken cancellation) =>
        {
            var role = await database.CompanyRoles.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, cancellation);
            if (role is null) return Results.NotFound();
            var grants = await database.RolePermissions.AsNoTracking().Where(x => x.RoleId == id).Select(x => new PermissionGrantDto(x.Permission, x.Scope)).ToListAsync(cancellation);
            return Results.Ok(new { role.Id, role.Name, permissions = grants, version = Convert.ToBase64String(role.Version) });
        }).RequireAuthorization("permission:identity.roles.read:Company");
        var changes = company.MapGroup("").WithCsrf();
        changes.MapPost("/roles", async (CreateRoleRequest request, HttpContext context, EnterpriseDbContext database, PermissionService permissionService, TenantContext tenant, CancellationToken cancellation) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 80 || request.Permissions.Any(grant => grant is null) || request.Permissions.Length > PermissionCatalog.All.Length || request.Permissions.Distinct().Count() != request.Permissions.Length) throw new ApiFault(400, "role.invalid", "Check the role name and permissions.");
            var key = context.Request.Headers["Idempotency-Key"].ToString();
            if (key.Length is < 8 or > 128) throw new ApiFault(400, "idempotency.required", "Supply an Idempotency-Key between 8 and 128 characters.");
            var hash = TokenIssuer.Hash("roles.create:" + key); var requestHash = TokenIssuer.Hash(JsonSerializer.Serialize(request));
            var previous = await database.IdempotencyRecords.AsNoTracking().SingleOrDefaultAsync(x => x.KeyHash == hash && x.CreatedBy == tenant.UserId, cancellation);
            if (previous is not null)
            {
                if (previous.RequestHash != requestHash) throw new ApiFault(409, "idempotency.conflict", "This key was already used for different input.");
                return Results.Ok(new { id = previous.ResultId });
            }
            var own = await permissionService.Effective(tenant.UserId!.Value, tenant.CompanyId!.Value, cancellation);
            foreach (var grant in request.Permissions)
                if (!PermissionCatalog.All.Contains(grant.Permission) || grant.Scope is not ("Company" or "Self") || !own.TryGetValue(grant.Permission, out var scopes) || !(scopes.Contains("Company") || scopes.Contains(grant.Scope))) throw new ApiFault(403, "grant.escalation", "You cannot delegate these permissions or scopes.");
            var role = new CompanyRole { Name = request.Name.Trim() };
            database.CompanyRoles.Add(role);
            database.RolePermissions.AddRange(request.Permissions.Select(grant => new RolePermission { RoleId = role.Id, Permission = grant.Permission, Scope = grant.Scope }));
            database.AuditLogs.Add(new TenantAuditLog { Action = "role.created", Subject = role.Id.ToString() });
            database.OutboxMessages.Add(new TenantOutboxMessage { EventType = "identity.role.created.v1", Payload = JsonSerializer.Serialize(new { role.Id }) });
            database.IdempotencyRecords.Add(new IdempotencyRecord { KeyHash = hash, RequestHash = requestHash, ResultId = role.Id });
            try { await database.SaveChangesAsync(cancellation); }
            catch (DbUpdateException exception) when (exception.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
            {
                database.ChangeTracker.Clear();
                var completed = await database.IdempotencyRecords.AsNoTracking().SingleOrDefaultAsync(x => x.KeyHash == hash && x.CreatedBy == tenant.UserId, cancellation);
                if (completed is null) throw;
                if (completed.RequestHash != requestHash) throw new ApiFault(409, "idempotency.conflict", "This key was already used for different input.");
                return Results.Ok(new { id = completed.ResultId });
            }
            return Results.Created($"/api/v1/roles/{role.Id}", new { id = role.Id });
        }).RequireAuthorization("permission:identity.roles.manage:Company");
        changes.MapPost("/role-grants", async (AssignRoleRequest request, TenantContext tenant, ControlDbContext control, EnterpriseDbContext database, PermissionService permissions, CancellationToken cancellation) =>
        {
            var member = await control.Memberships.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == request.UserId && x.CompanyId == tenant.CompanyId && x.IsActive, cancellation);
            if (member is null || !await database.CompanyRoles.AnyAsync(x => x.Id == request.RoleId, cancellation)) return Results.NotFound();
            var grants = await database.RolePermissions.AsNoTracking().Where(x => x.RoleId == request.RoleId).ToListAsync(cancellation);
            var own = await permissions.Effective(tenant.UserId!.Value, tenant.CompanyId!.Value, cancellation);
            if (grants.Any(grant => !own.TryGetValue(grant.Permission, out var scopes) || !(scopes.Contains("Company") || scopes.Contains(grant.Scope)))) throw new ApiFault(403, "grant.escalation", "You cannot delegate these permissions.");
            await using var transaction = await database.Database.BeginTransactionAsync(cancellation);
            database.UserRoles.Add(new UserRole { MembershipId = member.Id, RoleId = request.RoleId });
            database.AuditLogs.Add(new TenantAuditLog { Action = "role.assigned", Subject = member.Id.ToString() });
            await database.SaveChangesAsync(cancellation);
            await database.Database.ExecuteSqlAsync($"EXEC [control].[BumpAuthorizationVersion] @MembershipId={member.Id}", cancellation);
            await transaction.CommitAsync(cancellation); return Results.NoContent();
        }).RequireAuthorization("permission:identity.grants.assign:Company");
        company.MapGet("/role-grants",async(EnterpriseDbContext database,CancellationToken cancellation)=>Results.Ok(await database.UserRoles.AsNoTracking().OrderBy(x=>x.CreatedAt).ThenBy(x=>x.Id).Select(x=>new {x.Id,x.MembershipId,x.RoleId}).Take(100).ToListAsync(cancellation))).RequireAuthorization("permission:identity.roles.read:Company");
        changes.MapDelete("/role-grants/{id:guid}",async(Guid id,EnterpriseDbContext database,TenantContext tenant,CancellationToken cancellation)=>
        {
            var grant=await database.UserRoles.SingleOrDefaultAsync(x=>x.Id==id,cancellation);
            if(grant is null)return Results.NotFound();
            await using var transaction=await database.Database.BeginTransactionAsync(cancellation);
            database.UserRoles.Remove(grant);
            database.AuditLogs.Add(new TenantAuditLog {Action="role.revoked",Subject=grant.MembershipId.ToString()});
            await database.SaveChangesAsync(cancellation);
            await database.Database.ExecuteSqlAsync($"EXEC [control].[BumpAuthorizationVersion] @MembershipId={grant.MembershipId}",cancellation);
            await transaction.CommitAsync(cancellation);return Results.NoContent();
        }).RequireAuthorization("permission:identity.grants.assign:Company");
        company.MapGet("/users", async (TenantContext tenant, ControlDbContext control, CancellationToken cancellation) => Results.Ok(await (from membership in control.Memberships.AsNoTracking() join user in control.Users on membership.UserId equals user.Id where membership.CompanyId == tenant.CompanyId select new { user.Id, user.Email, membershipId=membership.Id, membership.RoleCode, membership.IsActive }).OrderBy(user=>user.Email).ThenBy(user=>user.Id).Take(100).ToListAsync(cancellation))).RequireAuthorization("permission:identity.users.read:Company");
        changes.MapPost("/users/{id:guid}/disable", async (Guid id, TenantContext tenant, ControlDbContext control, AuthService service, CancellationToken cancellation) =>
        {
            if (id == tenant.UserId) throw new ApiFault(409, "membership.self", "You cannot disable your own membership.");
            await using var transaction = await control.Database.BeginTransactionAsync(cancellation);
            var companyId=tenant.CompanyId!.Value;
            var member = await control.Memberships.FromSql($"SELECT * FROM [control].[Memberships] WITH (UPDLOCK,HOLDLOCK) WHERE [UserId]={id} AND [CompanyId]={companyId}").SingleOrDefaultAsync(cancellation);
            if (member is null) return Results.NotFound();
            member.IsActive = false; member.AuthorizationVersion++;
            await control.SessionFamilies.Where(x => x.MembershipId == member.Id).ExecuteUpdateAsync(set => set.SetProperty(x => x.RevokedAt, DateTimeOffset.UtcNow), cancellation);
            service.Audit("membership.disabled", tenant.UserId, tenant.CompanyId, member.Id.ToString()); await control.SaveChangesAsync(cancellation); await transaction.CommitAsync(cancellation); return Results.NoContent();
        }).RequireAuthorization("permission:identity.users.disable:Company");
        company.MapGet("/audit-events", async (EnterpriseDbContext database, CancellationToken cancellation) => Results.Ok(await database.AuditLogs.AsNoTracking().OrderByDescending(x => x.CreatedAt).Take(100).Select(x => new { x.Id, x.Action, x.Subject, x.CreatedAt }).ToListAsync(cancellation))).RequireAuthorization("permission:audit.events.read:Company");
        MapPlatform(app);
    }
    private static void MapPlatform(WebApplication app)
    {
        var platform = app.MapGroup("/api/v1/platform").RequireAuthorization("Platform");
        platform.MapGet("/companies", async (ControlDbContext control, CancellationToken cancellation) => Results.Ok(await control.Companies.AsNoTracking().OrderBy(x => x.CreatedAt).Take(100).Select(x => new { x.Id, x.Name, x.Slug, x.Status, version = Convert.ToBase64String(x.Version) }).ToListAsync(cancellation)));
        var changes = platform.MapGroup("").WithCsrf();
        changes.MapPost("/companies/{id:guid}/{action}", async (Guid id, string action, CompanyStateRequest request, HttpContext context, ControlDbContext control, AuthService service, CancellationToken cancellation) =>
        {
            if (action is not ("activate" or "suspend")) return Results.NotFound();
            if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Length > 200) throw new ApiFault(400, "reason.required", "Provide a reason up to 200 characters.");
            await using var transaction = await control.Database.BeginTransactionAsync(cancellation);
            var company = await control.Companies.FromSql($"SELECT * FROM [control].[Companies] WITH (UPDLOCK,HOLDLOCK) WHERE [Id]={id}").SingleOrDefaultAsync(cancellation);
            if (company is null) return Results.NotFound();
            if (Convert.ToBase64String(company.Version) != request.Version) throw new ApiFault(412, "version.stale", "Reload the company before changing it.");
            if (action == "activate" && !await (from member in control.Memberships join user in control.Users on member.UserId equals user.Id where member.CompanyId == id && member.RoleCode == "CompanyAdmin" && user.EmailConfirmed && !user.IsDisabled select member.Id).AnyAsync(cancellation)) throw new ApiFault(409, "company.unverified", "A verified company administrator is required.");
            company.Status = action == "activate" ? "Active" : "Suspended";
            if (action == "suspend") await control.SessionFamilies.Where(x => control.Memberships.Where(member => member.CompanyId == id).Select(member => (Guid?)member.Id).Contains(x.MembershipId)).ExecuteUpdateAsync(set => set.SetProperty(x => x.RevokedAt, DateTimeOffset.UtcNow), cancellation);
            service.Audit($"company.{action}", AuthenticationEndpoints.UserId(context), id, request.Reason);
            await control.SaveChangesAsync(cancellation); await transaction.CommitAsync(cancellation); return Results.NoContent();
        });
    }
}
