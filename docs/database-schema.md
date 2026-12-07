# Relational database design

The full ERP schema below remains a logical design. Phase 2 introduced technical `system` metadata. Phase 3 implements Identity/control metadata and six RLS-protected tenant security tables, described in [implemented authentication](phase-3-authentication.md). Employee/payroll/inventory/financial tables remain planned. Physical constraints are encoded in reviewed EF migrations; the implemented control-plane authentication graph supersedes the original tenant classification of membership/Identity metadata below.

## Common types, ownership and constraints

- Unless specified otherwise, every table has `Id uniqueidentifier` PK, `CreatedAt datetime2(7)` UTC, nullable `UpdatedAt datetime2(7)` UTC, `CreatedByUserId uniqueidentifier` (nullable only for system/bootstrap), nullable `UpdatedByUserId`, and `Version rowversion` for optimistic concurrency. System actions record an actor/service identifier in the audit event. Use sequentially generated GUIDs where suitable and measure index fragmentation.
- `T` below means a tenant-owned table with required `CompanyId` FK -> Companies, alternate unique key `(CompanyId, Id)`, and tenant RLS. All tenant-to-tenant FKs include `(CompanyId, ReferencedId)`, including child lines, join tables, user references and attachments. A valid GUID from another company can never satisfy that relationship. Global user references in tenant rows additionally reference `(CompanyId, UserId)` in CompanyMemberships.
- `G` means global/platform storage, inaccessible through normal tenant DbContext query surfaces. Global entities have no CompanyId except an explicit company lifecycle relation. Identity secrets are not serializable API entities.
- Money totals use `decimal(19,4)`; quantities, rates, prices and exchange rates use `decimal(19,6)` or `decimal(19,8)` for exchange. Never use float/double. Explicit currency minor-unit rounding applies when finalizing documents. String lengths, decimal bounds and server-calculated overflow protection are migration requirements.
- Business dates use `date`, time instants use UTC `datetime2(7)`, calendar/shift time uses a stored timezone identifier and local schedule. Currency uses ISO code `char(3)`; country codes are reference data, not implicit tax rules.
- Master data marked `SD` has `IsDeleted bit`, `DeletedAt`, `DeletedByUserId`; unique business keys are filtered to active rows when reuse is safe. Memberships/users are disabled, historical HR assignments end-dated. Ledger, posted payroll, stock movements, audit events and approved documents are retained and reversed/cancelled, never soft-deleted.
- Delete behavior is RESTRICT/NO ACTION across business aggregates. Cascade delete is allowed only for unposted draft children in a controlled operation. Closed-company retention/anonymization is a governed administrative job, not a cascade.
- Tenant business codes/document numbers have unique `(CompanyId, Code/Number)` indexes. Child lines have unique `(CompanyId, ParentId, LineNumber)`. Every FK has a suitable supporting index. The following tables show additional unique keys and checks.

## Platform and Identity

