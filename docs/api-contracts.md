# Initial REST API contracts

Business endpoints below remain design contracts except where implemented. Phase 3 implements authentication, sessions, MFA, company selection/lifecycle, tenant roles/grants, member invitation/disable and security audit reads; see the exact [implemented endpoint inventory](phase-3-authentication.md). Infrastructure status/health and development-only OpenAPI/Swagger remain available. HR, finance, inventory and other business endpoints are not exposed yet.

Planned business API base path `/api/v1`. All business routes will be authenticated company-scoped unless marked Public, Session or Platform. CompanyId is derived from authentication; there is no generic tenant-override header. Platform routes use a separate token audience and platform policy.

## Common protocol

- JSON camelCase DTOs, UUID identifiers, ISO-8601 UTC timestamps ending Z; business dates `YYYY-MM-DD`; money/quantity values are decimal strings with explicit currency and validated scale to avoid JavaScript floating-point loss. Server computes prices, tax, balance and totals; frontend formatting never becomes accounting logic.
- Lists: `?page=1&pageSize=25&sort=name&direction=asc&q=...`, page size 1..100, allowlisted sort/filter fields. Response `{ items, page, pageSize, totalCount }`. Large audit/ledger feeds use opaque cursor plus stable `(occurredAt,id)` order and `nextCursor` instead of page totals.
- Date reporting uses explicit inclusive `fromDate` / exclusive `toDate` in company timezone or explicit UTC `from` / `to`. Branch filters are intersected with authorized branch scope. Search is permission-filtered server-side and cannot reveal restricted result counts.
- `201 Created` + Location for create, `200` for representations/actions, `204` for deletion/read state, `202 Accepted` + status URL for jobs. `400` malformed/validation input, `401` unauthenticated, `403` known policy denial, `404` for missing or inaccessible tenant resource, `409` business state/idempotency conflict, `412` concurrency mismatch, `428` missing required If-Match, `429` throttling with Retry-After. Use a consistent safe policy for existence concealment.
- Errors use RFC Problem Details with `type`, `title`, `status`, safe `detail`, `instance`, `traceId`, optional field `errors` and stable business `code`. Do not return SQL text, stack traces, password hashes or raw internal entities.
- Mutable resources return ETag from rowversion. PATCH/PUT and state transitions require `If-Match`. Stale versions return 412. No JSON Patch path can reach ownership/status/security fields; use explicit DTOs and command endpoints.
- Posting/payment/payroll/receipt/stock/export commands require `Idempotency-Key`. Persist company + actor + route + key and request hash transactionally. Same request returns the prior result; changed request with same key returns 409. Unique business source keys protect beyond key retention. Network retries cannot produce duplicate financial records.
- Commands accept resource target IDs, not `CreatedBy`, authoritative CompanyId or current actor IDs. Sensitive employee/payroll DTOs are distinct from basic profile DTOs. Use permission/resource policies listed in the identity document for every action.

## Authentication and platform (Phases 3 and 4)

