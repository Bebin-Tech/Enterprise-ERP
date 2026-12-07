namespace BebinEnterprise.Infrastructure.Persistence;

// Technical installation metadata only. No business or tenant data exists in Phase 2.
public sealed class InstallationRecord
{
    public Guid Id { get; set; }
    public required string Version { get; set; }
    public DateTime CreatedAt { get; set; }
}
