# Phase 3 delivery report

Date: 2026-12-07, Asia/Calcutta. Application version 0.2.0. This phase implements authentication and tenant-security foundations, not the later ERP business modules.

## Implemented functionality

- ASP.NET Core Identity account storage, password hashing/policy, email confirmation, generic reset/verification acknowledgement, password reset, failed-login events and lockout.
- Company registration with pending activation, transactional membership/email-job/audit creation, separate verified platform activation/suspension, one-time operator bootstrap without default credentials.
- Membership selection, five-minute RSA access JWTs, secure HttpOnly refresh cookies, SQL-serialized single-use rotation, replay-family revocation, seven-day idle/30-day absolute session expiry and live server-side session/status checks.
- Secure HTTPS/Origin/antiforgery enforcement; explicit trusted proxy handling; authenticated session history/current/all logout; account disable, password reset, permission-change and company-suspension revocation.
- Authenticator enrollment/verification and one-use recovery codes through Identity, with password reauthentication and session invalidation. No browser persistent token storage.
- Ten company role templates plus platform SuperAdmin, explicit permission catalog, custom Company/Self grants, delegated approved-template invitation, assignment/removal, escalation prevention and authorization-version invalidation. Branch/department templates fail closed until Phase 4 supplies real resource scopes.
- Separate control and tenant SQL principals/contexts; immutable server-derived tenant context; EF filters/write guards; SQL filter/block RLS; composite company/role/membership/actor FKs; append-only audit, durable events and idempotent role creation.
- Real SMTP delivery through a protected, leased SQL outbox and local Mailpit, with bounded retry/backoff. Verification/reset/invitation tokens use browser fragments and are excluded from request logs/API results.
- React registration/login/verification/reset/invitation/account/company-selection/platform-activation/MFA/session/role/grant/invitation screens. Form validation, accessible controls, error/loading states and lazy route loading are connected to the actual APIs. Query state is cleared on identity changes; Web Locks/BroadcastChannel coordinate tabs.

## Schema and file changes

Control migration `20261207161715_IdentityControl` creates Identity users/roles/claims/logins/tokens plus Companies, Memberships, RoleTemplate, PermissionDefinition, SessionFamilies, RefreshSessions, SecurityEvents, Invitations and encrypted EmailOutbox, with unique keys, indexes, rowversions and relational constraints. Role/permission rows are reference policy; no company/user/business data is seeded into development.

Tenant migration `20261207161720_TenantSecurity` creates tenant Roles, RolePermissions, UserRoles, AuditLogs, OutboxMessages and IdempotencyRecords; adds company/actor/reference composite FKs, SQL security policy/function and a narrowly scoped authorization-version update procedure. System metadata remains unchanged. Control migrations run before tenant migrations; runtime accounts never apply DDL.

The architecture deliberately separates global Identity/membership authentication metadata from private tenant data. This is documented in [the implemented boundary](phase-3-authentication.md), including what each SQL principal may read and how every API query is scoped.

See the complete [created/modified/retained source inventory](phase-3-files.json), relative to completed baseline `f66d6a2`. Main changes are API authorization/controllers/config, Application auth contracts/validation, Domain permission reference policy, Infrastructure Identity/Tenancy/persistence/migrations, React identity pages/session/provider/layout, initialization/bootstrap/test-isolation scripts, Compose/TLS/mail configuration, locks/version docs and unit/integration/browser tests. Credentials, keys, PFX, local DP files, screenshots, test traces and caches are excluded from Git and build context.

## Validation evidence

Prior targeted checks passed: real-SQL authentication/isolation tests; actual Mailpit delivery and registration/verification/activation/suspension; permission version changes; password reset; TOTP/recovery/lockout; HTTPS browser registration through logout; container builds and HTTPS gateway CSRF/status. Both EF context model checks reported no changes since their migrations.

Final local regression passed **40 checks**: 2 Domain permission tests, 4 Application validation tests, 1 architecture test, 24 real HTTP/SQL integration tests, 5 frontend tests and 4 Chromium workflows. No tests were skipped. Locked restores, backend build (zero warnings/errors), ESLint (zero warnings), TypeScript/Vite production build and the documented Verify.ps1 command passed. After the last proxy/list-order and fixture process-cleanup changes, the 24 integration tests and all 4 browser workflows were rerun and passed. Functional auth fixtures use isolated higher request budgets; separate tests validate the production-default limits.

