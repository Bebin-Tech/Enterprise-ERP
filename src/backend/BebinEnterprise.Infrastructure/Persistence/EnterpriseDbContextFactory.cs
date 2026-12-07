using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BebinEnterprise.Infrastructure.Persistence;

public sealed class EnterpriseDbContextFactory : IDesignTimeDbContextFactory<EnterpriseDbContext>
{
    public EnterpriseDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__SqlServer")
            ?? throw new InvalidOperationException("Set ConnectionStrings__SqlServer before running migrations. Never put credentials in source.");
        var options = new DbContextOptionsBuilder<EnterpriseDbContext>()
            .UseSqlServer(connection, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "system"))
            .Options;
        return new EnterpriseDbContext(options);
    }
}
