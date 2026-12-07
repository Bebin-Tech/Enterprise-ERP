using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace BebinEnterprise.Infrastructure.Tenancy;

public sealed class TenantConnectionInterceptor(TenantContext tenant) : DbConnectionInterceptor
{
    private static void SetContext(DbConnection connection, Guid? companyId)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "EXEC sys.sp_set_session_context @key=N'CompanyId', @value=@company;";
        var parameter = command.CreateParameter(); parameter.ParameterName = "@company"; parameter.Value = (object?)companyId ?? DBNull.Value;
        command.Parameters.Add(parameter); command.ExecuteNonQuery();
    }
    private static async Task SetContextAsync(DbConnection connection, Guid? companyId, CancellationToken cancellation)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "EXEC sys.sp_set_session_context @key=N'CompanyId', @value=@company;";
        var parameter = command.CreateParameter(); parameter.ParameterName = "@company"; parameter.Value = (object?)companyId ?? DBNull.Value;
        command.Parameters.Add(parameter); await command.ExecuteNonQueryAsync(cancellation);
    }
    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData) => SetContext(connection, tenant.CompanyId);
    public override Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default) => SetContextAsync(connection, tenant.CompanyId, cancellationToken);
    public override InterceptionResult ConnectionClosing(DbConnection connection, ConnectionEventData eventData, InterceptionResult result) { SetContext(connection, null); return result; }
    public override async ValueTask<InterceptionResult> ConnectionClosingAsync(DbConnection connection, ConnectionEventData eventData, InterceptionResult result) { await SetContextAsync(connection, null, CancellationToken.None); return result; }
}
