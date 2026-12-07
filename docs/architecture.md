# Phase 1 architecture proposal

Phase 3 implementation update: the application remains one modular monolith and one SQL database, with separate control/Identity and tenant EF contexts/runtime SQL principals to enforce a stronger boundary. The membership authentication graph is control-plane metadata; private business records belong in the RLS-protected tenant plane. See [implemented security decisions](phase-3-authentication.md) for the precise boundary and migration order; it supersedes the initial single-DbContext proposal below.

## Scope and assumptions

BEBIN ENTERPRISE manages multiple companies, branches, departments, employees and business workflows. This phase designs all requested modules; implementation follows the seven specified phases. Approval of this proposal does not mean any module already exists.

Proposed assumptions, subject to owner review before implementation:

- A company is the tenant boundary. One person has a global Identity account and may hold memberships in several companies, but every company access token selects exactly one active membership.
- Platform administrators manage company lifecycle, plans and operational health. Their platform role grants no implicit access to payroll, employee documents or accounting records. Any future support access requires an explicit, expiring, audited grant and a separate workflow.
- Company onboarding uses verified registration or invitations. Company creation starts in PendingVerification; activation is a controlled platform operation. Company identifiers, membership roles and user identifiers are never accepted as authorization evidence from request bodies.
- The default deployment uses a shared database and schema with company keys, composite foreign keys, EF filters and SQL Server row-level security (RLS). A dedicated database deployment can be designed later for contractual isolation needs; it is not silently promised in the initial implementation.
- Initial finance uses one functional currency per company, configurable fiscal year and timezone. Documents capture currency and rate snapshots; multicurrency revaluation/consolidation is a separate approved extension. Branches share the company ledger.
- Payroll, tax, leave accrual and statutory rules are effective-dated company configuration. Jurisdiction, rounding, tax treatment and opening balances require company configuration; the system cannot issue payroll until required rules are present. No country-specific rates are assumed.
- Inventory begins with perpetual moving weighted-average costing, negative stock prohibited and one base unit per product with explicit conversions. Stock issues are not backdated before a closed valuation period. Lot/serial tracking and manufacturing are later scope decisions.
- Browser and API use a single public origin in production. Private object storage holds files; SQL Server holds metadata. Email provider, subscription payment provider and legal retention periods remain deployment decisions. Phase 1 defines integration interfaces rather than inventing credentials or legal rules.
- Attendance stores UTC instants and a company/shift timezone identifier; leave and payroll business dates use `date`. Overnight shifts and daylight saving transitions must be tested. No biometric or geolocation surveillance is assumed.

## Logical architecture

```mermaid
flowchart LR
    Browser[React TypeScript SPA] --> Edge[HTTPS same-origin gateway]
    Edge --> API[ASP.NET Core API and SignalR]
    API --> App[Application use cases and authorization]
    App --> Domain[Domain rules]
    App --> Infra[Infrastructure adapters]
    Infra --> SQL[(SQL Server)]
    Infra --> Redis[(Redis cache and scale-out)]
    Infra --> Blob[Private object storage]
    Worker[Hangfire worker] --> App
    Worker --> SQL
    Worker --> Outbox[Outbox dispatcher]
    Outbox --> Broker[RabbitMQ when required]
```

The arrows show runtime collaboration. Compile-time references are: Domain has no infrastructure dependency; Shared contains only genuinely cross-cutting primitives; Application references Domain/Shared; Infrastructure references Application/Domain/Shared; API composes Application and Infrastructure; Worker composes the same layers. Do not put entity models or domain calculations in Shared to avoid module boundaries.

Start with a single API process and worker host, deployed together locally and independently in production when jobs require it. These are deployment units of one modular monolith, not independent business microservices. Modules use explicit application services and internal contracts; no generic repository around every EF operation. Application services use narrowly defined persistence interfaces; Infrastructure implements EF queries and transaction boundaries. One DbContext/migration stream initially preserves cross-module transaction integrity.

## Module ownership

| Module | Owns | Collaboration |
| --- | --- | --- |
| Platform | Company lifecycle, subscription plans, platform settings, health | Dedicated platform policies; no unrestricted tenant reads |
| Identity | Accounts, memberships, sessions, company roles, permission scope | All modules enforce membership and permission policies |
| Organization | Company profile, branches, departments, designations | HR assignments and branch scoping |
| HR | Employees, history, recruitment, performance, exits | Attendance, leave, payroll, tasks |
| Attendance | Shifts, assignments, check-in/out, lateness, overtime | Approved leave, holidays and payroll inputs |
| Leave | Categories, policy, balances, application/approval | Attendance exclusions and payroll snapshots |
| Payroll | Salary structures, effective rules, runs, payslips | HR, attendance, leave and balanced finance postings |
| Inventory | Products, units, warehouses, stock ledger/costs | Goods receipts, sales shipments, transfers and returns |
| Purchasing | Suppliers, requests, purchase orders, receipt and supplier invoice workflow | Inventory receipts and AP postings |
| Sales | Customers, quotes, orders, shipments, invoices and returns | Inventory issues and AR postings |
| Finance | Accounts, fiscal periods, journals, tax, bank reconciliation, payments | Sole owner of posted ledger and financial statements |
| Tasks | Assignments, comments, attachments, task history | Tenant employee references and reminders |
| Reporting | Read queries, filtered dashboards and asynchronous exports | Source data access policies and ledger-derived finance |
| Notifications | Durable recipient history, real-time delivery, read state | Outbox events, user/company SignalR groups |
| Audit/Files | Security and change history; scanning and file metadata | All modules; no arbitrary public file URLs |

