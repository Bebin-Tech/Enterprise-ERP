# Identity and granular authorization

Phase 3 is implemented. This original policy proposal is retained for broader module planning; [implemented authentication](phase-3-authentication.md) records exact routes, active scopes, delegated template authority, separate SQL principals, refresh/CSRF/MFA behavior, local SMTP and remaining production requirements.

## Authentication lifecycle

1. ASP.NET Core Identity owns global accounts, password hashing, verification, lockout, MFA and password reset. Do not implement a custom password store. Account existence is not disclosed by login/reset responses.
2. Verified login establishes a short-lived membership-selection session if several companies exist. The client selects a membership; the server checks account status, membership status and company state before issuing a company-scoped access token. A single-company login may select it directly.
3. Proposed access token lifetime: 5 minutes, signed asymmetrically, with validated issuer, audience, expiry, algorithm and key ID. Claims contain `sub`, `sid`, `jti`, active company/membership identifiers and authorization version. They contain no salary, password, bank details or uncontrolled permission list. Platform tokens use a distinct audience/policy and cannot enter company endpoints.
4. The SPA keeps access tokens in memory. Refresh tokens are random opaque secrets sent only in Secure, HttpOnly, SameSite=Strict, host-only cookies. Proposed idle lifetime: 7 days; absolute session lifetime: 30 days, configurable downward. Persist only a cryptographic token hash; never store tokens in localStorage/sessionStorage or log them.
5. Refresh rotates token and invalidates predecessor atomically in SQL. Single-use token replay revokes its entire family and records a security event. The frontend coordinates refresh across tabs; refresh responses use no-store headers. A lost rotation response may require login; do not weaken replay detection to hide this case.
6. Cookie-authenticated login, refresh, logout and company-switch routes validate Origin and anti-CSRF token/header. The CSRF token is issued by a same-origin endpoint and bound to the session; its readability is intentional and distinct from HttpOnly refresh cookies. Bearer-only API routes do not accept cookie authentication as an alternate path.
7. Logout revokes session/family server-side and clears cookies; logout-all/password reset/critical account changes revoke all sessions and advance security version. Role/scope changes advance membership authorization version. Membership/account/company status and revocation are checked server-side on every authorized request using SQL initially. Caching these decisions later requires proven invalidation; stale cached access after suspension is unacceptable.
8. Company switch verifies target membership, revokes/replaces the active family, issues a new scoped token and reconnects SignalR. Clear all TanStack Query caches, pending exports and tenant UI state. Do not reinterpret the same token under a client-selected CompanyId header.

For browser SignalR, use bearer header where supported; if transport requires `access_token` in the query, accept it only on the exact hub path, redact URLs in logs and use very short token lifetime. Reconnect and reauthorize after refresh; disconnect/revoke group membership when access is removed. Never trust group names supplied by clients.

## Tenant resolution and enforcement

Every company request resolves an immutable TenantContext from the validated token and current membership record. A public slug may identify a company for discovery but cannot authorize access. Missing context fails closed; it never means all companies. `CreatedBy` and CompanyId are set from server context. DTOs exclude tenant/user ownership fields unless the field is a resource target subject to separate checks.

Layers of enforcement: permission/resource handler -> company/branch/department/self query predicates -> EF global filters -> SaveChanges tenant write validation -> composite foreign keys -> SQL Server RLS FILTER and BLOCK predicates. Soft-delete filters are additional and cannot replace tenant filters. Never expose `IgnoreQueryFilters` through ordinary repositories. Administrative reporting uses a separate explicitly authorized platform query surface.

RLS uses a per-connection SESSION_CONTEXT company identifier set by a connection interceptor before any query. Explicitly overwrite context on every open/reuse and clear it when returning the connection; test both successful and failed requests on pooled connections. Do not set a read-only session value that prevents safe reassignment. The runtime principal is not db_owner and cannot disable RLS. Tenant predicates alone do not protect against a compromised SQL credential that can set another context; credential protection, parameterized SQL and application authorization remain necessary. Platform lifecycle tables use a distinct privileged store/principal with no tenant business bypass.

Jobs and outbox consumers load trusted persisted company context, check state and enter an explicit scoped execution boundary. Cached data, object storage paths, exports, search results and SignalR groups all include tenant and authorization scope; SQL isolation alone is insufficient.

## Permission semantics

Permission codes are stable module/action values. Each grant has a scope: `Company`, `AssignedBranches`, `AssignedDepartments` or `Self`. Resource type defines allowed scopes; invalid grants fail validation. Branch and department grants intersect any explicit organizational restrictions; they never broaden ownership through request filters. `Self` maps to the membership's employee record or exact recipient, not arbitrary IDs.

Role grants are additive within the active company, but separation-of-duty rules still prohibit self-approval and unauthorized posting. No wildcard permission is evaluated by the API. Company Admin receives an explicit expanded catalog; grant assignment cannot exceed the assigner's delegated authority. Platform Super Admin cannot assign itself company data permissions through a company endpoint. Custom roles are company-owned and audited.

## Initial catalog

