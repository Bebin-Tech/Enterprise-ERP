using BebinEnterprise.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using BebinEnterprise.Infrastructure.Identity;

namespace BebinEnterprise.Infrastructure.Persistence;

public sealed class DatabaseReadiness(EnterpriseDbContext database, ILogger<DatabaseReadiness> logger, ControlDbContext control) : IDatabaseReadiness
{
    public async Task<bool> IsReadyAsync(CancellationToken cancellationToken)
    {
        try
        {
            await database.Database.OpenConnectionAsync(cancellationToken);
            try
            {
                if ((await database.Database.GetPendingMigrationsAsync(cancellationToken)).Any()) return false;
                // Also verifies schema access rather than accepting TCP connectivity alone.
                _ = await database.InstallationRecords.AsNoTracking().AnyAsync(cancellationToken);
                if ((await control.Database.GetPendingMigrationsAsync(cancellationToken)).Any()) return false;
                _ = await control.Companies.AsNoTracking().AnyAsync(cancellationToken);
                return true;
            }
            finally { await database.Database.CloseConnectionAsync(); }
        }
        catch (SqlException exception)
        {
            logger.LogWarning("SQL readiness failed with error {SqlErrorNumber}, state {SqlErrorState}", exception.Number, exception.State);
            throw;
        }
    }
}
