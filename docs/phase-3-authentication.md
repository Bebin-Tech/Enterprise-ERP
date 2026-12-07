# Phase 3 implemented authentication and isolation

This document supersedes Phase 1 authentication proposals where explicitly noted. Business modules and production Azure deployment are not included in Phase 3.

## Security boundaries

The monolith uses one SQL Server database with two scoped EF contexts and migration streams. `ControlDbContext` owns global Identity accounts, company lifecycle, the authentication membership graph, sessions, security events and encrypted email jobs. `EnterpriseDbContext` owns technical system metadata and RLS-protected tenant records. This replaces the initial single-DbContext proposal to give Identity/control traffic and tenant traffic separate least-privileged SQL principals.

The control membership graph is global authentication metadata, rather than a tenant business table: login/selection can enumerate only the authenticated user's memberships; company administration filters membership queries by the server-validated active company; only a platform-audience token can list company lifecycle metadata. No endpoint returns password hashes, security stamps, refresh hashes, authenticator database fields or protected outbox payloads. Private organization/employee/financial records must be added under the tenant boundary in their later phases.

`bebin_control` has scoped DML over required Identity/lifecycle/session/job tables, INSERT-only security events and reference-data reads. It cannot SELECT tenant tables. `bebin_app` can SELECT system metadata, SELECT/INSERT tenant security tables, DELETE only role assignments and EXECUTE the narrowly scoped authorization-version procedure. It cannot SELECT global Identity tables, alter policies, perform DDL or mutate audit/outbox/idempotency history. Both are runtime logins, distinct from the local migration administrator.

For every company JWT request, signature/algorithm/issuer/audience/expiry, account state, confirmation, session-family revocation/stamp/expiry, membership ownership/status/authorization version and company status are checked against SQL. Only after validation does the server initialize an immutable TenantContext. Client CompanyId headers/body fields are never used to establish it. JSON rejects unmapped fields, null required properties and oversized/deep payloads.

## Identity and session lifecycle

- ASP.NET Core Identity hashes passwords, applies password requirements, tracks failed access and lockout, protects confirmation/reset tokens, and verifies authenticator/recovery codes. The implementation uses supported Identity mechanisms, not a custom password hash. See [Microsoft Identity documentation](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity?view=aspnetcore-11.0).
- Company registration is one control transaction containing account, pending company, CompanyAdmin membership, encrypted verification-email job and security event. Duplicate accounts receive the same registration acknowledgement. Password policy is validated before the duplicate-account path. Unverified users cannot sign in.
- Email verification does not activate the company. The platform operator must separately activate it with a reason and matching database rowversion. Activation checks that a verified, enabled CompanyAdmin exists. Suspension revokes company session families within the same transaction.
- A one-time operator bootstrap creates a new confirmed SuperAdmin account from supplied credentials and refuses to overwrite accounts or create a second bootstrap administrator. No default account/password is seeded.
- Access tokens are RSA-3072/RS256 JWTs with a five-minute lifetime and 15-second validation skew. Claims contain user, session-family, audience, token ID, stamp hash and, for company tokens, membership/company/version. Audience values are `bebin-selection`, `bebin-company`, and `bebin-platform`.
- Multi-company login produces a selection audience; a single eligible company can be selected immediately. Switching verifies ownership of the target membership, revokes the old family and issues a new company session. A platform role never creates a company membership implicitly.
- Refresh secrets are random opaque values; only SHA-256 hashes are stored. A serializable SQL transaction and update lock consume the previous record and create its successor. Reuse revokes the entire family, including currently issued access tokens. The idle limit is seven days, with an absolute 30-day family limit. A lost rotation response can require signing in again; replay protection is not relaxed to conceal it.
- Browser access tokens remain in module memory. Refresh cookies are host-only `__Host-bebin-refresh`, Secure, HttpOnly, SameSite=Strict, Path=/; there is no localStorage/sessionStorage substitute. Startup renews through the cookie. Web Locks serialize cross-tab refresh, BroadcastChannel clears other tabs on sign-in/company-switch/logout, and TanStack Query data is cleared at identity changes.
- Logout revokes the current family, including through the refresh cookie when the access token has expired, and clears the cookie. Logout-all and password reset revoke all user families. Role assignments/removals update membership authorization version atomically with the grant; old access tokens fail immediately. Membership disable and company suspension also stop subsequent requests.
- Password reset and email verification use Identity purpose-bound one-hour tokens. Verification links cannot change state via GET; the user submits the confirmation form. Resend-verification is available with generic acknowledgement and a per-account cooldown. Reset/recovery/verification/invitation tokens are single-use in effect through stamp/confirmation/accepted-state changes.

## HTTPS, CSRF and request controls

All `/api/v1/auth` routes require HTTPS. Local Vite uses the generated development certificate on 5173; the container gateway terminates TLS on 8443. The API honors forwarded scheme/client IP only from loopback or its explicitly discovered local Docker subnet; the gateway overwrites client-supplied forwarded fields. Production must configure the actual trusted ingress addresses; do not enable trust-all forwarded headers.

