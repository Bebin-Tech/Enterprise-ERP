# BEBIN ENTERPRISE

Multi-tenant enterprise ERP and business management platform, delivered in reviewable phases.

**Current implementation: Phase 2 application foundation.** React, ASP.NET Core, EF Core SQL Server, live readiness checks, an initial technical migration, automated checks and local Docker infrastructure are implemented. Authentication, tenant business data and ERP workflows begin in Phase 3; they are not exposed as working buttons or simulated dashboard metrics.

## Requirements

- Windows PowerShell 7+, .NET SDK **11.0.100**, Node.js **24.15.0**, npm **11.12.1**.
- Docker Desktop with Linux containers, sufficient memory for SQL Server (local service limit 3 GB) and free ports 14333, 16379, 5080, 5173 and optionally 8080.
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

The initializer generates random local credentials in ignored `.env`, starts SQL Server/Redis, creates `BebinEnterprise`, applies migrations using the local administrator and grants `bebin_app` SELECT only on the `system` schema. The API uses the restricted login. Rerunning is supported; the initializer never deletes an existing database/volume. Preserve `.env` while reusing its SQL volume. Local self-signed SQL TLS is trusted explicitly only in the development connection string.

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

Open [the workspace](http://127.0.0.1:5173). The page calls the real API, checks SQL connectivity and migration/schema readiness, refreshes every 30 seconds, and distinguishes database failure from an unreachable API. Sidebar collapse and mobile navigation work. No login is provided yet.

Development endpoints:

- [Liveness](http://127.0.0.1:5080/health/live): process only.
- [Readiness](http://127.0.0.1:5080/health/ready): SQL connectivity, migration and table access; 503 on failure.
- [System status](http://127.0.0.1:5080/api/v1/system/status): safe public application metadata and database availability.
- [Swagger UI](http://127.0.0.1:5080/swagger) and [OpenAPI](http://127.0.0.1:5080/openapi/v1.json): development only.

Redis is provisioned and health-checked; application caching is deferred until a measured use case. The Worker is a buildable host with no scheduled business jobs yet. RabbitMQ, Hangfire, SignalR and JWT/Identity implementation follow their authorized phases.

## Verify

With initialized local services and the browser installed:

```powershell
.\scripts\development\Verify.ps1
```

This performs locked restore, backend build/tests, clean npm install, lint, typecheck/production build, frontend tests and real-browser checks. SQL tests require real SQL Server; missing dependencies fail rather than silently skip. A transaction test creates and deletes only its uniquely named `BebinEnterprise_Phase2Tests_*` database. The Domain test project is reserved for forthcoming domain rules and currently contains no tests.

## Run the full container stack

After initialization:

```powershell
docker compose -f compose.yaml -f compose.app.yaml up -d --build --wait
```

Open [the container workspace](http://127.0.0.1:8080). Nginx serves the built SPA and proxies API requests to the non-root API container. The local override intentionally uses Development; it is not a production deployment configuration. SQL/Redis data persists in named volumes.

Stop without removing data:

```powershell
docker compose -f compose.yaml -f compose.app.yaml down
```

Never run volume deletion to troubleshoot an existing ERP database. See [operations design](docs/security-and-operations.md) for backup/recovery requirements before production.

## Database changes

Phase 2 adds `system.InstallationRecords` (technical metadata only, initially empty) and `system.__EFMigrationsHistory`. No company, employee, salary, financial or other tenant business table exists yet. The API never migrates on startup. Future data-bearing tables require tenant filtering, resource authorization, composite keys and RLS before release.

To generate a future migration, explicitly supply an authorized migration connection through `ConnectionStrings__SqlServer`, then use the pinned local `dotnet ef` tool with Infrastructure as project and API as startup project. Do not grant DDL rights to the runtime login. The initializer is local only; staging/production migration jobs and vault configuration are Phase 7 work.

## Documentation

- [Phase 2 results, changed files and remaining work](docs/phase-2-report.md)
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

GitHub Actions is defined with pinned official action commits and build/test/container checks. It has not been executed on GitHub until this repository is pushed there. No Azure resources or external deployments have been created.
