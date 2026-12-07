# Phase-wise delivery and acceptance checklist

The owner approved Phase 1 with "ok continue your next work"; Phase 2 is authorized. Later phases remain planned work. Do not advance past a failing critical gate.

## Phase 1 — architecture (completed)

- [x] Analyze all fourteen modules and define assumptions and boundaries.
- [x] Propose modular monolith, frontend architecture and deployment topology.
- [x] Create backend/frontend/test/deployment directory skeleton and manifest.
- [x] Define relational entities, tenant keys, constraints, indexes and transactions.
- [x] Define eleven roles, granular permission catalog and scope semantics.
- [x] Specify initial REST contracts, auth lifecycle, concurrency and idempotency.
- [x] Plan security, scalability, audit, monitoring, recovery and delivery gates.
- [x] Inventory available local prerequisites without installing dependencies.
- [x] Owner approves architecture and assumptions; authorize Phase 2.

Phase 1 historical handoff: design artifacts only, no database changes, documentation/directory checks passed. Phase 2 implementation and validation are recorded in the Phase 2 report and README.

## Phase 2 — project and development setup (completed)

- [x] Revalidate current stable package releases and target-framework compatibility, resolve all exact versions and record sources. Create `global.json`, central NuGet version file/locks, npm lockfile, Node engine pin and image digests. No preview packages or floating deployment versions.
- [x] Install/locate supported .NET SDK and verify Windows tooling; establish SQL Server availability and Docker Desktop engine operation.
- [x] Generate the solution/projects respecting dependency boundaries; create React TypeScript Vite app and reusable UI primitives only as needed for real workflows.
- [x] Configure EF Core SQL Server, initial migration harness, environment config, secret examples and explicit migrations procedure. No production credentials.
- [x] Configure Serilog, safe Problem Details, FluentValidation, OpenAPI, health endpoints, CORS/headers, cancellation and baseline rate limiting.
- [x] Add Docker/Compose development configuration, test harness, CI restore/build/typecheck/lint and architecture dependency tests.
- [x] Build both applications, run basic HTTP/health tests and apply/inspect a migration on disposable SQL Server. Document exact tested versions and PowerShell startup/reset commands.

Exit: reproducible clean-machine restore/build, working local API/SPA/SQL connectivity and health checks. No mock auth bypass or business dashboard metrics. Schema only contains approved infrastructure prerequisites; data-bearing tenant tables arrive with enforced tenant isolation.

## Phase 3 — authentication and tenant foundation (implemented and locally verified)

- [x] Identity verification/reset/MFA, company registration/invitation, controlled platform bootstrap and company activation/suspension.
- [x] Membership-scoped JWT, secure cookie refresh rotation, CSRF/Origin controls, session revocation and multi-company selection.
- [x] Company roles, explicit permission templates, scopes, resource handlers, authorization-version checks and escalation prevention.
- [x] TenantContext, EF filters, write validation, composite FKs, RLS/interceptors and separate platform store. Foundational audit/outbox/idempotency storage.
- [x] Build login/company-select/session UI connected to real endpoints. Validate session persistence by refresh cookie and no browser persistent token storage.
- [x] Integration tests for every auth state, token reuse race, platform/tenant separation, cross-company CRUD and pooled SQL context.

Exit: two companies with realistic isolated fixtures cannot access one another via API, SQL runtime principal, query bypass, jobs or session selection. Suspended/revoked membership stops access. Auth flow tested in browser and API.

## Phase 4 — organization and core HR

- [ ] Company profile/settings, branch/department hierarchy, designations, users/invitations and scoped role assignment.
- [ ] Employee number generation, basic/private profiles, effective employment assignments and history, tenant-safe documents.
- [ ] Recruitment, performance and exit workflows with approvals and retention policies; do not mark all HR complete after profile CRUD alone.
- [ ] Task basics where needed for management: assignments, status, comments, attachments/history with real database persistence.
- [ ] Shared responsive shell, authorized navigation/search, branch selector, tables/filter/pagination, forms/confirmation/toasts and accessible states.
- [ ] Test company registration -> branch/department -> employee -> invitation/role -> assignment/exit. Test duplicates, cycles, concurrency, scoped fields and uploads.

Exit: core company/HR workflows work end to end with audit, permissions and SQL relationships. Private HR fields do not leak through employee lists or dashboard/search responses.

## Phase 5 — transactional business modules

Deliver in increments, each independently tested and documented:

