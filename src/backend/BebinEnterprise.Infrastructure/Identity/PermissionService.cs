using BebinEnterprise.Domain.Modules.Identity;
using BebinEnterprise.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BebinEnterprise.Infrastructure.Identity;

public sealed class PermissionService(ControlDbContext control, EnterpriseDbContext tenant)
{
    public async Task<Dictionary<string, HashSet<string>>> Effective(Guid userId, Guid companyId, CancellationToken cancellation)
    {
        var member = await control.Memberships.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == userId && x.CompanyId == companyId && x.IsActive, cancellation);
        if (member is null) return [];
        var result = PermissionCatalog.Template(member.RoleCode).ToDictionary(pair => pair.Key, pair => new HashSet<string> { pair.Value });
        var extra = await (from assignment in tenant.UserRoles join grant in tenant.RolePermissions on assignment.RoleId equals grant.RoleId
                           where assignment.MembershipId == member.Id select new { grant.Permission, grant.Scope }).ToListAsync(cancellation);
        foreach (var grant in extra)
        {
            if (!result.TryGetValue(grant.Permission, out var scopes)) result[grant.Permission] = scopes = [];
            scopes.Add(grant.Scope);
        }
        return result;
    }
}
