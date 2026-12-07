using Microsoft.EntityFrameworkCore;
using BebinEnterprise.Infrastructure.Tenancy;
using BebinEnterprise.Application.Contracts;

namespace BebinEnterprise.Infrastructure.Persistence;

public sealed class EnterpriseDbContext(DbContextOptions<EnterpriseDbContext> options, TenantContext? tenant = null) : DbContext(options)
{
    public Guid? CurrentCompanyId => tenant?.CompanyId;
    public DbSet<InstallationRecord> InstallationRecords => Set<InstallationRecord>();
    public DbSet<CompanyRole> CompanyRoles => Set<CompanyRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<TenantAuditLog> AuditLogs => Set<TenantAuditLog>();
    public DbSet<TenantOutboxMessage> OutboxMessages => Set<TenantOutboxMessage>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("system");
        modelBuilder.Entity<InstallationRecord>(entity =>
        {
            entity.ToTable("InstallationRecords");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Version).HasMaxLength(50).IsRequired();
            entity.Property(record => record.CreatedAt).HasColumnType("datetime2(7)").HasDefaultValueSql("SYSUTCDATETIME()");
        });
        ConfigureTenant<CompanyRole>(modelBuilder, "Roles");
        ConfigureTenant<RolePermission>(modelBuilder, "RolePermissions");
        ConfigureTenant<UserRole>(modelBuilder, "UserRoles");
        ConfigureTenant<TenantAuditLog>(modelBuilder, "AuditLogs");
        ConfigureTenant<TenantOutboxMessage>(modelBuilder, "OutboxMessages");
        ConfigureTenant<IdempotencyRecord>(modelBuilder, "IdempotencyRecords");
        modelBuilder.Entity<CompanyRole>().Property(x => x.Name).HasMaxLength(80);
        modelBuilder.Entity<CompanyRole>().HasIndex(x => new { x.CompanyId, x.Name }).IsUnique();
        modelBuilder.Entity<RolePermission>().Property(x => x.Permission).HasMaxLength(100);
        modelBuilder.Entity<RolePermission>().Property(x => x.Scope).HasMaxLength(30);
        modelBuilder.Entity<RolePermission>().HasOne<CompanyRole>().WithMany().HasForeignKey(x => new { x.CompanyId, x.RoleId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<RolePermission>().HasIndex(x => new { x.CompanyId, x.RoleId, x.Permission, x.Scope }).IsUnique();
        modelBuilder.Entity<UserRole>().HasOne<CompanyRole>().WithMany().HasForeignKey(x => new { x.CompanyId, x.RoleId }).HasPrincipalKey(x => new { x.CompanyId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<UserRole>().HasIndex(x => new { x.CompanyId, x.MembershipId, x.RoleId }).IsUnique();
        modelBuilder.Entity<TenantAuditLog>().Property(x => x.Action).HasMaxLength(100);
        modelBuilder.Entity<TenantAuditLog>().Property(x => x.Subject).HasMaxLength(200);
        modelBuilder.Entity<TenantOutboxMessage>().Property(x => x.EventType).HasMaxLength(100);
        modelBuilder.Entity<TenantOutboxMessage>().Property(x => x.Payload).HasMaxLength(8000);
        modelBuilder.Entity<IdempotencyRecord>().Property(x => x.KeyHash).HasMaxLength(64);
        modelBuilder.Entity<IdempotencyRecord>().Property(x => x.RequestHash).HasMaxLength(64);
        modelBuilder.Entity<IdempotencyRecord>().HasIndex(x => new { x.CompanyId, x.CreatedBy, x.KeyHash }).IsUnique();
    }

    private void ConfigureTenant<T>(ModelBuilder model, string table) where T : TenantEntity
    {
        model.Entity<T>(entity =>
        {
            entity.HasBaseType((Type?)null);
            entity.ToTable(table, "tenant"); entity.HasKey(x => x.Id);
            entity.HasAlternateKey(x => new { x.CompanyId, x.Id });
            entity.Property(x => x.Version).IsRowVersion();
            entity.HasQueryFilter(x => CurrentCompanyId != null && x.CompanyId == CurrentCompanyId);
        });
    }
    private void GuardWrites()
    {
        foreach (var entry in ChangeTracker.Entries<TenantEntity>().Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            if (tenant?.CompanyId is null || tenant.UserId is null) throw new ApiFault(403, "tenant.required", "A company context is required.");
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.CompanyId != Guid.Empty && entry.Entity.CompanyId != tenant.CompanyId) throw new ApiFault(403, "tenant.mismatch", "Invalid resource ownership.");
                entry.Entity.CompanyId = tenant.CompanyId.Value; entry.Entity.CreatedBy = tenant.UserId.Value;
            }
            else
            {
                if (entry.Entity.CompanyId != tenant.CompanyId || entry.Property(x => x.CompanyId).IsModified) throw new ApiFault(403, "tenant.mismatch", "Invalid resource ownership.");
                if (entry.Entity is TenantAuditLog or TenantOutboxMessage or IdempotencyRecord) throw new ApiFault(409, "record.immutable", "This record cannot be changed.");
                entry.Entity.UpdatedAt = DateTimeOffset.UtcNow;
                if (entry.Property(x => x.CreatedBy).IsModified || entry.Property(x => x.CreatedAt).IsModified) throw new ApiFault(403, "audit.immutable", "Creation metadata is immutable.");
            }
        }
    }
    public override int SaveChanges(bool acceptAllChangesOnSuccess) { GuardWrites(); return base.SaveChanges(acceptAllChangesOnSuccess); }
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default) { GuardWrites(); return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken); }
}