Synchronous operations that must succeed together share a SQL transaction: receipt + stock movements, invoice + journal, payroll posting + ledger, journal + lines, transfer out + transfer in. Persist an outbox event in that transaction; dispatch after commit. SignalR and email failures never undo a completed business transaction. RabbitMQ consumers, if introduced, use inbox deduplication and retries; no distributed transaction is assumed.

## Critical business rules

- An organization suspends access and refresh immediately; durable jobs recheck company state before execution. Historical accounting data remains retained and protected.
- Employees have effective-dated department/branch/designation and manager history. Exit workflows revoke company membership when configured and cannot remove the global account from unrelated companies.
- Attendance prevents overlapping open intervals and invalid check-out; approved corrections preserve originals and approver identity. Overtime requires policy and approval, not merely elapsed time.
- Leave approval uses a locked/versioned balance ledger in one transaction and prevents overspending or duplicate decisions. Overlapping leave is validated against active requests, shifts, holidays and policy.
- Payroll is Draft -> Calculated -> Reviewed -> Approved -> Posted; calculation snapshots freeze rule versions and inputs. A unique company/pay group/period run and idempotent posting prevent duplicate salary liabilities. Paid status derives from payment allocations. Corrections use adjustment runs.
- Purchase orders follow Draft -> Submitted -> Approved -> PartiallyReceived -> Received/Closed; receive only approved quantities within configured tolerances. Supplier invoices match receipts/order lines and detect duplicate supplier invoice numbers.
- Sales follow quote/order approval, stock reservation, shipment and invoicing. Credits and returns explicitly link original quantities; tax, discounts and rounding are computed server-side from effective configuration and retained on each document.
- Draft journals may change; posting requires open fiscal period, active posting accounts and equal total debits/credits in functional currency. Posted journals and stock movements cannot be edited/deleted. Corrections create linked reversal entries and replacement documents.
- Payment allocations cannot exceed unallocated payment or document balance. AR/AP balances derive from posted documents, credits and allocations. Reconciliation does not rewrite ledger history.
- Financial reports derive from posted journal lines; dashboards derive from persisted business records. Empty data returns zero/empty results with a stated date interval and timezone, never seeded business metrics.

## Frontend design

Use the requested navy/white/light-grey visual language with accessible contrast, rounded cards, subtle shadows, reusable spacing tokens and consistent Lucide icons. The responsive shell has a collapsible sidebar and mobile drawer; navigation groups follow Dashboard, Organization, HR, Attendance, Leave, Payroll, Inventory, Purchases, Sales, Finance, Tasks, Reports, Notifications and Settings.

Top bar: authorized global search, accessible branch selector, notification count and profile/account actions. Branch selection only narrows server-authorized scope. The dashboard shows a small summary set, trends and actionable items; charts use date filters and source-backed APIs. Payroll/finance cards require their own permissions. Do not expose restricted figures in a general dashboard response.

Feature modules own pages, API functions, forms, schemas and query keys. Shared components provide paginated tables, confirmation dialogs, form fields, status tags, date/currency formatting, loading/empty/error states and toast feedback. React Hook Form/Zod validates inputs for usability; FluentValidation and domain rules remain authoritative. TanStack Query caches server state and is cleared on sign-out/company switch; Axios centralizes credentials and Problem Details handling. Access token refresh is single-flight; never automatically replay a non-idempotent command without an idempotency key.

Route guards hide unavailable UI; API resource policies enforce authorization independently. No fake buttons or incomplete workflow actions are displayed as available functionality. Support keyboard navigation, focus restoration, screen-reader labels, reduced motion and mobile tables. Recharts always has an accessible tabular equivalent. No third-party chart asset is required in Phase 1.

## Architecture decisions and review risks

| Decision | Benefit | Cost / release gate |
| --- | --- | --- |
| Modular monolith | Consistent transactions and simpler operations | Module boundary tests and one migration owner |
| Shared SQL plus RLS | Efficient tenant provisioning and defense in depth | SQL Server isolation tests including raw SQL and pooled connections |
| Membership-scoped JWT | Explicit active company; multi-company users | Membership/version checks and reliable revocation |
| Immutable financial ledger | Traceable double-entry reporting | Period close, reversals and concurrency tests |
| Durable outbox | Commit-safe notifications/integrations | Retry, deduplication, dead-letter monitoring |
| Configurable rules | Jurisdiction-neutral payroll and tax | Rule versioning and customer configuration validation |

Approval sought: the proposed boundaries, tenant model, company-currency baseline, costing method, auth model and staged delivery. No production capacity, statutory compliance or availability target is claimed without validation.