| Table / scope | Main fields and relationships | Additional invariants |
| --- | --- | --- |
| Companies G | LegalName, Slug, Status, FunctionalCurrency, TimeZone, FiscalYearStartMonth, RegistrationNumber | Unique Slug; PendingVerification/Active/Suspended/Closed; month 1..12 |
| SubscriptionPlans G | Code, Name, VersionNumber, LimitsJson, Price, Currency, BillingInterval, IsAvailable | Unique Code + VersionNumber; price >= 0; typed validated limits |
| Subscriptions G | CompanyId -> Companies, PlanId -> plans, StartsAt, EndsAt, Status, ProviderReference | No overlapping active subscriptions per company; transaction/lock enforced |
| GlobalSettings G | Key, Value, ValueType | Unique Key; secrets referenced by vault ID only |
| AspNetUsers G | Identity standard GUID user PK, email, normalized email, password hash, security stamp, lockout, MFA fields | Unique normalized email for login; Identity hash only |
| AspNetUserClaims / Logins / Tokens G | Standard Identity mappings and composite keys; FK UserId | Provider secrets protected; not company authorization grants |
| AspNetRoles G | Identity platform roles, including SuperAdmin | Global roles grant platform permissions only |
| AspNetUserRoles / RoleClaims G | Standard Identity platform role joins | No company role placed into global user-role grants |
| CompanyMemberships T | UserId -> users, Status, AuthorizationVersion, JoinedAt, EndedAt | Unique CompanyId + UserId; active membership required |
| Roles T | Code, Name, IsSystem, SD | Unique active company Code; includes the ten company role templates |
| Permissions G | Code, Module, Description, AllowedScopes | Unique Code; centrally controlled catalog |
| RolePermissions T | RoleId -> Roles, PermissionId -> Permissions, Scope | Unique company + role + permission + scope |
| UserRoles T | MembershipId -> memberships, RoleId -> roles, ScopeType, BranchId?, DepartmentId? | Scope reference must match ScopeType; no null-ambiguous duplicate grants |
| MembershipBranchScopes T | MembershipId, BranchId | Unique membership/branch; explicit cross-branch assignments |
| MembershipDepartmentScopes T | MembershipId, DepartmentId | Unique membership/department |
| Invitations T | NormalizedEmail, TokenHash, ExpiresAt, AcceptedAt?, InvitedRoleId? | Unique token hash; single-use; expiry checked |
| RefreshSessions G | UserId, CompanyMembershipId?, CompanyId?, TokenHash, FamilyId, ExpiresAt, UsedAt?, RevokedAt?, ReplacedById?, SecurityStamp, DeviceLabel | Unique TokenHash; company/session binding explicit; atomic rotation/reuse detection |
| LoginEvents G | UserId?, CompanyId?, OccurredAt, Outcome, IpHash/limited IP, CorrelationId | Append-only; limited security access and retention |
| PasswordReset / email verification | Identity token provider, no custom plaintext token table | Purpose-bound short-lived protected tokens |

RefreshSessions may exist without a company only for the membership-selection flow. Where company is present, the composite membership relation must match UserId and CompanyId. Tenant endpoints cannot query this global store. `UserRoles` is the company authorization join requested in the brief; `AspNetUserRoles` is deliberately distinct platform Identity storage.

## Organization and HR

| Table / scope | Main fields and relationships | Additional invariants |
| --- | --- | --- |
| CompanySettings T | Key, ValueType, Value | Unique company/key; validated module configuration |
| Branches T SD | Code, Name, Address, TimeZone?, ManagerEmployeeId? | Manager FK added after Employees; active manager in company |
| Departments T SD | Code, Name, ParentDepartmentId?, ManagerEmployeeId? | No parent cycles; department may span branches |
| Designations T SD | Code, Name, Grade | Unique active Code |
| Employees T SD | MembershipId?, EmployeeNumber, names, WorkEmail, HireDate, ExitDate?, Status | Unique EmployeeNumber; optional unique membership; ExitDate >= HireDate |
| EmployeePrivateDetails T | EmployeeId, BirthDate?, address, encrypted tax/bank identifiers | Unique EmployeeId; separate HR/payroll permission and field encryption |
| EmploymentAssignments T | EmployeeId, BranchId, DepartmentId, DesignationId, ManagerEmployeeId?, EffectiveFrom, EffectiveTo? | Non-overlapping assignment periods per employee, cycle-free management |
| EmploymentHistory T | EmployeeId, EventType, EffectiveDate, Reason, AssignmentId? | Append-only approved history |
| RecruitmentRequisitions T | DepartmentId, BranchId, DesignationId, Openings, Status, HiringManagerId | Openings > 0; approval workflow |
| Candidates T SD | RequisitionId, Name, Email, Status, ConsentAt?, RetainUntil | Restricted candidate data retention |
| Interviews T | CandidateId, InterviewerEmployeeId, StartsAt, EndsAt, Outcome?, Notes | EndsAt > StartsAt; notes access restricted |
| PerformanceCycles T | Name, StartsOn, EndsOn, Status | Valid dates |
| PerformanceReviews T | CycleId, EmployeeId, ReviewerEmployeeId, Rating?, Comments, Status | Unique cycle/employee/reviewer; configurable scale |
| ExitRequests T | EmployeeId, RequestedLastDay, ApprovedLastDay?, Reason, Status | Controlled approval and access revocation |
| ExitChecklistItems T | ExitRequestId, Description, OwnerEmployeeId, CompletedAt? | Financial/assets clearance tracked explicitly |

