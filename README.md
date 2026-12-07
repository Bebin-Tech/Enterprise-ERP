# BEBIN ENTERPRISE

Multi-tenant enterprise ERP and business management platform, delivered in reviewable phases.

**Current implementation: Phase 3 authentication and tenant-security foundation, application 0.2.0.** Company registration/email verification, controlled activation, Identity login/MFA, JWT access, rotating refresh sessions, permission templates/custom grants, tenant-aware queries/writes and SQL row-level isolation are implemented. Organization/employee and business workflows remain later phases. There are no default accounts or simulated ERP metrics.

## Requirements

- Windows PowerShell 7+, .NET SDK **11.0.100**, Node.js **24.15.0**, npm **11.12.1**.
- Docker Desktop with Linux containers, sufficient memory for SQL Server (local service limit 3 GB) and free ports 14333, 16379, 11025, 18025, 5080, 5173 and optionally 8080/8443.
- Internet access for initial package, browser and container downloads. SQL Server Developer licensing is for local development/test only.

If `dotnet` is not found after installation, the development scripts discover `C:\Program Files\dotnet`. Restart the terminal or add that directory to its PATH. If PowerShell blocks `npm.ps1`, use the `.cmd` commands below. Run from the repository root.

## First-time local setup

```powershell
$env:PATH = 'C:\Program Files\dotnet;' + $env:PATH
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
dotnet restore .\BebinEnterprise.slnx --locked-mode
.\scripts\development\Initialize-Local.ps1
Push-Location .\src\frontend
npm.cmd ci --no-fund
$env:PLAYWRIGHT_BROWSERS_PATH = Join-Path $PWD '..\..\.cache\playwright'
npx.cmd --no-install playwright install chromium
Pop-Location
```

The initializer preserves existing data, generates random local credentials in ignored `.env`, starts SQL Server/Redis/Mailpit, creates ignored local TLS/signing material, and applies control migrations before tenant migrations. The API uses separate `bebin_control` and `bebin_app` SQL logins; neither has DDL/db_owner rights. Tenant access is filtered by RLS even if EF filters are bypassed. Preserve `.env`, `.cache/auth`, `.cache/devcert`, `.cache/data-protection` and SQL volumes when continuing development. Local self-signed SQL TLS is trusted only in development strings.

## Bootstrap the platform operator

There are no built-in passwords. Create the first platform administrator explicitly:

```powershell
$operatorPassword = Read-Host 'Choose a strong platform administrator password' -AsSecureString
.\scripts\development\Bootstrap-PlatformAdmin.ps1 -Email 'your-operator-email@example.com' -Password $operatorPassword
```

