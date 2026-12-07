using BebinEnterprise.Domain.Modules.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BebinEnterprise.Infrastructure.Identity;

// Global authentication/lifecycle metadata only. The control SQL principal cannot read tenant business tables.
public sealed class ControlDbContext(DbContextOptions<ControlDbContext> options) : IdentityDbContext<EnterpriseUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<CompanyMembership> Memberships => Set<CompanyMembership>();
    public DbSet<SessionFamily> SessionFamilies => Set<SessionFamily>();
    public DbSet<RefreshSession> RefreshSessions => Set<RefreshSession>();
    public DbSet<SecurityEvent> SecurityEvents => Set<SecurityEvent>();
    public DbSet<EmailOutboxMessage> EmailOutbox => Set<EmailOutboxMessage>();
    public DbSet<Invitation> Invitations => Set<Invitation>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.HasDefaultSchema("control");
        model.Entity<EnterpriseUser>().HasIndex(x => x.NormalizedEmail).IsUnique();
        model.Entity<Company>(entity =>
        {
            entity.Property(x => x.Name).HasMaxLength(160);
            entity.Property(x => x.Slug).HasMaxLength(63);
            entity.HasIndex(x => x.Slug).IsUnique();
            entity.Property(x => x.Status).HasMaxLength(30);
            entity.Property(x => x.Currency).HasMaxLength(3);
            entity.Property(x => x.TimeZone).HasMaxLength(100);
            entity.Property(x => x.Version).IsRowVersion();
        });
        model.Entity<RoleTemplate>(entity => { entity.HasKey(x => x.Code); entity.Property(x => x.Code).HasMaxLength(40); entity.HasData(PermissionCatalog.CompanyRoles.Select(code => new RoleTemplate { Code = code })); });
        model.Entity<PermissionDefinition>(entity => { entity.HasKey(x => x.Code); entity.Property(x => x.Code).HasMaxLength(100); entity.HasData(PermissionCatalog.All.Select(code => new PermissionDefinition { Code = code })); });
        model.Entity<CompanyMembership>(entity =>
        {
            entity.HasAlternateKey(x => new { x.CompanyId, x.Id });
            entity.HasIndex(x => new { x.CompanyId, x.UserId }).IsUnique();
            entity.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<EnterpriseUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<RoleTemplate>().WithMany().HasForeignKey(x => x.RoleCode).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.Version).IsRowVersion();
        });
        model.Entity<SessionFamily>(entity =>
        {
            entity.HasOne<EnterpriseUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<CompanyMembership>().WithMany().HasForeignKey(x => x.MembershipId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.StampHash).HasMaxLength(64);
            entity.Property(x => x.Audience).HasMaxLength(40);
            entity.HasIndex(x => new { x.UserId, x.RevokedAt });
            entity.Property(x => x.Version).IsRowVersion();
        });
        model.Entity<RefreshSession>(entity =>
        {
            entity.HasOne<SessionFamily>().WithMany().HasForeignKey(x => x.FamilyId).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.TokenHash).HasMaxLength(64);
            entity.HasIndex(x => x.TokenHash).IsUnique();
            entity.Property(x => x.Version).IsRowVersion();
        });
        model.Entity<SecurityEvent>(entity =>
        {
            entity.Property(x => x.Action).HasMaxLength(80);
            entity.Property(x => x.Subject).HasMaxLength(200);
            entity.HasIndex(x => new { x.CompanyId, x.CreatedAt });
        });
        model.Entity<EmailOutboxMessage>(entity =>
        {
            entity.Property(x => x.ProtectedPayload).HasMaxLength(16000);
            entity.Property(x => x.Version).IsRowVersion();
            entity.HasIndex(x => new { x.DeliveredAt, x.AvailableAt });
        });
        model.Entity<Invitation>(entity =>
        {
            entity.Property(x => x.Email).HasMaxLength(254);
            entity.Property(x => x.RoleCode).HasMaxLength(40);
            entity.Property(x => x.TokenHash).HasMaxLength(64);
            entity.HasIndex(x => x.TokenHash).IsUnique();
            entity.HasOne<Company>().WithMany().HasForeignKey(x => x.CompanyId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<RoleTemplate>().WithMany().HasForeignKey(x => x.RoleCode).OnDelete(DeleteBehavior.Restrict);
            entity.Property(x => x.Version).IsRowVersion();
        });
    }
}

public sealed class ControlDbContextFactory : IDesignTimeDbContextFactory<ControlDbContext>
{
    public ControlDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Control") ?? throw new InvalidOperationException("Set the authorized control migration connection.");
        return new ControlDbContext(new DbContextOptionsBuilder<ControlDbContext>().UseSqlServer(connection,
            sql => sql.MigrationsHistoryTable("__ControlMigrationsHistory", "control")).Options);
    }
}