Both EF models match their migrations. Source inspection validates 146 source files, 30 local Markdown links, 180 reconstructed reserved directories, ten NuGet lockfiles, exact direct npm versions, immutable base images and pinned GitHub actions. Eight PowerShell scripts parse. NuGet and npm audits reported zero known findings at check time; this is dated evidence rather than a permanent guarantee.

Both Linux application images built successfully. The HTTPS container gateway returned 200 for CSRF and status, emitted a secure CSRF cookie and reported database ready/version 0.2.0.0. Desktop/mobile login previews were inspected with zero browser page errors; mobile buttons retain readable text. SQL/Redis/Mailpit remain local development services; no production deployment occurred.

The browser fixture creates a uniquely named SQL database, bootstraps only its isolated operator, receives real SMTP mail and removes that database through a prefix-checked cleanup. It does not insert test companies/operators into the persistent development database. Source/lock/image/action pin checks and Markdown links are also verified.

## Corrections made during validation

- Fixed two baseline Linux CI portability issues in separate pushed commits: the reserved empty Domain suite and Windows-only npm command name. Baseline [GitHub run](https://github.com/Bebin-Tech/Enterprise-ERP/actions/runs/47864723545) passed before Phase 3 completion. Domain tests now contain real permission invariants and are enabled again.
- Used current EF 11 FromSql/ExecuteSql and MailKit 5 SendRequest APIs after compile checks identified obsolete signatures.
- Added trusted HTTPS scheme forwarding after browser testing caught the antiforgery secure-cookie check behind the local proxy; no trust-all header bypass was introduced.
- Corrected the MFA enrollment stamp transition, reset-token reuse response, frontend lazy-route exports, mobile button typography and semantic dropdown test selector.
- Made custom grant changes and membership version invalidation one tenant transaction through a limited procedure. Added cookie-based logout so access-token expiry does not prevent server revocation/cookie cleanup.
- The first Phase 3 GitHub Linux run passed all 40 application checks, then its cleanup guard rejected the fixture process because process-name/start-time representation differs across platforms. Linux cleanup now validates the exact API command plus an inherited per-run nonce and generated database name from that specific PID's environment. Windows keeps the validated process/start-time check. The ownership guard is not bypassed.

## Run commands

From repository root in PowerShell:

```powershell
.\scripts\development\Initialize-Local.ps1
docker compose -f compose.yaml -f compose.app.yaml up -d --build --wait
```

Open [HTTPS workspace](https://127.0.0.1:8443) and [local Mailpit](http://127.0.0.1:18025). The generated TLS certificate is self-signed; trust is not installed automatically. Follow the README's explicit secure-password bootstrap command to create your operator, then register/verify/activate companies. There are no default credentials. For native development, use Start-Api.ps1 and the Vite command in two terminals, opening HTTPS 5173. Authentication over HTTP is rejected.

```powershell
.\scripts\development\Verify.ps1
node .\scripts\development\inspect-repository.mjs --check-only
```

## Publication and remaining scope

The owner requires completed phases to be committed and pushed before starting the next phase. The completed Phase 1/2 baseline and Linux CI fixes are already pushed to [Bebin-Tech/Enterprise-ERP](https://github.com/Bebin-Tech/Enterprise-ERP). Phase 3 publication and CI status will be verified before advancing.

Next is Phase 4 organization/branch/department/employee workflows and trusted branch/department resource scopes. Private HR data, file scanning/storage, business modules, SignalR, financial/payroll posting, PDF/XLSX exports and advanced reporting remain later phases. Scoped security lists currently cap at 100; full general-purpose paging/filter UI follows with the core modules.

Production readiness is not claimed: mandatory MFA policy, operational account recovery/retention, distributed rate limiting, real external SMTP/domain/TLS/secret rotation, monitoring/backup restore drills, load tests and Azure deployment remain explicit later work. The current email dispatcher is hosted with the API; independent worker scaling/operations are future deployment work. No Azure resources have been provisioned.
