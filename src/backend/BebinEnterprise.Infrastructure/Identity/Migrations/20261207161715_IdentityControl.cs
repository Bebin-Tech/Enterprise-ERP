using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BebinEnterprise.Infrastructure.Identity.Migrations;

/// <inheritdoc />
public partial class _20261207161715_IdentityControl : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "control");

        migrationBuilder.CreateTable(
            name: "AspNetRoles",
            schema: "control",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                NormalizedName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetRoles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUsers",
            schema: "control",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                IsDisabled = table.Column<bool>(type: "bit", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                NormalizedUserName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                NormalizedEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                EmailConfirmed = table.Column<bool>(type: "bit", nullable: false),
                PasswordHash = table.Column<string>(type: "nvarchar(max)", nullable: true),
                SecurityStamp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "nvarchar(max)", nullable: true),
                PhoneNumber = table.Column<string>(type: "nvarchar(max)", nullable: true),
                PhoneNumberConfirmed = table.Column<bool>(type: "bit", nullable: false),
                TwoFactorEnabled = table.Column<bool>(type: "bit", nullable: false),
                LockoutEnd = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                LockoutEnabled = table.Column<bool>(type: "bit", nullable: false),
                AccessFailedCount = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUsers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Companies",
            schema: "control",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Name = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
                Slug = table.Column<string>(type: "nvarchar(63)", maxLength: 63, nullable: false),
                Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                TimeZone = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Companies", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "EmailOutbox",
            schema: "control",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ProtectedPayload = table.Column<string>(type: "nvarchar(max)", maxLength: 16000, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                AvailableAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                LeaseUntil = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                DeliveredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                Attempts = table.Column<int>(type: "int", nullable: false),
                Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EmailOutbox", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PermissionDefinition",
            schema: "control",
            columns: table => new
            {
                Code = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PermissionDefinition", x => x.Code);
            });

        migrationBuilder.CreateTable(
            name: "RoleTemplate",
            schema: "control",
            columns: table => new
            {
                Code = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RoleTemplate", x => x.Code);
            });

        migrationBuilder.CreateTable(
            name: "SecurityEvents",
            schema: "control",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Action = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                Subject = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SecurityEvents", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AspNetRoleClaims",
            schema: "control",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ClaimType = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ClaimValue = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalSchema: "control",
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserClaims",
            schema: "control",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ClaimType = table.Column<string>(type: "nvarchar(max)", nullable: true),
                ClaimValue = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_AspNetUserClaims_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalSchema: "control",
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserLogins",
            schema: "control",
            columns: table => new
            {
                LoginProvider = table.Column<string>(type: "nvarchar(450)", nullable: false),
                ProviderKey = table.Column<string>(type: "nvarchar(450)", nullable: false),
                ProviderDisplayName = table.Column<string>(type: "nvarchar(max)", nullable: true),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                table.ForeignKey(
                    name: "FK_AspNetUserLogins_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalSchema: "control",
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserRoles",
            schema: "control",
            columns: table => new
            {
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId });
                table.ForeignKey(
                    name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalSchema: "control",
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AspNetUserRoles_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalSchema: "control",
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserTokens",
            schema: "control",
            columns: table => new
            {
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                LoginProvider = table.Column<string>(type: "nvarchar(450)", nullable: false),
                Name = table.Column<string>(type: "nvarchar(450)", nullable: false),
                Value = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                table.ForeignKey(
                    name: "FK_AspNetUserTokens_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalSchema: "control",
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Invitations",
            schema: "control",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Email = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
                RoleCode = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                TokenHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                AcceptedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Invitations", x => x.Id);
                table.ForeignKey(
                    name: "FK_Invitations_Companies_CompanyId",
                    column: x => x.CompanyId,
                    principalSchema: "control",
                    principalTable: "Companies",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Invitations_RoleTemplate_RoleCode",
                    column: x => x.RoleCode,
                    principalSchema: "control",
                    principalTable: "RoleTemplate",
                    principalColumn: "Code",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Memberships",
            schema: "control",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CompanyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                RoleCode = table.Column<string>(type: "nvarchar(40)", nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                AuthorizationVersion = table.Column<long>(type: "bigint", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Memberships", x => x.Id);
                table.UniqueConstraint("AK_Memberships_CompanyId_Id", x => new { x.CompanyId, x.Id });
                table.ForeignKey(
                    name: "FK_Memberships_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalSchema: "control",
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Memberships_Companies_CompanyId",
                    column: x => x.CompanyId,
                    principalSchema: "control",
                    principalTable: "Companies",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Memberships_RoleTemplate_RoleCode",
                    column: x => x.RoleCode,
                    principalSchema: "control",
                    principalTable: "RoleTemplate",
                    principalColumn: "Code",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "SessionFamilies",
            schema: "control",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                MembershipId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Audience = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                RevokedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                StampHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SessionFamilies", x => x.Id);
                table.ForeignKey(
                    name: "FK_SessionFamilies_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalSchema: "control",
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_SessionFamilies_Memberships_MembershipId",
                    column: x => x.MembershipId,
                    principalSchema: "control",
                    principalTable: "Memberships",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RefreshSessions",
            schema: "control",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                FamilyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TokenHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                UsedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RefreshSessions", x => x.Id);
                table.ForeignKey(
                    name: "FK_RefreshSessions_SessionFamilies_FamilyId",
                    column: x => x.FamilyId,
                    principalSchema: "control",
                    principalTable: "SessionFamilies",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.InsertData(
            schema: "control",
            table: "PermissionDefinition",
            column: "Code",
            values: new object[]
            {
                "attendance.checkin",
                "attendance.checkout",
                "attendance.corrections.approve",
                "attendance.corrections.request",
                "attendance.overtime.approve",
                "attendance.records.read",
                "attendance.reports.read",
                "attendance.shifts.manage",
                "attendance.shifts.read",
                "audit.events.export",
                "audit.events.read",
                "audit.logins.read",
                "audit.security.read",
                "dashboard.read",
                "files.download",
                "files.upload",
                "finance.accounts.manage",
                "finance.accounts.read",
                "finance.bank.manage",
                "finance.bank.read",
                "finance.bank.reconcile",
                "finance.expenses.approve",
                "finance.expenses.create",
                "finance.expenses.post",
                "finance.expenses.read",
                "finance.income.create",
                "finance.income.post",
                "finance.income.read",
                "finance.journals.approve",
                "finance.journals.create",
                "finance.journals.post",
                "finance.journals.read",
                "finance.journals.reverse",
                "finance.payments.approve",
                "finance.payments.create",
                "finance.payments.post",
                "finance.payments.read",
                "finance.periods.close",
                "finance.periods.read",
                "finance.periods.reopen",
                "finance.reports.export",
                "finance.reports.read",
                "finance.taxes.manage",
                "finance.taxes.read",
                "hr.assignments.manage",
                "hr.documents.manage",
                "hr.documents.read",
                "hr.employees.archive",
                "hr.employees.create",
                "hr.employees.read",
                "hr.employees.update",
                "hr.exits.manage",
                "hr.performance.manage",
                "hr.performance.read",
                "hr.private.read",
                "hr.private.update",
                "hr.recruitment.manage",
                "hr.recruitment.read",
                "identity.grants.assign",
                "identity.roles.manage",
                "identity.roles.read",
                "identity.sessions.read",
                "identity.sessions.revoke",
                "identity.users.disable",
                "identity.users.invite",
                "identity.users.read",
                "inventory.adjustments.approve",
                "inventory.adjustments.create",
                "inventory.adjustments.post",
                "inventory.products.manage",
                "inventory.products.read",
                "inventory.reports.read",
                "inventory.stock.read",
                "inventory.transfers.approve",
                "inventory.transfers.create",
                "inventory.transfers.post",
                "inventory.valuation.read",
                "inventory.warehouses.manage",
                "inventory.warehouses.read",
                "leave.balances.adjust",
                "leave.balances.read",
                "leave.holidays.manage",
                "leave.holidays.read",
                "leave.requests.approve",
                "leave.requests.cancel",
                "leave.requests.create",
                "leave.requests.read",
                "leave.requests.reject",
                "leave.types.manage",
                "leave.types.read",
                "notifications.markread",
                "notifications.preferences.manage",
                "notifications.read",
                "organization.branches.archive",
                "organization.branches.create",
                "organization.branches.read",
                "organization.branches.update",
                "organization.company.read",
                "organization.company.update",
                "organization.departments.archive",
                "organization.departments.create",
                "organization.departments.read",
                "organization.departments.update",
                "organization.documents.delete",
                "organization.documents.read",
                "organization.documents.upload",
                "organization.settings.manage",
                "payroll.exports.create",
                "payroll.payslips.read",
                "payroll.rules.manage",
                "payroll.rules.read",
                "payroll.runs.approve",
                "payroll.runs.calculate",
                "payroll.runs.create",
                "payroll.runs.post",
                "payroll.runs.read",
                "payroll.runs.review",
                "payroll.structures.manage",
                "payroll.structures.read",
                "purchasing.invoices.approve",
                "purchasing.invoices.create",
                "purchasing.invoices.post",
                "purchasing.invoices.read",
                "purchasing.orders.approve",
                "purchasing.orders.cancel",
                "purchasing.orders.create",
                "purchasing.orders.read",
                "purchasing.orders.update",
                "purchasing.receipts.create",
                "purchasing.receipts.post",
                "purchasing.receipts.read",
                "purchasing.reports.read",
                "purchasing.requests.approve",
                "purchasing.requests.create",
                "purchasing.requests.read",
                "purchasing.returns.create",
                "purchasing.returns.post",
                "purchasing.returns.read",
                "purchasing.suppliers.manage",
                "purchasing.suppliers.read",
                "reports.attendance.read",
                "reports.branches.compare",
                "reports.employees.read",
                "reports.exports.create",
                "reports.exports.read",
                "reports.finance.read",
                "reports.inventory.read",
                "reports.payroll.read",
                "reports.purchases.read",
                "reports.sales.read",
                "sales.credits.approve",
                "sales.credits.create",
                "sales.credits.post",
                "sales.customers.manage",
                "sales.customers.read",
                "sales.invoices.create",
                "sales.invoices.post",
                "sales.invoices.read",
                "sales.orders.cancel",
                "sales.orders.confirm",
                "sales.orders.create",
                "sales.orders.read",
                "sales.orders.update",
                "sales.quotations.accept",
                "sales.quotations.create",
                "sales.quotations.read",
                "sales.quotations.update",
                "sales.reports.read",
                "sales.returns.create",
                "sales.returns.post",
                "sales.returns.read",
                "sales.shipments.create",
                "sales.shipments.post",
                "sales.shipments.read",
                "tasks.assign",
                "tasks.attachments.manage",
                "tasks.attachments.read",
                "tasks.comments.create",
                "tasks.comments.read",
                "tasks.comments.update",
                "tasks.complete",
                "tasks.create",
                "tasks.history.read",
                "tasks.read",
                "tasks.update"
            });

        migrationBuilder.InsertData(
            schema: "control",
            table: "RoleTemplate",
            column: "Code",
            values: new object[]
            {
                "Accountant",
                "BranchManager",
                "CompanyAdmin",
                "DepartmentManager",
                "Employee",
                "FinanceManager",
                "HRManager",
                "InventoryManager",
                "PurchaseManager",
                "SalesManager"
            });

        migrationBuilder.CreateIndex(
            name: "IX_AspNetRoleClaims_RoleId",
            schema: "control",
            table: "AspNetRoleClaims",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "RoleNameIndex",
            schema: "control",
            table: "AspNetRoles",
            column: "NormalizedName",
            unique: true,
            filter: "[NormalizedName] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserClaims_UserId",
            schema: "control",
            table: "AspNetUserClaims",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserLogins_UserId",
            schema: "control",
            table: "AspNetUserLogins",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserRoles_RoleId",
            schema: "control",
            table: "AspNetUserRoles",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "EmailIndex",
            schema: "control",
            table: "AspNetUsers",
            column: "NormalizedEmail",
            unique: true,
            filter: "[NormalizedEmail] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "UserNameIndex",
            schema: "control",
            table: "AspNetUsers",
            column: "NormalizedUserName",
            unique: true,
            filter: "[NormalizedUserName] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Companies_Slug",
            schema: "control",
            table: "Companies",
            column: "Slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_EmailOutbox_DeliveredAt_AvailableAt",
            schema: "control",
            table: "EmailOutbox",
            columns: new[] { "DeliveredAt", "AvailableAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Invitations_CompanyId",
            schema: "control",
            table: "Invitations",
            column: "CompanyId");

        migrationBuilder.CreateIndex(
            name: "IX_Invitations_RoleCode",
            schema: "control",
            table: "Invitations",
            column: "RoleCode");

        migrationBuilder.CreateIndex(
            name: "IX_Invitations_TokenHash",
            schema: "control",
            table: "Invitations",
            column: "TokenHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Memberships_CompanyId_UserId",
            schema: "control",
            table: "Memberships",
            columns: new[] { "CompanyId", "UserId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Memberships_RoleCode",
            schema: "control",
            table: "Memberships",
            column: "RoleCode");

        migrationBuilder.CreateIndex(
            name: "IX_Memberships_UserId",
            schema: "control",
            table: "Memberships",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_RefreshSessions_FamilyId",
            schema: "control",
            table: "RefreshSessions",
            column: "FamilyId");

        migrationBuilder.CreateIndex(
            name: "IX_RefreshSessions_TokenHash",
            schema: "control",
            table: "RefreshSessions",
            column: "TokenHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SecurityEvents_CompanyId_CreatedAt",
            schema: "control",
            table: "SecurityEvents",
            columns: new[] { "CompanyId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_SessionFamilies_MembershipId",
            schema: "control",
            table: "SessionFamilies",
            column: "MembershipId");

        migrationBuilder.CreateIndex(
            name: "IX_SessionFamilies_UserId_RevokedAt",
            schema: "control",
            table: "SessionFamilies",
            columns: new[] { "UserId", "RevokedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AspNetRoleClaims",
            schema: "control");

        migrationBuilder.DropTable(
            name: "AspNetUserClaims",
            schema: "control");

        migrationBuilder.DropTable(
            name: "AspNetUserLogins",
            schema: "control");

        migrationBuilder.DropTable(
            name: "AspNetUserRoles",
            schema: "control");

        migrationBuilder.DropTable(
            name: "AspNetUserTokens",
            schema: "control");

        migrationBuilder.DropTable(
            name: "EmailOutbox",
            schema: "control");

        migrationBuilder.DropTable(
            name: "Invitations",
            schema: "control");

        migrationBuilder.DropTable(
            name: "PermissionDefinition",
            schema: "control");

        migrationBuilder.DropTable(
            name: "RefreshSessions",
            schema: "control");

        migrationBuilder.DropTable(
            name: "SecurityEvents",
            schema: "control");

        migrationBuilder.DropTable(
            name: "AspNetRoles",
            schema: "control");

        migrationBuilder.DropTable(
            name: "SessionFamilies",
            schema: "control");

        migrationBuilder.DropTable(
            name: "Memberships",
            schema: "control");

        migrationBuilder.DropTable(
            name: "AspNetUsers",
            schema: "control");

        migrationBuilder.DropTable(
            name: "Companies",
            schema: "control");

        migrationBuilder.DropTable(
            name: "RoleTemplate",
            schema: "control");
    }
}