| Area | Explicit permission codes (prefix each with area) | Resource restrictions |
| --- | --- | --- |
| platform | companies.read/create/activate/suspend, plans.read/manage, subscriptions.read/manage, health.read, settings.manage, audit.read | Platform audience only |
| organization | company.read/update, branches.read/create/update/archive, departments.read/create/update/archive, documents.read/upload/delete, settings.manage | Company/assigned branch or department for reads |
| identity | users.read/invite/disable, roles.read/manage, grants.assign, sessions.read/revoke | Company membership; role escalation denied |
| hr | employees.read/create/update/archive, private.read/update, documents.read/manage, assignments.manage, recruitment.read/manage, performance.read/manage, exits.manage | Company, assigned branch/department, Self where appropriate |
| attendance | records.read, checkin, checkout, corrections.request/approve, shifts.read/manage, overtime.approve, reports.read | Checkin/out self; scoped management; no self-approval |
| leave | types.read/manage, balances.read/adjust, requests.read/create/cancel, requests.approve/reject, holidays.read/manage | Employee may create/cancel own pending request; decision scope excludes self |
| payroll | structures.read/manage, rules.read/manage, runs.read/create/calculate/review/approve/post, payslips.read, exports.create | No department-manager salary inference; self only for own payslip |
| inventory | products.read/manage, warehouses.read/manage, stock.read, transfers.create/approve/post, adjustments.create/approve/post, valuation.read, reports.read | Warehouse branch must be permitted |
| purchasing | suppliers.read/manage, requests.read/create/approve, orders.read/create/update/approve/cancel, receipts.read/create/post, invoices.read/create/approve/post, returns.read/create/post, reports.read | Amount limits and no self-approval |
| sales | customers.read/manage, quotations.read/create/update/accept, orders.read/create/update/confirm/cancel, shipments.read/create/post, invoices.read/create/post, returns.read/create/post, credits.create/approve/post, reports.read | Branch/customer resource checks, pricing authority |
| finance | accounts.read/manage, journals.read/create/approve/post/reverse, periods.read/close/reopen, payments.read/create/approve/post, expenses.read/create/approve/post, income.read/create/post, bank.read/manage/reconcile, taxes.read/manage, reports.read/export | Maker/checker and period-close controls |
| tasks | read/create/update/assign/complete, comments.read/create/update, attachments.read/manage, history.read | Self = creator/assignee; manager scope follows task department/branch |
| reports | employees.read, attendance.read, payroll.read, sales.read, purchases.read, inventory.read, finance.read, branches.compare, exports.create/read | Underlying source permissions also required; requester-owned downloads |
| notifications | read, markread, preferences.manage | Exact recipient only; no company-wide personal inbox access |
| audit | events.read/export, security.read, logins.read | Privileged company scope; own session history separately |
| files | upload, download | Requires parent resource permission in addition to generic file permission |
| dashboard | read | Each panel separately checks its source permission |

These grouped suffixes expand into individual catalog entries during Phase 3; they are not string wildcard syntax. Permission codes are seeded reference data with migrations; business records are not prepopulated. Annual policy changes do not require changing permission names.

## Default role templates

| Role | Initial grants | Deliberate restrictions |
| --- | --- | --- |
| Super Admin | All enumerated platform permissions | No implicit tenant business or payroll access |
| Company Admin | Explicit organization and membership administration, company-wide operational management and reports | Self-approval denied; final finance/payroll posting requires separate authorized checker |
| HR Manager | HR management; attendance management; leave decisions/policies; payroll prepare/calculate and authorized HR reports | Posting and approval separated; private fields only as needed |
| Finance Manager | Finance setup, taxes, review/approve/post/reverse/close, payroll review/approve/post, finance reports | Cannot approve own creation; role grants administered separately |
| Accountant | Accounts read, journals create, payments/expenses/income prepare, reconciliations prepare and financial reports | No own approval/post, period reopen or role administration |
| Department Manager | Assigned-department employee basic reads, tasks, attendance reports, leave decisions, performance | No bank/tax/private payroll fields; cannot approve own leave |
| Branch Manager | Assigned-branch organization/basic employees, operational reports, tasks and approvals within delegated limits | No automatic company-wide finance/payroll access |
| Inventory Manager | Authorized warehouses/products/stock, transfers and adjustments, inventory reporting | Separate adjustment approval for own transactions; no ledger administration |
| Sales Manager | Sales/customer/quotation/order/shipment/invoice workflow, sales reporting | Credit/refund authority bounded; no arbitrary journal posting |
| Purchase Manager | Supplier/request/order/receipt/invoice preparation, purchasing reporting | Payment/posting/checker authority assigned separately |
| Employee | Self profile, check-in/out, leave, balances, payslips, assigned/created tasks, personal notifications | No salary/profile updates outside approved requests; no other employees' private data |

Templates are starting points, not hardcoded controller role checks. Test each action/scope combination and combinations of roles. An approval limit policy considers amount, currency, branch and workflow version. If a small company lacks a second eligible approver, the workflow remains blocked until an authorized checker is assigned; do not silently bypass control.

## Required authorization evidence

Test company A vs B for list/detail/create/update/delete/search/export/download/hub/job paths, including existing foreign IDs, malformed/no tenant claims and unauthorized branch/department references. Test platform token rejection on tenant routes, role revocation, multi-role union, self-approval, cached permission invalidation, company suspension, refresh replay and pooled SQL context reuse. Each test must use the SQL Server engine and actual HTTP authorization pipeline where relevant.