Cookie-sensitive POST/DELETE flows validate an exact HTTPS Origin allowlist plus ASP.NET antiforgery header/cookie pairing (`X-CSRF-TOKEN`, `__Host-bebin-csrf`). The CSRF request token is obtained from `/auth/csrf`; the refresh token remains HttpOnly. Company/platform mutations use the same guard. Bearer-only reads never fall back to cookie authentication. See [Microsoft antiforgery documentation](https://learn.microsoft.com/en-us/aspnet/core/security/anti-request-forgery?view=aspnetcore-11.0).

Defaults are 20 authentication commands/minute/IP and 60 public status/CSRF requests/minute/IP, bounded queues disabled and Retry-After on rejection. Validated `RateLimiting:AuthPermitLimit` / `PublicPermitLimit` configuration permits values 1..1000. Workflow fixtures explicitly use larger isolated budgets because TestServer requests share an IP; separate tests exercise the default budgets. Distributed gateway limits and load sizing remain Phase 7.

## Tenant data enforcement

All six current tenant tables—Roles, RolePermissions, UserRoles, AuditLogs, OutboxMessages and IdempotencyRecords—have CompanyId, composite company/ID keys and company/actor membership foreign keys. Role permissions/assignments reference roles through composite tenant FKs. Assignment membership and permission-catalog FKs prevent dangling or cross-company links.

EF global filters fail closed without a company, SaveChanges guards derive tenant/actor values and reject ownership mutation, and connection interceptors set SESSION_CONTEXT before each open and clear it before close. SQL RLS has filter and INSERT/UPDATE block predicates on every tenant table, including raw SQL and IgnoreQueryFilters access. SQL isolation does not protect against a compromised SQL credential that can set arbitrary session context: credential protection, parameterization and resource policies remain mandatory. See [SQL Server RLS documentation](https://learn.microsoft.com/en-us/sql/relational-databases/security/row-level-security?view=sql-server-ver17).

The only extra posting-style procedure is `control.BumpAuthorizationVersion`: it updates exactly the membership in the current SQL company context, runs under controlled ownership and is called in the same tenant transaction as assignment/removal. This narrowly justified procedure preserves atomicity across the two runtime principals; it is not a tenant-data bypass.

Roles and permission codes are explicit reference policy. Ten company templates plus the separate global SuperAdmin implement the eleven requested roles. Company/Self grants are active; assigned-branch/department templates do not authorize Company endpoints. Actual branch/department resource scoping is deliberately denied until Phase 4 adds trusted assignments and resources. No wildcard grant is evaluated.

Custom grants cannot exceed the actor's effective authority. A CompanyAdmin has explicit delegated authority to invite another verified account into one of the ten approved company templates, including a separate finance checker; this does not grant the admin financial posting rights and never permits SuperAdmin invitation. Arbitrary custom permission escalation remains denied. Maker/checker business rules are enforced when the corresponding Phase 5 workflows exist.

## Implemented endpoint inventory

All paths below start `/api/v1`. Commands require the appropriate CSRF/Origin checks; protected endpoints also require bearer/session/resource authorization.

| Area | Endpoints |
| --- | --- |
| Public/session lifecycle | GET `/auth/csrf`; POST `/auth/register-company`, `/auth/verify-email`, `/auth/resend-verification`, `/auth/login`, `/auth/refresh`, `/auth/forgot-password`, `/auth/reset-password`, `/auth/accept-invitation`, `/auth/logout` |
| Current account | GET `/auth/me`, `/auth/memberships`, `/auth/sessions`; POST `/auth/select-company`, `/auth/logout-all`; DELETE `/auth/sessions/{id}` |
| MFA | POST `/auth/mfa/setup`, `/auth/mfa/confirm`, `/auth/mfa/recovery-codes`; password reauthentication and valid TOTP where applicable |
| Tenant security | GET `/company`, `/permissions`, `/role-templates`, `/roles`, `/roles/{id}`, `/users`, `/role-grants`, `/audit-events`; POST `/roles`, `/role-grants`, `/users/{id}/disable`, `/auth/invitations`; DELETE `/role-grants/{id}` |
| Platform lifecycle | GET `/platform/companies`; POST `/platform/companies/{id}/activate` or `/suspend` with reason and rowversion |
| Existing infrastructure | GET `/system/status`, `/health/live`, `/health/ready` (health paths have no `/api/v1` prefix); development-only OpenAPI/Swagger |

`POST /roles` requires an Idempotency-Key. Same actor/company/key and payload return the prior result; changed payload conflicts. A unique source record handles concurrent retries. Role creation, grants, audit and durable event insertion commit together. Scoped lists are bounded to 100 in this foundation; general paging/filter UI and mutable organization resources arrive in Phase 4. Platform state changes currently use the explicit body `version`; full resource ETag/PATCH contracts remain future endpoints.

## Email and local operation

Mailpit 1.34.1 is bound to local SMTP 11025 and inbox UI 18025, without relay configuration. The API queues Data-Protection-encrypted recipient/link payloads, then a leased dispatcher sends real SMTP after commit. Retry/backoff is capped at eight attempts; inspect failed jobs/logs and resend after restoring delivery. Delivery is at least once; duplicate emails remain possible after an acknowledgement failure. No plaintext verification/reset token is returned by the application API or stored in its logs. Mailbox link tokens use fragments, which are removed from browser history after the page reads them.

Private signing material, the PFX password, SQL passwords and Data Protection files are generated locally under ignored `.env`/`.cache`. Data Protection keys are certificate-encrypted and shared across local app hosts. The local certificate is self-signed and not installed into the system trust store. Production needs real TLS, protected service identities/secret storage, appropriate key/certificate rotation, an SMTP provider, a sender address and operational retention/monitoring. MFA enrollment is available; organization-wide mandatory-MFA policies are not yet implemented.

Use the README bootstrap and startup commands. Tests use disposable SQL databases and an operator supplied only to the isolated browser fixture; they do not seed a default administrator into the development application. If a browser run is interrupted, `Cleanup-E2E.ps1` validates the generated database prefix before removing only that test database. Never delete development volumes to reset authentication.