Replace the email with yours. Bootstrap refuses to overwrite an account or add another initial administrator. Sign in and enroll MFA from Account & access. A Super Admin token can manage company lifecycle and has no implicit company-data access. Registration emails are captured in [local Mailpit](http://127.0.0.1:18025), not sent to the internet. Verify the company email, sign in as the operator, and activate the company with a reason. Production requires a configured TLS SMTP provider and sender address; Mailpit is development-only.

## Run in two terminals

API:

```powershell
.\scripts\development\Start-Api.ps1
```

Frontend:

```powershell
Set-Location .\src\frontend
npm.cmd run dev
```

Open [the HTTPS workspace](https://127.0.0.1:5173). The generated local certificate is self-signed; a browser warning is expected until you explicitly trust that development certificate. No system trust store is changed automatically. HTTPS is required for authentication and secure host-only cookies. The public workspace-status page still verifies the real API and both database contexts.

Development endpoints:

- [Liveness](http://127.0.0.1:5080/health/live): process only.
- [Readiness](http://127.0.0.1:5080/health/ready): SQL connectivity, migration and table access; 503 on failure.
- [System status](http://127.0.0.1:5080/api/v1/system/status): safe public application metadata and database availability.
- [Swagger UI](http://127.0.0.1:5080/swagger) and [OpenAPI](http://127.0.0.1:5080/openapi/v1.json): development only.

Use `/auth/login`, `/auth/register` and `/account` for the implemented account workflows. Password-reset/verification/invitation links use URL fragments to keep tokens out of server request logs. JWTs stay in memory; refresh cookies are Secure/HttpOnly/SameSite=Strict, with hashed single-use refresh records and family revocation on replay. See [implemented authentication](docs/phase-3-authentication.md) for the exact routes, scope rules and operational limits.

Redis caching, RabbitMQ, Hangfire and SignalR remain deferred until their real workflows. The Worker remains a host foundation. A leased, encrypted SQL email outbox dispatcher runs in the API for Phase 3; failed delivery retries with backoff up to eight attempts. No mock email provider is used.

## Verify

With initialized local services and the browser installed:

```powershell
.\scripts\development\Verify.ps1
```

This performs locked restore, backend build/tests, clean npm install, lint, typecheck/production build, frontend tests and Chromium workflows. Tests use real SQL Server, HTTPS and Mailpit. Domain permission tests are now implemented. Auth/transaction/browser fixtures create and remove only uniquely named test databases; the persistent development database is not populated with test companies or test administrators. Stop a native API on port 5080 before browser verification because Playwright starts its own disposable API host.

## Run the full container stack

After initialization:

```powershell
docker compose -f compose.yaml -f compose.app.yaml up -d --build --wait
```

Open [the HTTPS container workspace](https://127.0.0.1:8443). Nginx serves the SPA and proxies API requests to the non-root API. Port 8080 remains available for public status checks; authentication requires HTTPS. The initializer discovers the actual local Docker subnet and configures it as a trusted proxy network; arbitrary forwarded headers are not trusted. The local override uses Development and is not a production deployment configuration. SQL/Redis data persists in named volumes.

Stop without removing data:

```powershell
docker compose -f compose.yaml -f compose.app.yaml down
```

Never run volume deletion to troubleshoot an existing ERP database. See [operations design](docs/security-and-operations.md) for backup/recovery requirements before production.

## Database changes

Phase 2's `system` metadata is retained. Phase 3 adds the `control` Identity/company/membership/session/security/email tables and six RLS-protected `tenant` tables for roles, grants, audit, outbox and idempotency. Control identity/lifecycle metadata has explicit authenticated-user/company/platform query policies and a separate SQL principal; that principal cannot read tenant data. Employee, payroll, inventory and financial records are not implemented yet. The API never auto-migrates at startup.

To generate a future migration, explicitly supply an authorized migration connection through `ConnectionStrings__SqlServer`, then use the pinned local `dotnet ef` tool with Infrastructure as project and API as startup project. Do not grant DDL rights to the runtime login. The initializer is local only; staging/production migration jobs and vault configuration are Phase 7 work.

## Documentation

- [Phase 3 results and remaining work](docs/phase-3-report.md)
- [Implemented authentication and tenant isolation](docs/phase-3-authentication.md)
- [Phase 2 historical results](docs/phase-2-report.md)
- [Architecture and assumptions](docs/architecture.md)
- [Folder structure](docs/folder-structure.md) and [original directory manifest](docs/structure.json)
- [Full planned database schema](docs/database-schema.md)
- [Planned authentication and permissions](docs/identity-and-permissions.md)
- [API contracts and implementation status](docs/api-contracts.md)
- [Security, operations and Azure plan](docs/security-and-operations.md)
- [Phase checklist](docs/development-plan.md)
- [Exact technology/dependency baseline](docs/technology-baseline.md)

## Troubleshooting

If Docker is unreachable, start Docker Desktop in Linux-container mode and wait for its engine. If a port is occupied, stop the conflicting service or consistently update Compose, environment scripts, proxy and tests. A 503 readiness response means SQL/schema access is unavailable; rerun the initializer and inspect `docker compose ps` and SQL logs. Never paste `.env`, full connection strings or container environment output into issue reports.

If local credentials were changed after volume creation, restore the matching ignored `.env` or rotate the login explicitly using the local administrator; generating new credentials does not change an existing SQL volume's password. Do not delete a data volume as an automatic repair. If restores fail, check registry connectivity; locked restore failures indicate changed/missing lockfiles and must not be bypassed in CI. To inspect a failure safely, report its status/code and correlation ID rather than credentials.

The repository is [Bebin-Tech/Enterprise-ERP](https://github.com/Bebin-Tech/Enterprise-ERP). Every completed phase must be committed and pushed before the next begins. The baseline passed [GitHub CI](https://github.com/Bebin-Tech/Enterprise-ERP/actions/runs/47864723545) after Linux portability fixes. Phase 3 publication/CI evidence is recorded in its report. No Azure deployment has occurred.
