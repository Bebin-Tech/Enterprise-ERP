namespace BebinEnterprise.Infrastructure.Tenancy;

public static class TenantSecuritySql
{
    public const string Predicate = """
        CREATE FUNCTION [tenant].[CompanyPredicate](@CompanyId uniqueidentifier)
        RETURNS TABLE WITH SCHEMABINDING AS RETURN
        SELECT 1 AS [Allowed] WHERE @CompanyId = TRY_CONVERT(uniqueidentifier, SESSION_CONTEXT(N'CompanyId'));
        """;
    public static readonly string Policy = "CREATE SECURITY POLICY [tenant].[CompanyIsolation] " + string.Join(", ",
        new[] { "Roles", "RolePermissions", "UserRoles", "AuditLogs", "OutboxMessages", "IdempotencyRecords" }
            .SelectMany(table => new[] { $"ADD FILTER PREDICATE [tenant].[CompanyPredicate]([CompanyId]) ON [tenant].[{table}]", $"ADD BLOCK PREDICATE [tenant].[CompanyPredicate]([CompanyId]) ON [tenant].[{table}] AFTER INSERT", $"ADD BLOCK PREDICATE [tenant].[CompanyPredicate]([CompanyId]) ON [tenant].[{table}] AFTER UPDATE" })) + " WITH (STATE = ON, SCHEMABINDING = ON);";
    public static readonly string ForeignKeys = string.Join('\n', new[] { "Roles", "RolePermissions", "UserRoles", "AuditLogs", "OutboxMessages", "IdempotencyRecords" }.SelectMany(table => new[]
    {
        $"ALTER TABLE [tenant].[{table}] ADD CONSTRAINT [FK_{table}_Company] FOREIGN KEY ([CompanyId]) REFERENCES [control].[Companies]([Id]);",
        $"ALTER TABLE [tenant].[{table}] ADD CONSTRAINT [FK_{table}_ActorMembership] FOREIGN KEY ([CompanyId],[CreatedBy]) REFERENCES [control].[Memberships]([CompanyId],[UserId]);"
    })) + """
        ALTER TABLE [tenant].[UserRoles] ADD CONSTRAINT [FK_UserRoles_Membership] FOREIGN KEY ([CompanyId],[MembershipId]) REFERENCES [control].[Memberships]([CompanyId],[Id]);
        ALTER TABLE [tenant].[RolePermissions] ADD CONSTRAINT [FK_RolePermissions_Catalog] FOREIGN KEY ([Permission]) REFERENCES [control].[PermissionDefinition]([Code]);
        """;
    public const string VersionProcedure = """
        CREATE OR ALTER PROCEDURE [control].[BumpAuthorizationVersion] @MembershipId uniqueidentifier
        WITH EXECUTE AS OWNER AS
        BEGIN
          SET NOCOUNT ON;
          UPDATE [control].[Memberships] SET [AuthorizationVersion]=[AuthorizationVersion]+1
          WHERE [Id]=@MembershipId AND [CompanyId]=TRY_CONVERT(uniqueidentifier,SESSION_CONTEXT(N'CompanyId'));
          IF @@ROWCOUNT<>1 THROW 51000, 'Membership is not in the active company.', 1;
        END;
        """;
}