| Method / route | Input / result | Access |
| --- | --- | --- |
| GET `/auth/csrf` | Session-bound CSRF token; no-store | Public/session |
| POST `/auth/register-company` | `{ companyName, companySlug, adminEmail, password, timeZone, functionalCurrency }`; pending registration acknowledgement | Public; throttled; verification required |
| POST `/auth/verify-email` | Purpose-bound single-use token | Public; throttled |
| POST `/auth/login` | `{ email, password, mfaCode? }`; access token/session metadata or membership selection challenge | Public + CSRF/Origin |
| GET `/auth/memberships` | Basic permitted company memberships | Session; no business data |
| POST `/auth/select-company` | `{ membershipId }`; scoped token and rotated cookie | Session + CSRF; membership verified |
| POST `/auth/refresh` | HttpOnly cookie + CSRF header; rotated cookie and new access token | Session |
| POST `/auth/logout`, `/auth/logout-all` | Revoke current/all sessions | Session + CSRF |
| POST `/auth/forgot-password`, `/auth/reset-password` | Generic acknowledgement; validated reset | Public; throttled |
| GET `/auth/me` | Current user, membership, scoped effective permissions; no secrets | Authenticated |
| GET `/auth/sessions` | Own active sessions, safe device metadata | Authenticated |
| DELETE `/auth/sessions/{id}` | Revoke owned session | Authenticated + ownership |
| POST `/auth/mfa/setup`, `/auth/mfa/confirm`, `/auth/mfa/recovery-codes` | Reauthentication and verified TOTP lifecycle | Authenticated, elevated verification |
| GET `/platform/companies` | Paginated lifecycle records | platform.companies.read |
| POST `/platform/companies` | Controlled company provisioning/invitation | platform.companies.create |
| POST `/platform/companies/{id}/activate`, `/suspend` | Reason, expected version; lifecycle transition | Corresponding platform permission |
| GET/POST `/platform/plans` | Versioned plans | platform.plans.read/manage |
| GET/PUT `/platform/companies/{id}/subscription` | Plan/version/dates; serialized change | platform.subscriptions.read/manage |
| GET/PUT `/platform/settings` | Allowlisted typed global settings | platform.settings.manage |
| GET `/platform/health`, `/platform/audit-events` | Sanitized health / audited platform operations | Dedicated platform permissions |

Company registration is one SQL transaction creating company, initial membership, explicit admin role grants, audit and verification outbox record. No active admin session is issued before verification/activation gates. Bootstrap Super Admin is a one-time operator process using secret management; public registration cannot request that role.

## Organization and HR (Phase 4)

Notation: `GET/POST collection; GET/PATCH/DELETE {id}` defines those exact routes, not arbitrary CRUD over any table. DELETE archives only when business references permit; otherwise return a state conflict. Role and employee deletion never erase financial history.

| Routes | Main contract | Policy family |
| --- | --- | --- |
| GET/PATCH `/company` | Safe company profile, currency/timezone changes subject to posting history | organization.company |
| GET/PUT `/company/settings/{key}` | Allowlisted typed settings, versioned | organization.settings |
| GET/POST `/branches`; GET/PATCH/DELETE `/branches/{id}` | Code/name/address/timezone; archive constraints | organization.branches |
| GET/POST `/departments`; GET/PATCH/DELETE `/departments/{id}` | Code/name/parent/manager; cycle validation | organization.departments |
| GET/POST `/designations`; PATCH/DELETE `/designations/{id}` | Name/grade, active state | hr.assignments.manage / employee reads |
| GET `/users`; POST `/users/invitations`; POST `/users/{id}/disable` | Membership operations, no global account deletion | identity.users |
| GET/POST `/roles`; GET/PATCH/DELETE `/roles/{id}` | Company-owned roles, explicit permission scopes | identity.roles |
| PUT `/roles/{id}/permissions`; PUT `/users/{id}/role-grants` | Replace validated grants, advance auth version, audit | identity.grants.assign |
| GET/POST `/employees`; GET/PATCH/DELETE `/employees/{id}` | Basic profile, generated employee number | hr.employees |
| GET/PATCH `/employees/{id}/private-details` | Separate restricted bank/tax/personal DTO | hr.private |
| POST `/employees/{id}/assignments`; GET `/employees/{id}/history` | Effective dates, branch/department/designation/manager | hr.assignments.manage / employees.read |
| GET/POST `/recruitment/requisitions`, `/recruitment/candidates` | Staffing request / consent-limited candidate record | hr.recruitment |
| PATCH `/recruitment/candidates/{id}`; POST `/recruitment/candidates/{id}/interviews` | Stage update and interview scheduling | hr.recruitment.manage |
| GET/POST `/performance/cycles`; GET/POST `/performance/reviews`; PATCH `/performance/reviews/{id}` | Controlled review workflow and scope | hr.performance |
| GET/POST `/employee-exits`; POST `/employee-exits/{id}/approve`, `/complete` | Checklist, last working day, membership revocation | hr.exits.manage |

