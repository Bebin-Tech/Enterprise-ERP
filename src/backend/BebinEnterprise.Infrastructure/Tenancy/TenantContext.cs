namespace BebinEnterprise.Infrastructure.Tenancy;

public sealed class TenantContext
{
    public Guid? CompanyId { get; private set; }
    public Guid? UserId { get; private set; }
    public Guid? MembershipId { get; private set; }
    public void Initialize(Guid companyId, Guid userId, Guid membershipId)
    {
        if (CompanyId is not null) throw new InvalidOperationException("Tenant context cannot be changed within a request.");
        CompanyId = companyId; UserId = userId; MembershipId = membershipId;
    }
}