## Attendance and leave

| Table / scope | Main fields and relationships | Additional invariants |
| --- | --- | --- |
| Shifts T SD | Code, Name, TimeZone, LocalStart, LocalEnd, CrossesMidnight, GraceMinutes, BreakPolicyId? | Explicit overnight interpretation; configured thresholds |
| ShiftAssignments T | EmployeeId, ShiftId, EffectiveFrom, EffectiveTo? | No overlapping assignments unless explicit rota support added |
| AttendancePolicies T | VersionNumber, EffectiveFrom/To, RulesJson | Typed validated break/late/overtime rules; immutable used version |
| AttendanceRecords T | EmployeeId, ShiftId?, WorkDate, CheckInAt, CheckOutAt?, Source, Status, PolicyId | CheckOut > CheckIn; unique filtered open record per employee; multiple intervals allowed |
| AttendanceBreaks T | AttendanceRecordId, StartsAt, EndsAt?, IsPaid | Within attendance interval; no overlaps |
| AttendanceCorrections T | AttendanceRecordId, proposed times, Reason, RequesterId, ApproverId?, Status | Retain original values and decisions |
| OvertimeApprovals T | AttendanceRecordId, ApprovedMinutes, ApproverId, PolicyId | Minutes >= 0; approval bound to recorded interval |
| LeaveTypes T SD | Code, Name, Unit, IsPaid | Unique Code; days or hours explicitly defined |
| LeavePolicies T | LeaveTypeId, VersionNumber, EffectiveFrom/To, RulesJson | Accrual, carryover, proration and eligibility configured |
| EmployeeLeavePolicies T | EmployeeId, LeavePolicyId, EffectiveFrom/To | Non-overlapping per employee/type |
| LeaveRequests T | EmployeeId, LeaveTypeId, StartDate, EndDate, Quantity, Reason, Status, PolicyId | End >= Start; quantity > 0; overlap validated transactionally |
| LeaveRequestSegments T | LeaveRequestId, BusinessDate, StartTime?, EndTime?, Quantity | Calendar-aware partial-day/hour segments |
| LeaveDecisions T | LeaveRequestId, StepNumber, ApproverEmployeeId, Decision, Reason?, DecidedAt | Unique request/step; rejection reason required; no self-approval |
| LeaveBalanceEntries T | EmployeeId, LeaveTypeId, LeaveYear, QuantityDelta, Kind, LeaveRequestId?, EffectiveDate | Append-only accrual/reservation/consume/release/adjust ledger; unique source operation |
| HolidayCalendars T SD | Name, TimeZone | Branch calendar assignment explicit |
| Holidays T | CalendarId, Date, Name, IsPartialDay, Duration? | Unique calendar/date/name |
| BranchHolidayCalendars T | BranchId, CalendarId, EffectiveFrom/To | Effective mapping; no ambiguous overlap |

Leave availability is derived from ledger entries, including pending reservations where policy requires them. A balance summary may be maintained with a rowversion/lock for concurrency, but it is not an independent editable source of truth.

## Payroll

