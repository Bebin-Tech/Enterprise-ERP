# Security, scalability and deployment design

Phase 3 implementation evidence and current boundaries are in [implemented authentication](phase-3-authentication.md) and the [delivery report](phase-3-report.md). Design items below for files, accounting, Azure recovery, distributed limits and future workflows are not claimed as complete.

Design requirements, not evidence that controls are implemented. Identity/tenant details are in `identity-and-permissions.md`; database enforcement is in `database-schema.md`.

## Threats and controls

| Threat | Planned control | Required validation |
| --- | --- | --- |
| Cross-company access / object ID guessing | Trusted membership context, resource policies, scoped queries, composite FKs, RLS, isolated files/cache/hub groups | Two-company HTTP, SQL, export, storage, SignalR and worker tests |
| Privilege escalation / mass assignment | Explicit command DTOs; assigner delegation checks; authorization-version invalidation; no body-supplied actor | Grant escalation, ownership mutation, stale token and multi-role tests |
| Stolen/replayed session | Identity hashing/MFA, short access JWT, hashed rotating refresh tokens, reuse-family revocation, server-side session checks | Replay races, logout-all, reset, disabled membership/company tests |
| SQL injection | EF parameterization, allowlisted sort/filters, no interpolated dynamic SQL | Invalid filter/sort tests; raw SQL review |
| XSS / unsafe content | React escaping, plain text comments by default, strict CSP; vetted sanitization if rich text is later introduced | Stored payload rendering tests; no unsafe HTML injection |
| CSRF | Same-origin production, Strict cookies, CSRF header/session binding, Origin validation on cookie flows | Cross-origin form/fetch and missing/invalid token tests |
| Upload abuse / malware | Per-parent authorization, size/type/signature limits, random storage keys, quarantine, malware scan, no executables or active SVG/HTML; safe download headers | Spoofed MIME, path traversal, oversized/zip-bomb, infected and cross-tenant file tests |
| Accounting fraud / corruption | Immutable posted journals, balanced posting path, maker/checker, period locks, idempotency, reversals, audit | Direct invalid write, concurrency, retry and rollback tests |
| Credential / PII leakage | DTO allowlists, structured-log redaction, encrypted private fields, vault secrets, protected backups | Response/log scans and secret scanning |
| Resource exhaustion | Endpoint/IP/account/tenant rate limits, bounded lists/queries, upload/export quotas, job backpressure | Load/abuse tests with per-tenant fairness |
| Data loss | Point-in-time recovery, tested restores, audited migration gates, immutable export/backup access controls | Restore drill and recovery rehearsal |

Use TLS end-to-end, HSTS in production, `X-Content-Type-Options: nosniff`, `Referrer-Policy`, restrictive `Permissions-Policy`, and CSP including `frame-ancestors 'none'`. Avoid unsafe-inline/eval; validate chart/style integrations against CSP. CORS allows only explicit development origins with credentials as needed; no wildcard credentials. Reject unexpected forwarded hosts and trust forwarded headers only from known proxies. API errors use safe Problem Details and correlation IDs.

Secrets use dotnet user-secrets or development environment injection locally and Azure Key Vault/managed identity in production. Vite environment variables are public build output: never put database strings, JWT private keys or service credentials into `VITE_*`. Production signing keys rotate with key IDs and a verification overlap, not a static key in source. Backups and object storage use encryption at rest; field encryption keys are separate and versioned. Encrypting data without a recoverable key-rotation plan is insufficient.

Audit login attempts, company changes, permission changes, approvals, sensitive reads/exports, rule changes, postings and reversals. Record actor, company, resource, action, time, correlation ID and redacted changes. Deny runtime update/delete of audit records; export to retention-protected storage for tamper resistance. Do not log password hashes, access/refresh/reset tokens, full bank identifiers, raw attachment bodies or unrestricted request JSON. Retention and anonymization must be approved per deployment jurisdiction.

## Transactions and asynchronous work

Use SQL transactions for aggregate changes and cross-module stock/finance postings. Concurrency-sensitive balances use row locking/rowversion and deterministic lock ordering, with bounded deadlock retry only on idempotent operations. No external network call takes place inside a long database transaction. Read committed snapshot isolation can reduce reader/writer blocking after SQL Server testing; it does not replace stock/leave/payment locks.

Outbox rows commit with business state. Hangfire workers claim jobs, check company and initiating user authority where applicable, and dispatch durable side effects after commit. Store job execution metadata in SQL Server initially. Retry transient failures with exponential backoff and bounded attempts; dead-letter permanent failures, expose operator retry with original idempotency key, and alert on backlog age. Consumers store inbox deduplication in the same transaction as their effects. Delivery is at least once; do not claim exactly-once messaging.

RabbitMQ is deferred until a separate durable consumer/integration needs it. Then use durable queues, publisher confirms, manual acknowledgements, dead-letter queues and tenant-aware envelopes without secrets. The SQL outbox stays necessary even when RabbitMQ exists. SignalR is a live hint over durable notification history, not a message queue.

## Performance and horizontal scale

