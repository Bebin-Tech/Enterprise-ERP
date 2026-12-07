using BebinEnterprise.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using BebinEnterprise.Infrastructure.Identity;

namespace BebinEnterprise.IntegrationTests;

public sealed class SqlMigrationTests
{
    [Fact]
    public async Task RuntimePrincipalCanReadButCannotWriteInstallationMetadata()
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__SqlServer")
            ?? throw new InvalidOperationException("Load Use-LocalEnvironment.ps1 before SQL integration tests.");
        await using var database = new EnterpriseDbContext(new DbContextOptionsBuilder<EnterpriseDbContext>().UseSqlServer(connection).Options);
        Assert.Empty(await database.InstallationRecords.ToListAsync());
        await using var transaction = await database.Database.BeginTransactionAsync();
        database.InstallationRecords.Add(new InstallationRecord { Id = Guid.NewGuid(), Version = "must-not-write", CreatedAt = DateTime.UtcNow });
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => database.SaveChangesAsync());
        Assert.Equal(229, Assert.IsType<SqlException>(error.InnerException).Number);
        await transaction.RollbackAsync();
    }

    [Fact]
    public async Task MigrationIsRepeatableAndTransactionRollbackPersistsNoRows()
    {
        var administratorPassword = Environment.GetEnvironmentVariable("MSSQL_SA_PASSWORD")
            ?? throw new InvalidOperationException("Load Use-LocalEnvironment.ps1; SQL integration tests are not skipped when SQL is missing.");
        var databaseName = "BebinEnterprise_Phase2Tests_" + Guid.NewGuid().ToString("N");
        var connection = new SqlConnectionStringBuilder
        {
            DataSource = "127.0.0.1,14333", InitialCatalog = databaseName,
            UserID = "sa", Password = administratorPassword, Encrypt = true, TrustServerCertificate = true
        };
        await using var database = new EnterpriseDbContext(new DbContextOptionsBuilder<EnterpriseDbContext>()
            .UseSqlServer(connection.ConnectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "system")).Options);
        try
        {
            await using (var control = new ControlDbContext(new DbContextOptionsBuilder<ControlDbContext>().UseSqlServer(connection.ConnectionString, sql => sql.MigrationsHistoryTable("__ControlMigrationsHistory", "control")).Options)) await control.Database.MigrateAsync();
            await database.Database.MigrateAsync();
            await database.Database.MigrateAsync();
            Assert.Empty(await database.Database.GetPendingMigrationsAsync());
            Assert.Equal(2, (await database.Database.GetAppliedMigrationsAsync()).Count());
            await using (var transaction = await database.Database.BeginTransactionAsync())
            {
                database.InstallationRecords.Add(new InstallationRecord { Id = Guid.NewGuid(), Version = "test-only", CreatedAt = DateTime.UtcNow });
                await database.SaveChangesAsync();
                await transaction.RollbackAsync();
            }
            database.ChangeTracker.Clear();
            Assert.Empty(await database.InstallationRecords.ToListAsync());
        }
        finally
        {
            // Only the unique database created by this test can be deleted.
            Assert.StartsWith("BebinEnterprise_Phase2Tests_", database.Database.GetDbConnection().Database);
            await database.Database.EnsureDeletedAsync();
        }
    }
}
