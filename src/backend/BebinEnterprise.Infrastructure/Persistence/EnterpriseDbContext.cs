using Microsoft.EntityFrameworkCore;

namespace BebinEnterprise.Infrastructure.Persistence;

public sealed class EnterpriseDbContext(DbContextOptions<EnterpriseDbContext> options) : DbContext(options)
{
    public DbSet<InstallationRecord> InstallationRecords => Set<InstallationRecord>();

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
    }
}