1. Attendance and leave: shifts, intervals/breaks, corrections, late/overtime policies, holidays, balances, accrual, request/approval/rejection. Test overnight/DST, overlaps, concurrency and leave integration.
2. Accounting foundation before any module posts: account types, fiscal periods, configured tax, balanced posting/reversal service, document numbering, maker/checker and transactional outbox. Test direct SQL invariant enforcement and failed transaction rollback.
3. Payroll: salary components/structures, effective rules, snapshots, calculations, independent review/approval, posting and payslips. Test configured rounding/allowances/deductions/overtime and missing-rule failures; no hardcoded statutory rates.
4. Inventory and purchasing: products, units, warehouses, balances/valuation, reservations, transfers/adjustments, suppliers, requests/orders, partial receipts, matched supplier invoices, credits/returns/payments. Test overselling/deadlocks, retries and stock/GL reconciliation.
5. Sales and remaining finance: customers, quotes/orders, shipments, invoices, returns/credits, payment allocations, expenses/income, bank statements/reconciliation, aging and statements. Test partial fulfillment, tax snapshots, period close and payment over-allocation.

Exit: all eight requested business areas have real scoped APIs/UI, persisted records, workflow guards and ledger reconciliation. Each posting failure leaves zero partial stock/financial effects. Configuration and test fixtures are explicit and cannot appear as production business data.

## Phase 6 — advanced features

- [ ] Durable notification history/read state plus SignalR groups/reconnect catch-up, approval/payroll/task/stock alerts and preferences.
- [ ] Complete task reminders/history/files and recruitment/performance integrations not already delivered in Phase 4.
- [ ] Real date-filtered dashboard: employees/branches/revenue/expenses/P&L/tasks/attendance/sales/purchases/recent activities/notifications, each permission-filtered.
- [ ] Employee/attendance/payroll/sales/purchase/inventory/finance/branch reports, asynchronous PDF and XLSX export and protected download/expiry.
- [ ] Audit/security/session views, secure file lifecycle/scan/retention, background schedules and measured Redis caching. Introduce RabbitMQ only for an identified consumer.
- [ ] Reconcile all report totals to transactional source; test export scope changes after request, notification tenant boundaries and worker retries.

Exit: no fake analytics; no unauthorized aggregate leakage; notification and export failures are recoverable and observable.

## Phase 7 — production preparation

- [ ] Complete backend unit/application/HTTP/authorization/SQL transaction tests and frontend component/form/API/auth tests.
- [ ] Run real SQL Server integration tests with migrations/RLS and runtime principal, not SQLite or EF InMemory as isolation evidence.
- [ ] Playwright workflows: registration, employee creation, attendance, leave approval, payroll, PO/receipt, sales invoice/payment and financial reporting, including two-company negative paths.
- [ ] Security review, threat-model closure, dependency/secret/container scans, upload testing, permission matrix review and recovery exercise.
- [ ] Representative load/soak tests with measured throughput/p95/p99/resources, tenant fairness and realistic background load; agree acceptance and availability targets.
- [ ] Hardened production images, Azure environment IaC, OIDC CI/CD, migration gates, monitoring/alerts, backups/PITR and restore runbooks.
- [ ] Full installation, API, auth, roles, modules, testing, deployment and troubleshooting documentation. Provide handover with known limitations and evidence.
- [ ] Obtain explicit approval before deployment/publishing to external production infrastructure.

Exit: staging acceptance, documented security/performance/recovery evidence and deployment approval. Production readiness is a tested result, not a description of the architecture.

## Test strategy by invariant

| Layer | Coverage and tool direction | Evidence required |
| --- | --- | --- |
| Domain unit | xUnit, payroll/rounding/leave/costing/journal invariants and state transitions | Boundary cases and independent expected results |
| Application | Scoped orchestration, validators, maker/checker, idempotency | Denied and successful paths; no mirrored implementation-only tests |
| SQL/HTTP integration | WebApplicationFactory + real SQL Server disposable instance/container; runtime DB identity | Migrations, RLS pooled context, composite FK, rollback, concurrency, auth middleware |
| Architecture | Project dependency and module boundary rules | No Domain->Infrastructure or feature internals coupling |
| Frontend | Vitest + Testing Library, Zod forms, Axios errors/query cache, auth refresh and scope switch | User interactions, accessible errors and cleanup; test doubles only within tests |
| E2E | Playwright against actual API/SQL fixtures | Complete user workflows and cross-company denial |
| Performance | k6 or equivalent pinned during setup | Reproducible dataset/profile and latency/error/resource report |
| Recovery/security | Restore drill and adversarial authorization/upload/session checks | Reproducible results, unresolved issue severity and owners |

Fixtures use fictional employees/customers, realistic ledger entries and two tenants. They are separate opt-in test tooling and never a final mock backend. Capture discovered regressions with meaningful tests. Do not claim tests ran until commands, environment and results are recorded.

## Required phase-end handoff

Each phase report must state: working functionality demonstrated; exact files created/modified; schema/migrations/data changes; test/build commands and actual results (including skipped/blocked checks); corrected errors; tested PowerShell run commands; remaining scope and critical blockers. Critical failures stop phase advancement. Phase 1 approval is recorded above; Phase 2 results must be reviewed before claiming later-phase functionality.