| Table / scope | Main fields and relationships | Additional invariants |
| --- | --- | --- |
| PayGroups T SD | Code, Frequency, CalendarConfiguration | Unique Code |
| SalaryComponents T SD | Code, Name, EarningOrDeduction, TaxTreatmentCode, LedgerAccountId | Configured basic/allowance/deduction; no fixed statutory rates |
| PayrollRuleSets T | Code, VersionNumber, EffectiveFrom/To, Currency, RoundingMode, RulesJson | Validated bounded expression DSL; never execute arbitrary user code |
| SalaryStructures T | Name, VersionNumber, EffectiveFrom/To, RuleSetId | Used versions immutable |
| SalaryStructureComponents T | StructureId, ComponentId, Amount?, FormulaCode?, CalculationOrder | Exactly amount or approved formula; acyclic dependencies |
| EmployeeSalaryAssignments T | EmployeeId, StructureId, PayGroupId, EffectiveFrom/To | No overlapping active salary assignments |
| PayrollRuns T | PayGroupId, PeriodStart/End, RunType, AdjustmentOfRunId?, Status, RuleSetId, ApprovedBy?, JournalEntryId? | Unique regular company/group/period; adjustment sequence explicit |
| PayrollRecords T | RunId, EmployeeId, Gross, Deductions, Net, Currency, InputSnapshotJson | Unique run/employee; calculated totals reconciled |
| PayrollRecordLines T | PayrollRecordId, ComponentId, Quantity, Rate, Amount, RuleVersion | Signed treatment explicit; totals reconciled |
| PayrollInputSnapshots T | PayrollRecordId, AttendanceRecordId?, LeaveRequestId?, InputType, Value | Frozen provenance for calculation |
| Payslips T | PayrollRecordId, FileId?, DocumentVersion, GeneratedAt | Unique record/version; employee-only or payroll privileged access |

## Inventory

| Table / scope | Main fields and relationships | Additional invariants |
| --- | --- | --- |
| Categories T SD | Code, Name, ParentCategoryId? | No cycles |
| Units T SD | Code, Name, Precision | Unique Code |
| Products T SD | SKU, Name, CategoryId, BaseUnitId, ProductType, ReorderLevel, InventoryAccountId?, CostAccountId?, RevenueAccountId? | Unique SKU; quantity thresholds >= 0 |
| ProductUnitConversions T | ProductId, FromUnitId, ToBaseFactor | Unique product/unit; factor > 0 |
| Warehouses T SD | Code, Name, BranchId | Unique Code |
| StockBalances T | ProductId, WarehouseId, OnHand, Reserved, AverageUnitCost | Unique product/warehouse; OnHand >= Reserved >= 0; concurrency lock |
| StockReservations T | ProductId, WarehouseId, SalesOrderLineId, Quantity, ExpiresAt?, Status | Atomic reservation; cannot exceed availability |
| StockTransfers T | Number, SourceWarehouseId, DestinationWarehouseId, Status, PostedAt? | Source != destination; one atomic posting |
| StockTransferLines T | TransferId, ProductId, Quantity, UnitCost | Quantity > 0; same valuation on both legs |
| StockAdjustments T | Number, WarehouseId, Reason, Status, ApprovedBy?, JournalEntryId? | Approval before posting |
| StockAdjustmentLines T | AdjustmentId, ProductId, QuantityDelta, ValuationAmount | Delta != 0; reasoned valuation |
| StockTransactions T | ProductId, WarehouseId, QuantityDelta, UnitCost, ValueDelta, OccurredAt, TransferLineId?, ReceiptLineId?, ShipmentLineId?, AdjustmentLineId?, ReturnLineId? | Append-only; exactly one source; unique source/leg; prohibit negative stock |
| InventoryPeriodCloses T | PeriodId, ClosedAt, ClosedBy | Unique period; controls backdating and recalculation |

Stock balances are a transactional projection of movements. Reconciliation verifies quantity/value against the ledger. Product/warehouse rows are locked in deterministic order for stock issue, receipt and transfer to avoid overselling and reduce deadlocks.

## Purchasing and sales

