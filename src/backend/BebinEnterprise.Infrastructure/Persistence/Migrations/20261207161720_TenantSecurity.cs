using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BebinEnterprise.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261207161720_TenantSecurity : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "tenant");

        migrationBuilder.CreateTable(
            name: "AuditLogs",
            schema: "tenant",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Action = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Subject = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditLogs", x => x.Id);
                table.UniqueConstraint("AK_AuditLogs_CompanyId_Id", x => new { x.CompanyId, x.Id });
            });

        migrationBuilder.CreateTable(
            name: "IdempotencyRecords",
            schema: "tenant",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                KeyHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                RequestHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                ResultId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_IdempotencyRecords", x => x.Id);
                table.UniqueConstraint("AK_IdempotencyRecords_CompanyId_Id", x => new { x.CompanyId, x.Id });
            });

        migrationBuilder.CreateTable(
            name: "OutboxMessages",
            schema: "tenant",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EventType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Payload = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
                CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OutboxMessages", x => x.Id);
                table.UniqueConstraint("AK_OutboxMessages_CompanyId_Id", x => new { x.CompanyId, x.Id });
            });

        migrationBuilder.CreateTable(
            name: "Roles",
            schema: "tenant",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Roles", x => x.Id);
                table.UniqueConstraint("AK_Roles_CompanyId_Id", x => new { x.CompanyId, x.Id });
            });

        migrationBuilder.CreateTable(
            name: "RolePermissions",
            schema: "tenant",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Permission = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Scope = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RolePermissions", x => x.Id);
                table.UniqueConstraint("AK_RolePermissions_CompanyId_Id", x => new { x.CompanyId, x.Id });
                table.ForeignKey(
                    name: "FK_RolePermissions_Roles_CompanyId_RoleId",
                    columns: x => new { x.CompanyId, x.RoleId },
                    principalSchema: "tenant",
                    principalTable: "Roles",
                    principalColumns: new[] { "CompanyId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "UserRoles",
            schema: "tenant",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                MembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserRoles", x => x.Id);
                table.UniqueConstraint("AK_UserRoles_CompanyId_Id", x => new { x.CompanyId, x.Id });
                table.ForeignKey(
                    name: "FK_UserRoles_Roles_CompanyId_RoleId",
                    columns: x => new { x.CompanyId, x.RoleId },
                    principalSchema: "tenant",
                    principalTable: "Roles",
                    principalColumns: new[] { "CompanyId", "Id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_IdempotencyRecords_CompanyId_CreatedBy_KeyHash",
            schema: "tenant",
            table: "IdempotencyRecords",
            columns: new[] { "CompanyId", "CreatedBy", "KeyHash" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RolePermissions_CompanyId_RoleId_Permission_Scope",
            schema: "tenant",
            table: "RolePermissions",
            columns: new[] { "CompanyId", "RoleId", "Permission", "Scope" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Roles_CompanyId_Name",
            schema: "tenant",
            table: "Roles",
            columns: new[] { "CompanyId", "Name" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_UserRoles_CompanyId_MembershipId_RoleId",
            schema: "tenant",
            table: "UserRoles",
            columns: new[] { "CompanyId", "MembershipId", "RoleId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_UserRoles_CompanyId_RoleId",
            schema: "tenant",
            table: "UserRoles",
            columns: new[] { "CompanyId", "RoleId" });
        migrationBuilder.Sql(BebinEnterprise.Infrastructure.Tenancy.TenantSecuritySql.Predicate);
        migrationBuilder.Sql(BebinEnterprise.Infrastructure.Tenancy.TenantSecuritySql.Policy);
        migrationBuilder.Sql(BebinEnterprise.Infrastructure.Tenancy.TenantSecuritySql.ForeignKeys);
        migrationBuilder.Sql(BebinEnterprise.Infrastructure.Tenancy.TenantSecuritySql.VersionProcedure);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP PROCEDURE IF EXISTS [control].[BumpAuthorizationVersion]; DROP SECURITY POLICY [tenant].[CompanyIsolation]; DROP FUNCTION [tenant].[CompanyPredicate];" );
        migrationBuilder.DropTable(
            name: "AuditLogs",
            schema: "tenant");

        migrationBuilder.DropTable(
            name: "IdempotencyRecords",
            schema: "tenant");

        migrationBuilder.DropTable(
            name: "OutboxMessages",
            schema: "tenant");

        migrationBuilder.DropTable(
            name: "RolePermissions",
            schema: "tenant");

        migrationBuilder.DropTable(
            name: "UserRoles",
            schema: "tenant");

        migrationBuilder.DropTable(
            name: "Roles",
            schema: "tenant");
    }
}
