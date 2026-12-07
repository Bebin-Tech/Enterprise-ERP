# Repository structure

The original directory skeleton was created in Phase 1; `structure.json` records those reserved directories, and empty directories do not persist in Git. Phase 2 adds `BebinEnterprise.slnx`, six backend projects, four test projects, React manifests/source, locks, a migration, Docker/Compose, scripts and CI. See the [Phase 2 file inventory](phase-2-files.json). Module directories remain reserved until their implementation phase.

Phase 3 fills Identity, Authorization, Tenancy, authentication contracts, permission-domain policy, control/tenant migrations, React account pages/providers and security/browser tests. The current [Phase 3 source inventory](phase-3-files.json) is relative to baseline `f66d6a2`. Local initialization reconstructs reserved empty directories on a fresh clone.

```text
/
  README.md
  docs/
    architecture.md
    folder-structure.md
    database-schema.md
    identity-and-permissions.md
    api-contracts.md
    security-and-operations.md
    development-plan.md
    technology-baseline.md
    structure.json
  src/
    backend/
      BebinEnterprise.API/
        Controllers/ Middleware/ Authorization/ Hubs/ Configuration/ OpenApi/
      BebinEnterprise.Application/
        Abstractions/ Behaviors/ Contracts/ Modules/<module>/
      BebinEnterprise.Domain/
        Common/ Modules/<module>/
      BebinEnterprise.Infrastructure/
        Persistence/Configurations/ Persistence/Migrations/
        Identity/ Tenancy/ Authorization/ Caching/ Messaging/
        Jobs/ Notifications/ Files/ Observability/
      BebinEnterprise.Shared/
        Primitives/
      BebinEnterprise.Worker/
        Configuration/
    frontend/
      public/
      src/
        app/providers/ app/router/ app/layouts/
        features/<module>/api/
        features/<module>/components/
        features/<module>/pages/
        features/<module>/schemas/
        features/<module>/hooks/
        components/ui/ components/forms/ components/tables/ components/feedback/
        lib/http/ lib/auth/ lib/query/ lib/formatting/
        styles/ types/ assets/ test/
  tests/
    backend/BebinEnterprise.Domain.Tests/
    backend/BebinEnterprise.Application.Tests/
    backend/BebinEnterprise.IntegrationTests/
    backend/BebinEnterprise.ArchitectureTests/
    frontend/components/ frontend/integration/
    e2e/ load/ security/
  deploy/
    docker/ azure/modules/ environments/development/
    environments/staging/ environments/production/
  scripts/
    development/ database/ operations/
  .github/workflows/
```

Backend modules: Platform, Identity, Organization, HR, Attendance, Leave, Payroll, Inventory, Purchasing, Sales, Finance, Tasks, Reporting, Notifications, Audit, Files.

Frontend features use matching lower-case names plus dashboard and settings. Features must not import another feature's internal implementation; shared API contracts and approved application interfaces are the integration surface. Cross-cutting components contain no business policy.

API owns HTTP mapping, authentication middleware and composition; Application owns use cases, DTOs, validation and permission/resource orchestration; Domain owns invariants, state transitions and calculations; Infrastructure owns SQL/Identity/provider implementation. Worker owns job hosting, not alternate business logic.

Phase 2 supplies SDK and package locks, projects, solution, tests, lint/format settings, a secret-free environment example, local Compose and CI. Generated local credentials belong only in ignored `.env`.