| Table / scope | Main fields and relationships | Additional invariants |
| --- | --- | --- |
| Suppliers T SD | Code, LegalName, TaxId?, PaymentTermsId, PayableAccountId, Currency | Unique Code; sensitive bank details separate/encrypted |
| Customers T SD | Code, LegalName, TaxId?, PaymentTermsId, ReceivableAccountId, CreditLimit, Currency | Unique Code; credit limit >= 0 |
| PartyContacts T SD | SupplierId? or CustomerId?, Name, Email, Phone, Address | Exactly one party; tenant FKs |
| PaymentTerms T SD | Code, DueDays, RulesJson? | DueDays >= 0 |
| PurchaseRequests T | Number, BranchId, RequestedByEmployeeId, Status | Approval history |
| PurchaseRequestLines T | RequestId, ProductId, Quantity, RequiredBy | Quantity > 0 |
| PurchaseOrders T | Number, SupplierId, BranchId, Status, Currency, ExchangeRate, OrderDate, Totals | Server-calculated totals; unique number |
| PurchaseOrderLines T | OrderId, RequestLineId?, ProductId, UnitId, Quantity, UnitPrice, Discount, TaxCodeId?, TaxSnapshot | Quantity > 0; price >= 0; bounded discounts |
| GoodsReceipts T | Number, PurchaseOrderId, WarehouseId, ReceivedAt, Status | Approved order required |
| GoodsReceiptLines T | ReceiptId, PurchaseOrderLineId, QuantityAccepted, QuantityRejected, UnitCost | Accepted + rejected within configured tolerance |
| SupplierInvoices T | Number, SupplierInvoiceNumber, SupplierId, InvoiceDate, DueDate, Currency, ExchangeRate, Status, JournalEntryId?, Totals | Unique company/supplier/external number; posted AP |
| SupplierInvoiceLines T | InvoiceId, PurchaseOrderLineId?, ReceiptLineId?, ProductId?, AccountId?, Quantity, UnitPrice, TaxSnapshot, Totals | Match source or approved non-stock expense account |
| PurchaseReturns T | Number, SupplierId, WarehouseId, Status, SupplierCreditNoteId? | Links original receipt |
| PurchaseReturnLines T | ReturnId, ReceiptLineId, Quantity, Cost | Cumulative returned quantity <= received |
| SupplierCreditNotes T | Number, SupplierId, OriginalInvoiceId, JournalEntryId?, Status, Totals | Posted reversal/credit; no destructive invoice edit |
| SupplierCreditNoteLines T | CreditNoteId, OriginalInvoiceLineId, Quantity, Amount, TaxSnapshot | Credit bounded by remaining original amount/quantity |
| Quotations T | Number, CustomerId, ValidUntil, Currency, ExchangeRate, Status, Totals | Versioned acceptance |
| QuotationLines T | QuotationId, ProductId, UnitId, Quantity, UnitPrice, Discount, TaxSnapshot | Server totals |
| SalesOrders T | Number, CustomerId, BranchId, QuotationId?, OrderDate, Currency, ExchangeRate, Status, Totals | Credit/approval policy before confirmation |
| SalesOrderLines T | OrderId, QuotationLineId?, ProductId, UnitId, Quantity, UnitPrice, Discount, TaxSnapshot | Quantity > 0; partial fulfillment tracked |
| Shipments T | Number, SalesOrderId, WarehouseId, ShippedAt, Status | Only confirmed available stock |
| ShipmentLines T | ShipmentId, SalesOrderLineId, Quantity, UnitCost | Cumulative shipped <= order/tolerance |
| Invoices T | Number, CustomerId, SalesOrderId?, BranchId, InvoiceDate, DueDate, Currency, ExchangeRate, Status, JournalEntryId?, Totals | Customer-facing sales invoice; posted AR |
| InvoiceLines T | InvoiceId, SalesOrderLineId?, ShipmentLineId?, ProductId?, AccountId?, Quantity, UnitPrice, Discount, TaxSnapshot, Totals | Idempotent fulfillment billing; approved service lines allowed |
| SalesReturns T | Number, CustomerId, WarehouseId, Status, CreditNoteId? | Original shipment reference and disposition |
| SalesReturnLines T | ReturnId, ShipmentLineId, Quantity, Disposition, OriginalUnitCost | Cumulative returns <= shipped; restock only after acceptance |
| CreditNotes T | Number, CustomerId, OriginalInvoiceId, JournalEntryId?, Status, Totals | Linked financial credit |
| CreditNoteLines T | CreditNoteId, OriginalInvoiceLineId, Quantity, Amount, TaxSnapshot | Credit bounded by original remaining quantity/value |
| DocumentApprovals T | DocumentId -> BusinessDocuments, Step, ApproverEmployeeId, Decision, Reason, DecidedAt | Unique step/decision; configured authority; no self-approval |
| BusinessDocuments T | DocumentType, Number, BranchId?, Status | Common registry; unique type/number; typed document table PK/FK to registry |