- SQL projections use no-tracking reads, explicit select columns, bounded includes and server pagination. Measure queries and execution plans before adding covering indexes or precomputed reporting tables. Avoid N+1 queries and unrestricted cross-module eager loading.
- Redis initially caches small company reference data and expensive permission-filtered report results only where measured. Keys include environment, company, permission/scope fingerprint, filters and schema version; invalidation follows committed changes. Do not cache sensitive payroll casually. Redis failure falls back to SQL for optional caches; it must not fail open for authorization.
- Keep API instances stateless. Persist ASP.NET data-protection keys securely across nodes; use shared session revocation and distributed rate limits at gateway/store. Multiple workers use database job locks. SignalR uses a Redis backplane or Azure SignalR Service when multiple API instances are deployed.
- Separate long-running PDF/Excel exports and payroll batches from HTTP requests, with cancel/status/result endpoints, quotas, expiry and reauthorization. Avoid holding an entire tenant dataset in browser memory. Report large data from streamed/paged SQL projections.
- Track latency percentiles, throughput, error rate, SQL waits/deadlocks, pool saturation, memory/CPU, cache hit rate, job retries, outbox lag and hub connections. Serilog structured logs plus OpenTelemetry traces/metrics feed Azure Monitor/Application Insights. Liveness checks process health only; readiness checks essential dependencies without exposing credentials.
- No capacity claim is authorized by this document. Load tests must use an agreed tenant-size/workflow mix and report p50/p95/p99, throughput, errors, resource use and the tested deployment specification. Acceptance thresholds and availability targets must be agreed before production.

## Local / staging / production topology

| Environment | Planned services | Isolation |
| --- | --- | --- |
| Windows local | Vite dev server, API/worker, SQL Server Developer or Linux container, Redis; optional broker profile | Local-only bound ports, development secrets, synthetic explicit opt-in test fixtures |
| Staging | Production-like containers, separate SQL and storage, real migrations, separate keys/provider sandbox | No production PII or credentials; restricted access |
| Azure production | Static SPA through same-origin gateway, App Service or Container Apps API/worker, Azure SQL, Azure Managed Redis, private Blob storage, Key Vault, Azure Monitor; Azure SignalR if scaling | Managed identities, private service endpoints where supported, least privilege and environment-specific networks |

Choose one Azure compute option during Phase 7 based on measured workload and operating requirements. Azure SQL is the planned managed SQL Server-compatible target; test migrations, RLS and posting SQL against that target. RabbitMQ, if needed, requires a managed RabbitMQ provider or dedicated supported hosting; do not silently replace its protocol with an incompatible Azure service.

Compose will contain actual pinned SQL Server/Redis images and optional RabbitMQ only when introduced; images require immutable digests after vulnerability/architecture validation. Docker multi-stage builds run as non-root, expose health checks, minimize images and keep secrets out of layers. SQL Server Developer is local/test only; production licensing/service tier is an operator decision.

## CI/CD release flow

Phase 2 adds build/type/lint/basic test CI; later phases expand it. Pull requests run .NET restore in locked mode/build/tests, frontend `npm.cmd ci`/typecheck/lint/build/tests, SQL Server integration tests, migration validation, tenant-isolation checks, Playwright workflows, secret/dependency/container scans and SBOM generation. Never expose CI secrets to untrusted fork builds. GitHub Actions pins reviewed actions by full commit SHA, uses minimum permissions and Azure OIDC rather than long-lived cloud passwords.

Release: build once -> sign/version artifacts -> deploy staging -> migrate with separate limited migration principal -> smoke/workflow checks -> production environment approval -> backup/recovery verification -> expand/contract migration -> deploy API/worker/SPA -> readiness and smoke checks -> monitor. Jobs and APIs must tolerate schema transition; migrations are never run by every application replica. Feature flags hide incomplete workflows, not bypass backend invariants.

Rollback restores the previous compatible image; destructive schema changes require a forward fix or rehearsed restore. Document migration compatibility, maintenance windows and recovery plan per release. Do not automatically run down-migrations on production financial data.

## Backup, recovery and troubleshooting

Use Azure SQL automated backups/PITR with retention chosen for legal/business requirements; self-hosted SQL requires encrypted full/differential/log backup schedules, separate storage and integrity checks. Blob retention/versioning and encryption-key backup must align with database recovery. Agree RPO/RTO before launch and prove them with isolated restore drills. A successful backup job alone is not recovery evidence.

Runbooks to implement in Phase 7: restore database + files + keys; revoke compromised sessions/rotate keys; stalled outbox/poison job; migration failure; SQL pool exhaustion; Redis outage; broker outage; payroll posting reconciliation; stock valuation reconciliation; financial period reopen; company suspension and recovery.

Phase 2 update: development scripts discover the installed .NET SDK, Docker Desktop is running and local SQL/Redis have been initialized. The API uses a SELECT-only SQL principal; local migrations use a separate administrator. This does not establish tenant isolation or production readiness: auth/business tables/RLS begin in Phase 3 and Azure/recovery work remains Phase 7. See README and Phase 2 results for verified commands.

Reference: Microsoft documents SQL Server RLS filter/block predicates and application session context patterns in [Row-level security](https://learn.microsoft.com/en-us/sql/relational-databases/security/row-level-security?view=sql-server-ver17). The application must also enforce resource authorization and protect its SQL credentials.