Employee creation example: request `{ firstName, lastName, workEmail, hireDate, branchId, departmentId, designationId, managerEmployeeId? }`; response `{ id, employeeNumber, firstName, lastName, workEmail, hireDate, status, currentAssignment }` plus ETag. Tenant IDs and private salary/bank details are absent. Initial assignment and employee number allocation occur atomically. Any referenced organizational entity must belong to this company and permitted scope.

## Business workflows (Phase 5)

| Module | Planned endpoints | Critical behavior |
| --- | --- | --- |
| Attendance | GET `/attendance`; POST `/attendance/check-in`, `/attendance/check-out`; GET/POST `/shifts`; PATCH `/shifts/{id}`; POST `/shift-assignments`; POST `/attendance/{id}/corrections`; POST `/attendance-corrections/{id}/approve`, `/reject`; POST `/attendance/{id}/overtime-approval`; GET `/attendance/summary` | Self clocking uses server time; corrections require reviewer; shift overlap/version policies |
| Leave | GET/POST `/leave-types`, `/leave-policies`; PATCH `/leave-policies/{id}` for unused draft versions; GET `/leave-balances`; POST `/leave-balance-adjustments`; GET/POST `/leave-requests`; POST `/leave-requests/{id}/approve`, `/reject`, `/cancel`; GET/POST `/holidays`, `/holiday-calendars` | Locked ledger; rejection reason; effective policy; own/managed access |
| Payroll | GET/POST `/salary-components`, `/salary-structures`, `/payroll-rule-sets`, `/pay-groups`; POST `/employees/{id}/salary-assignments`; GET/POST `/payroll-runs`; POST `/payroll-runs/{id}/calculate`, `/review`, `/approve`, `/post`; GET `/payroll-runs/{id}/records`; GET `/payslips/{id}`, `/payslips/{id}/download` | Idempotent calculation/posting, immutable snapshots; no configured rates means blocked validation |
| Inventory | GET/POST `/products`, `/categories`, `/units`, `/warehouses`; PATCH `/products/{id}`, `/warehouses/{id}`; GET `/stock`, `/stock/movements`, `/stock/valuation`; GET/POST `/stock-transfers`, `/stock-adjustments`; POST `/{stock-transfers|stock-adjustments}/{id}/approve`, `/post` | Approved atomic movements, locked balances, moving average, no negative stock |
| Purchasing | GET/POST `/suppliers`, `/purchase-requests`, `/purchase-orders`, `/goods-receipts`, `/supplier-invoices`, `/purchase-returns`, `/supplier-credit-notes`; PATCH `/purchase-orders/{id}`; POST `/purchase-requests/{id}/approve`; POST `/purchase-orders/{id}/submit`, `/approve`, `/cancel`; POST `/goods-receipts/{id}/post`; POST `/supplier-invoices/{id}/approve`, `/post`; POST `/purchase-returns/{id}/post`; POST `/supplier-credit-notes/{id}/approve`, `/post` | Matching receipts/invoices; stock and AP postings share transactions |
| Sales | GET/POST `/customers`, `/quotations`, `/sales-orders`, `/shipments`, `/invoices`, `/sales-returns`, `/credit-notes`; PATCH `/quotations/{id}`, `/sales-orders/{id}`; POST `/quotations/{id}/accept`; POST `/sales-orders/{id}/confirm`, `/cancel`; POST `/shipments/{id}/post`; POST `/invoices/{id}/post`; POST `/sales-returns/{id}/post`; POST `/credit-notes/{id}/approve`, `/post` | Reserve/ship/invoice quantities checked, server pricing/tax, linked returns and credits |
| Finance | GET/POST `/accounts`, `/fiscal-years`, `/tax-codes`, `/tax-rate-versions`, `/journals`, `/payments`, `/expenses`, `/income-records`, `/bank-accounts`; GET `/fiscal-periods`; POST `/fiscal-periods/{id}/close`, `/reopen`; POST `/journals/{id}/approve`, `/post`, `/reverse`; POST `/payments/{id}/approve`, `/post`; POST `/payments/{id}/allocations`; POST `/expenses/{id}/approve`, `/post`; POST `/income-records/{id}/post`; POST `/bank-statements/import`; GET/POST `/bank-reconciliations`; POST `/bank-reconciliations/{id}/matches`, `/finalize`; GET `/ledger`, `/receivables`, `/payables` | Balanced double-entry, open-period lock, maker/checker, atomic allocations and immutable postings |