Document tables use the registry Id as their PK (not an extra unrelated Id). Concrete document ownership, line FKs and typed transitions remain enforced. Registry type consistency requires EF validation plus database constraint/trigger where a normal FK cannot express subtype restrictions. Avoid dangling polymorphic GUIDs for financial sources.

The registry includes journals, payroll runs, expenses, income, stock adjustments/transfers and commercial documents that participate in approvals/posting. Their registry ID and CompanyId are the typed document key. DocumentApprovals retains journal/payroll review and approval decisions as well as commercial decisions. Add `ApprovalPolicies T` (DocumentType, VersionNumber, EffectiveFrom/To, Currency, IsActive) and `ApprovalPolicySteps T` (PolicyId, StepNumber, RequiredPermissionId, MinimumAmount, MaximumAmount?, ScopeType, ExcludeCreator) with unique policy/step. Each submitted document snapshots ApprovalPolicyId/version. Final posting verifies an eligible decision set, not a client-supplied ApprovedBy field. LeaveDecisions remains leave-specific. Policies cannot retroactively change an approval already used for posting.

`Totals` denotes explicit `Subtotal`, `DiscountTotal`, `TaxTotal`, `GrandTotal` decimal columns, not a JSON amount blob. `TaxSnapshot` denotes child tax breakdown rows (`PurchaseOrderLineTaxes`, `SupplierInvoiceLineTaxes`, `QuotationLineTaxes`, `SalesOrderLineTaxes`, `InvoiceLineTaxes`, `SupplierCreditNoteLineTaxes`, `CreditNoteLineTaxes`) with parent line FK, TaxRateVersionId, taxable base, rate, amount, inclusion and rounding snapshot; unique parent/tax component. Orders and invoices retain historical commercial/tax values even when configuration changes.

## Finance and accounting

| Table / scope | Main fields and relationships | Additional invariants |
| --- | --- | --- |
| FiscalYears T | Name, StartsOn, EndsOn, Status | No overlaps; end >= start |
| FiscalPeriods T | FiscalYearId, Number, StartsOn, EndsOn, Status | Unique year/number; no overlaps; period-close lock |
| Accounts T SD | Code, Name, Type, ParentAccountId?, IsPosting, NormalBalance, Currency? | Unique active Code; no cycles; type Asset/Liability/Equity/Revenue/Expense |
| TaxCodes T SD | Code, Name, Jurisdiction, InputAccountId?, OutputAccountId? | Configured jurisdiction; no fixed rates |
| TaxRateVersions T | TaxCodeId, ComponentCode, Rate, EffectiveFrom/To, CalculationMode, RoundingMode | Non-overlapping per code/component; bounded rate |
| JournalEntries T | Number, PeriodId, EntryDate, Status, SourceDocumentId?, ReversalOfId?, PostedAt?, PostedBy? | Unique source posting kind; Draft/Posted/Reversed; immutable posted content |
| JournalEntryLines T | JournalEntryId, LineNumber, AccountId, BranchId?, DepartmentId?, Debit, Credit, TransactionCurrency?, TransactionAmount?, ExchangeRate?, Description | Exactly one of Debit/Credit > 0 and other zero; total debit = credit on posting |
| PostingBatches T | SourceDocumentId, PostingKind, JournalEntryId, IdempotencyKey | Unique source/kind and company/idempotency key |
| Payments T | Number, Direction, SupplierId? or CustomerId? or EmployeeId?, BankAccountId, PaidAt, Amount, Currency, ExchangeRate, Status, JournalEntryId? | Amount > 0; valid party/direction combination |
| PaymentAllocations T | PaymentId, InvoiceId?, SupplierInvoiceId?, PayrollRecordId?, CreditNoteId?, SupplierCreditNoteId?, Amount | Exactly one target; party/currency match; atomic over-allocation prevention |
| Expenses T | Number, EmployeeId?, SupplierId?, AccountId, BranchId?, IncurredOn, Amount, TaxCodeId?, Status, JournalEntryId? | Approval + proof attachment; posted expense not edited |
| IncomeRecords T | Number, CustomerId?, AccountId, BranchId?, EarnedOn, Amount, Status, JournalEntryId? | Explicit non-sales income source |
| BankAccounts T SD | Code, LedgerAccountId, Currency, EncryptedAccountNumber | Unique Code/account; ledger type validation |
| BankStatements T | BankAccountId, PeriodStart/End, OpeningBalance, ClosingBalance, ImportHash | Duplicate import prevention |
| BankStatementLines T | StatementId, ExternalReference, BookedOn, SignedAmount, Description | Unique stable import row identity |
| BankReconciliations T | BankAccountId, StatementId, Status, FinalizedAt?, ApprovedBy? | Closing balance reconciliation check |
| BankReconciliationMatches T | ReconciliationId, StatementLineId, JournalEntryLineId, MatchedAmount | Unique matching allocation; amounts conserved; no reuse beyond remainder |
| DocumentSequences T | DocumentType, FiscalYearId?, BranchId?, NextValue | Concurrency-safe allocation; posted numbers never reused |

