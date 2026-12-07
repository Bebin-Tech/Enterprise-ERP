namespace BebinEnterprise.Infrastructure.Tenancy;

public abstract class TenantEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CompanyId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UpdatedAt { get; set; }
    public Guid CreatedBy { get; set; }
    public byte[] Version { get; set; } = [];
}
public sealed class CompanyRole : TenantEntity { public required string Name { get; set; } }
public sealed class RolePermission : TenantEntity
{
    public Guid RoleId { get; set; }
    public required string Permission { get; set; }
    public required string Scope { get; set; }
}
public sealed class UserRole : TenantEntity { public Guid MembershipId { get; set; } public Guid RoleId { get; set; } }
public sealed class TenantAuditLog : TenantEntity { public required string Action { get; set; } public required string Subject { get; set; } }
public sealed class TenantOutboxMessage : TenantEntity { public required string EventType { get; set; } public required string Payload { get; set; } }
public sealed class IdempotencyRecord : TenantEntity { public required string KeyHash { get; set; } public required string RequestHash { get; set; } public Guid ResultId { get; set; } }