Braced route alternatives above enumerate each named resource and are documentation shorthand, not literal route syntax. Lookup GET `/{resource}/{id}` is included for each listed collection with the same scoped read policy. Draft update/archive endpoints are added only with explicit DTO and valid workflow rules; there is no generic entity mutation endpoint.

Journal request example: `{ entryDate, description, lines: [{ accountId, debit: "1250.0000", credit: "0.0000", branchId? }, { accountId, debit: "0.0000", credit: "1250.0000" }] }`. Creation saves a draft; `/approve` checks a different authorized actor; `/post` revalidates accounts, period, version and equality transactionally. Posting returns journal number, status and posted timestamp. An unbalanced journal is rejected with a stable `journal.unbalanced` error and no partial ledger write.

Leave decision request: `{ reason? }` with If-Match and idempotency key; server derives approver. If another approval wins the race, return prior idempotent outcome or a state/version conflict; never consume the balance twice.

## Tasks, analytics and advanced features (Phases 4–6)

| Routes | Contract and authorization |
| --- | --- |
| GET/POST `/tasks`; GET/PATCH/DELETE `/tasks/{id}`; PUT `/tasks/{id}/assignees`; POST `/tasks/{id}/complete`; GET/POST `/tasks/{id}/comments`; PATCH `/tasks/{id}/comments/{commentId}`; GET `/tasks/{id}/history` | Scoped task workflow; employee ownership/assignment and parent permission |
| GET `/dashboard?fromDate=&toDate=&branchId=` | Real persisted metrics; restricted panels omitted with availability metadata, no leaked aggregate totals |
| GET `/search?q=&types=` | Authorized grouped results; no unrestricted global index |
| GET `/reports/{employees|attendance|payroll|sales|purchases|inventory|profit-loss|balance-sheet|cash-flow|trial-balance|branch-comparison}` | Source-specific permissions; approved date and scope filters; posted ledger for financial statements |
| POST `/report-exports` | `{ reportType, format: "pdf" or "xlsx", filters }`; 202 + status URL; source and export permission |
| GET `/report-exports/{id}`; GET `/report-exports/{id}/download` | Requester or specifically delegated access; reauthorization at download; expiring object access |
| GET `/notifications`; GET `/notifications/unread-count`; POST `/notifications/{id}/read`, `/notifications/read-all`; GET/PUT `/notification-preferences` | Exact recipient scoping; read-all affects own inbox only |
| GET `/audit-events`, `/security-events`, `/login-history` | Safe redacted views with respective audit permissions; cursor pagination |
| POST `/files/upload-intents`; POST `/files/{id}/complete`; GET `/files/{id}/download`; DELETE `/files/{id}` | Parent type/id authorized, declared content/size, quarantine/scan, reauthorized private download |
| GET/POST `/company/documents`, `/employees/{id}/documents`, `/tasks/{id}/attachments` | Typed parent link to validated clean file; parent permission required |
| GET `/health/live`, `/health/ready` | Minimal unauthenticated probe response; detailed dependency health operator-only |

SignalR `/hubs/notifications` sends `notification.created { id, type, occurredAt }` to server-assigned company/member groups. Clients refetch authorized DTOs; SignalR delivery is not the source of truth. Provide reconnect catch-up through durable notification list/cursor. No client method may join an arbitrary company or user group.

OpenAPI generation begins in Phase 2 and becomes authoritative alongside integration tests as endpoints are implemented. Swagger UI is development-only or operator-authenticated. Endpoint availability follows the development plan; a contract here is not a working API claim.