General ledger, AR/AP aging, profit/loss, balance sheet, trial balance and cash-flow statements are queries/projections over posted accounting sources, not independently editable totals. Opening balances are approved balanced journals. Cash-flow mappings are company-configured account/report mappings (`FinancialReportMappings T`: report, section, account, classification). Reconciliation difference is explained through an approved journal, never a balance overwrite.

Posting locks the journal and period in one transaction, validates lines and persists balanced immutable content. SQL permissions restrict runtime writes to approved posting paths; a database posting procedure/trigger is justified here for cross-row balance and post-immutability enforcement because a CHECK constraint cannot sum child rows. EF migrations own this narrowly scoped SQL. Integration tests must attempt direct invalid writes under the runtime SQL principal.

## Tasks, notifications, files and reliability

| Table / scope | Main fields and relationships | Additional invariants |
| --- | --- | --- |
| WorkTasks T SD | Number, Title, Description, BranchId?, DepartmentId?, CreatedByEmployeeId?, Priority, DueAt?, Status | Allowed state transitions; Tasks name avoided for C# ambiguity |
| TaskAssignees T | TaskId, EmployeeId | Unique task/employee |
| TaskComments T | TaskId, AuthorMembershipId, Body, EditedAt? | Authorization on parent task |
| TaskHistory T | TaskId, ActorMembershipId, EventType, Before/After safe values, OccurredAt | Append-only |
| Notifications T | Type, Title, Body, ResourceType?, ResourceId?, OccurredAt | Resource link reauthorized on open; no sensitive payroll details in push |
| NotificationRecipients T | NotificationId, MembershipId, ReadAt?, DeliveredAt? | Unique notification/recipient; read state per recipient |
| NotificationPreferences T | MembershipId, Type, InAppEnabled, EmailEnabled | Unique recipient/type; mandatory security notices respected |
| FileObjects T | StorageKey, OriginalName, ContentType, SizeBytes, Sha256, ScanStatus, RetainUntil? | Unique storage key; quarantined until clean |
| CompanyDocuments T | FileId, DocumentCategory, ExpiresOn? | Company resource permission |
| EmployeeDocuments T | EmployeeId, FileId, DocumentCategory, ExpiresOn? | Restricted employee document permission |
| CandidateDocuments T | CandidateId, FileId, DocumentCategory | Candidate access policy |
| TaskAttachments T | TaskId, FileId | Task authorization; unique pair |
| BusinessDocumentAttachments T | BusinessDocumentId, FileId | Parent document policy |
| AuditLogs T | ActorUserId?, ActorMembershipId?, Action, EntityType, EntityId, RedactedChangesJson, OccurredAt, CorrelationId | Append-only; hashes/secrets/document content excluded |
| PlatformAuditLogs G | ActorUserId?, CompanyId?, Action, RedactedDetails, OccurredAt, CorrelationId | Separate platform visibility and retention |
| SecurityEvents G | UserId?, CompanyId?, Type, Severity, OccurredAt, CorrelationId | Central monitoring; strict access |
| OutboxMessages T | EventType, SchemaVersion, Payload, OccurredAt, AvailableAt, ProcessedAt?, AttemptCount, LockUntil?, ErrorCode? | Atomic with source; claim/lease; no passwords/raw tokens |
| InboxMessages T | Consumer, MessageId, ProcessedAt | Unique company/consumer/message for deduplication |
| IdempotencyRecords T | ActorMembershipId, Route, KeyHash, RequestHash, ResponseReference, Status, ExpiresAt | Unique company/actor/route/key; payload mismatch rejected |
| ReportExports T | RequestedByMembershipId, ReportType, ValidatedFiltersJson, Status, FileId?, ExpiresAt, ErrorCode? | Scope revalidated at execution and download |

Framework-owned Hangfire tables use a separate schema and restricted credentials. Every job payload carries trusted tenant/membership context and a stable job key; jobs reauthorize scoped reads. Platform jobs use a distinct execution path, not missing-tenant fallback. Redis is not the authoritative store for any table above.

## Important relationship map

```mermaid
erDiagram
    Companies ||--o{ Branches : contains
    Companies ||--o{ Departments : contains
    Companies ||--o{ CompanyMemberships : authorizes
    AspNetUsers ||--o{ CompanyMemberships : joins
    CompanyMemberships ||--o{ UserRoles : receives
    Roles ||--o{ UserRoles : grants
    Roles ||--o{ RolePermissions : defines
    Permissions ||--o{ RolePermissions : names
    Employees ||--o{ EmploymentAssignments : assigned
    Branches ||--o{ EmploymentAssignments : locates
    Departments ||--o{ EmploymentAssignments : groups
    Employees ||--o{ AttendanceRecords : attends
    Employees ||--o{ LeaveRequests : requests
    PayrollRuns ||--o{ PayrollRecords : contains
    Employees ||--o{ PayrollRecords : paid
    Products ||--o{ StockTransactions : moves
    Warehouses ||--o{ StockTransactions : stores
    Suppliers ||--o{ PurchaseOrders : supplies
    PurchaseOrders ||--o{ GoodsReceipts : receives
    Customers ||--o{ SalesOrders : orders
    SalesOrders ||--o{ Invoices : bills
    JournalEntries ||--|{ JournalEntryLines : balances
    Accounts ||--o{ JournalEntryLines : posts
```

This diagram shows major aggregates; the tables define complete supporting relations. CompanyId is carried through all tenant edges even when omitted in the diagram.

## Index and migration plan

- Common list indexes: `(CompanyId, IsDeleted, Code)`, `(CompanyId, BranchId, CreatedAt, Id)`, and `(CompanyId, Status, CreatedAt, Id)` where actual query plans justify them. Avoid indexing every low-selectivity column independently.
- Attendance `(CompanyId, EmployeeId, WorkDate)` and open-interval unique filtered index. Leave `(CompanyId, EmployeeId, StartDate, EndDate, Status)`. Journal lines `(CompanyId, AccountId, JournalEntryId)` plus journals `(CompanyId, Status, EntryDate, Id)`; reporting plans may justify covering indexes.
- Inventory unique balance `(CompanyId, WarehouseId, ProductId)`; movement `(CompanyId, ProductId, WarehouseId, OccurredAt, Id)`. Notifications `(CompanyId, MembershipId, ReadAt, Id)` on recipients. Audit `(CompanyId, OccurredAt, Id)`. Outbox `(ProcessedAt, AvailableAt)` with tenant-aware access path.
- Cross-row overlap, balance and hierarchy invariants require locked transactional validation and, where essential, database enforcement; they are not falsely described as ordinary CHECK constraints.
- Migrations follow Identity/Platform -> Organization/HR -> Attendance/Leave -> Payroll -> Inventory/Purchasing -> Sales/Finance -> Reporting/Notifications/Files. Foundational outbox/audit/security tables arrive with auth, not after security-sensitive actions already exist. Each phase adds necessary finance dependencies before any posting workflow is released.
- Apply RLS/filter/block predicates and least-privileged runtime grants as part of the same migration introducing a tenant table. CI inspects schema ownership and tests every tenant table. Production migrations use a separate principal and explicit release job; the API never auto-migrates on startup.
