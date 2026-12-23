# FEMS – Phase 0 Design (approved 2026-12-23)

Source: FEMS BRD v1.0. Decisions: the source of truth is `docs/decisions.md`; section 1 below is a summary and must match it. Items marked **[PROPOSAL]** are my design suggestions, not BRD rules. Items marked **[OPEN]** need your decision.
No code exists yet. Nothing here is implemented until you approve.

---

## 1. Confirmed decisions

| # | Decision |
|---|---|
| 1 | BRD thresholds (500 / 2,000 / 5,000 SAR) seeded as editable defaults. |
| 2 | Advance max amount and settlement deadline: settings, no defaults, overdue restriction off. |
| 3 | Traffic fines: separate category; liability decided case by case. |
| 4 | VAT rate 15% configurable; employee enters VAT-inclusive total; server splits. Missing-invoice exception: Finance Manager only. |
| 5 | Design first; code only after approval. .NET 10 (Q31), SQL Server, Node. |
| 6 | Files in protected server folder behind a storage interface. |
| 7 | ASP.NET Identity local accounts. |
| 8 | Monorepo `/backend` `/frontend` `/docs`. The git repository already exists. |
| 9 | English + Arabic from day one, RTL-ready, English default. |
| 10 | Roles, permissions, workflows admin-editable from UI. Safety rules locked in code. |
| 11–13 | Accountant does not approve; Management approves high-value only; General Manager and Authorized Executive are seeded roles. |
| 14–15 | Own requests go to the next level up, with a backup approver; approve-and-pay by one user is blocked by default. |
| 16–18 | "No VAT" option; half-up rounding once per request; invoice required for every reimbursement. |
| 19–20 | Resubmission restarts at step 1 only if amount, vehicle or category changed; finance review has its own status. |
| 21–24 | Riyadh time, cookie sessions, odometer optional, language chosen at first login; records kept forever; all five payment methods; Claude checks mobile screens in the browser. |
| 39–40 | Vendor bank details for finance only; conditional Phase 0 sign-off. |
| 31–37 | .NET 10; own local database; peer approval on every PR; password, lockout and 30-minute idle rules; demo per task; invented data only. |
| 25–30 | One approve permission; fines and payment adjustments by Finance Manager only; Finance Manager seeded; 30 initial permissions; approval limits come from routes, not per person; one home screen for approvers. |

---

## 2. Architecture

- **Backend:** ASP.NET Core 10 Web API, layered: `Api` (controllers, DTOs) → `Application` (services, validation, policies) → `Domain` (entities, rules) → `Infrastructure` (EF Core, storage, notifications).
- **Frontend:** React + TypeScript (strict, no `any`) + Ant Design, i18n (en/ar), RTL switch, PWA manifest.
- **Database:** SQL Server, EF Core migrations, code-first.
- **Rules:** thin controllers; business rules only in Application/Domain; every protected endpoint checks a permission **and** a data scope; financial changes in a DB transaction with concurrency tokens (`rowversion`).
- **Integration boundary:** an `IAccountingExport` interface and an outbox table (Phase 8) so Odoo can be added without touching core workflow.

Proposed repo layout:
```
<repo root>
  backend\  src\Fems.Api  Fems.Application  Fems.Domain  Fems.Infrastructure
            tests\Fems.UnitTests  Fems.IntegrationTests
  frontend\ src\ (features/, api/, i18n/, components/)
  docs\
```

---

## 3. Conventions for all tables

- PK: `Id` (bigint identity) internally; human-readable reference (e.g. `REQ-2026-000123`) generated from a sequence table, unique.
- Money: `decimal(18,2)`. Rates: `decimal(9,4)`. No float.
- Every table: `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`, `RowVersion` (concurrency).
- Times stored UTC (`datetime2`); displayed in company time zone (setting, default Asia/Riyadh).
- Master data is **never hard-deleted**: `IsActive` flag. Transactions keep FKs plus a **snapshot** of names/labels needed for history (category name, policy version).
- Financial rows (approved requests, payments, audit, approval history) are append-only; corrections via adjustment records.

---

## 4. Data model

### 4.1 Identity and access

**Users** (ASP.NET Identity `AspNetUsers` extended): `EmployeeId` (FK, unique, nullable for system accounts), `IsActive`, `PreferredLanguage`, lockout/password fields from Identity.

**Roles**: `Id`, `Name` (editable), `Description`, `IsSystemSeeded`, `IsActive`. Admin can add, rename, deactivate. Names carry **no logic**.

**Permissions** (code-defined catalog, read-only table synced at startup): `Key` (e.g. `expense.approve`), `Module`, `Description`.

**RolePermissions**: `RoleId`, `PermissionKey`. Admin edits.

**UserRoleAssignments**: `UserId`, `RoleId`, `ScopeType` (All / Branch / Department / Own), `BranchId?`, `DepartmentId?`, `ValidFrom`, `ValidTo?`, `AssignedBy`. One user may hold many roles, each with its own scope and dates. This is how "admin gives access to accounts" works.

**Authorization check (every endpoint):** user has permission P through an active assignment whose scope covers the target record's branch/department. Frontend only hides UI; the backend decides.

**[PROPOSAL] Permission catalog (initial):**

| Module | Keys |
|---|---|
| Admin | `admin.users.manage`, `admin.roles.manage`, `admin.masters.manage`, `admin.categories.manage`, `admin.workflows.manage`, `admin.settings.manage` |
| Vehicles | `vehicle.view`, `vehicle.manage`, `vehicle.assign` |
| Expense | `expense.create`, `expense.view.own`, `expense.view.scope`, `expense.cancel.own` |
| Approval | `expense.approve`, `expense.approve.exception.invoice` (seed to Finance Manager role) |
| Finance | `finance.queue.view`, `finance.verify`, `finance.payment.prepare`, `finance.payment.record`, `finance.payment.adjust`, `finance.advance.reconcile`, `finance.fine.decide` |
| Receipt | `payment.confirm.own` |
| Reports | `report.view`, `report.export`, `dashboard.management` |
| Maintenance | `maintenance.view`, `maintenance.manage`, `vehicle.documents.manage` |
| Audit | `audit.view` |
| Vendors | `vendor.bank.manage` |

### 4.2 Organization

- **Branches**: `Code` (unique), `Name`, `Address`, `ManagerEmployeeId`, contact, `IsActive`.
- **Departments**: `Code` (unique), `Name`, `BranchId?` (null = company-wide), `ManagerEmployeeId`, `IsActive`.
- **Employees**: `EmployeeNo` (unique), name, `DepartmentId`, `BranchId`, job title, mobile, email, `EmploymentStatus`, `ReportingManagerId`, `WhatsAppOptIn`, `WhatsAppConsentAt`.
- **Vendors**: code, name, type (workshop/supplier/other), VAT number, contact, bank details (restricted), `IsActive`.

### 4.3 Vehicles

- **Vehicles**: `VehicleNo` (generated), `PlateNumber` (unique among non-disposed), brand, model, year, colour, `Vin` (unique filtered, where not null), `VehicleTypeId`, `BranchId`, `DepartmentId`, ownership type, purchase date/price, `Status` (Active, UnderMaintenance, Unavailable, Inactive, Disposed), `LatestOdometer`, `LatestOdometerDate`.
- **VehicleTypes** (configurable lookup).
- **VehicleDocuments**: `VehicleId`, type (Insurance, Istimara, Fahas, Other), provider, reference, `IssueDate`, `ExpiryDate`, `ResponsibleEmployeeId`, `FileId`, `IsCurrent`. Renewal adds a new row; old row kept.
- **VehicleAssignments**: `VehicleId`, `EmployeeId`, `StartDate`, `EndDate?`, `AssignmentType`, `IsPrimary`, `Status` (Active/Ended/Cancelled), `AssignedBy`, `Remarks`.
  - Unique rule: no two rows for the same vehicle+employee with overlapping dates (enforced in service + check query; **[PROPOSAL]** SQL trigger-free approach via serialized transaction).
  - Ending/reassigning sets `EndDate`/`Status`; **rows are never overwritten or deleted**.
  - Authorization test for an expense: exists assignment where `StartDate <= expenseDate <= COALESCE(EndDate, ∞)` and `Status = Active`.

### 4.4 Categories

- **ExpenseCategories**: `ParentId?` (subcategory), `Code`, `Name_en`, `Name_ar`, `Description`, `VatApplicableByDefault`, `DefaultLimit?`, `RequiresSupplier`, `IsFine`, `ExtraApprovalRule?`, `IsActive`, `PolicyVersion` (incremented on change).
- **Snapshot on request:** category name + policy version copied at submission.
- Traffic fine categories have `IsFine = true`, which activates the liability decision step (4.6).

### 4.5 Expense requests

**ExpenseRequests** (header):
- `RequestNo`, `RequestType` (Reimbursement/Advance), `RequesterEmployeeId` (creator), `ActualUserEmployeeId`, `VehicleId`, `CategoryId`, `SubcategoryId?`, `SupplierId?` / free-text supplier
- `ExpenseDate` (reimbursement, not future), `ExpectedDate` (advance), `Odometer?` (optional), `Remarks`
- Amounts: `TotalAmount` (VAT-inclusive, entered), `HasVat` (default from category), `TaxableAmount`, `VatRate`, `VatAmount` (**server-calculated**, half-up to 2 decimals once per request; 0 when `HasVat` is false), `ApprovedAmount?`
- `RequestStatus`, `FinanceReviewStatus`, `PaymentStatus`, `CurrentVersion`, `SubmittedAt`, `ApprovalRouteSnapshotId?`, `PolicySnapshot`
- Flags: `IsInvoiceException`, `InvoiceExceptionReason`, `DuplicateSuspected`, `VehicleAuthException`, `ExceptionReason`
- Fine fields: `FineLiability` (CompanyCost/EmployeeLiability/UnderInvestigation/Undecided), `FineDecidedBy`, `FineDecidedAt`

**ExpenseRequestVersions**: full JSON/column copy of the submitted content for each submission/resubmission (so "preserve previous versions").

**ExpenseAttachments**: `RequestId`, `Kind` (Invoice, Quotation, Support), `FileId`, `InvoiceNumber?`, `InvoiceDate?`, `UploadedBy`.

**StoredFiles**: `Id` (GUID), original name, content type, size, SHA-256, `StoragePath` (opaque), uploader, `ScanStatus`. Downloads only via `GET /files/{id}` after permission and scope checks.

**Duplicate check:** match on supplier + invoice number + invoice date + amount (and file hash). A match sets `DuplicateSuspected` and shows approvers a warning; it never blocks silently.

**Request statuses (stored separately, BRD 10):**
- `RequestStatus`: Draft, Submitted, PendingApproval, CorrectionRequired, Resubmitted, Approved, Rejected, Cancelled. (BRD also lists Under Review, Pending Accountant, Under Finance Review.) Finance stages are stored separately in `FinanceReviewStatus` (PendingAccountant, UnderFinanceReview, Verified), so request status stays about approval only (Q20).
- `PaymentStatus`: NotPrepared, PaymentPrepared, ReadyForCollection, PartiallyPaid, Paid, CollectionConfirmed, PaymentFailed, PaymentDisputed.
- `AdvanceStatus` lives on **AdvanceSettlements** (4.8), not on the request.

### 4.6 Approval engine

**ApprovalWorkflows** (admin-built): `Name`, `RequestType?`, `IsActive`, `Version`, `ValidFrom`. Versioned; editing creates a new version.

**ApprovalWorkflowRules** (which workflow applies; first match by priority): `WorkflowId`, `Priority`, `MinAmount`, `MaxAmount?`, `BranchId?`, `DepartmentId?`, `CategoryId?`, `RequestType?`. Null = any.

**ApprovalWorkflowSteps**: `WorkflowId`, `StepOrder`, `Name`, `ApproverType` (Role / SpecificUser / RequesterManager / DepartmentManager / BranchManager), `RoleId?`, `UserId?`, `ScopeRule` (SameBranch / SameDepartment / Any), `MinAmount?` (step applies only above amount), `IsRequired`.

Seeded default (from Q1): amount ≤500 → Dept Manager; >500–2,000 → + Finance Manager; >2,000–5,000 → + General Manager; >5,000 → + Authorized Executive. Implemented as steps with `MinAmount`, so admin changes numbers without code.

**On submission** the engine resolves actual approvers and writes:
- **ApprovalRouteSnapshots** + **ApprovalSteps** (per request): step order, resolved approver(s), required, state (Waiting/Active/Approved/Skipped/Rejected), workflow id + version. Later config changes do not alter in-flight requests.

**ApprovalHistory** (append-only): `RequestId`, `StepId`, `ActorUserId`, `Action` (Approve, Reject, RequestCorrection, RequestInformation, Resubmit, Cancel, Reapprove), `FromStatus`, `ToStatus`, `Remarks` (mandatory on reject/correction/info), `WorkflowVersion`, `At`.

**Locked system rules (not configurable):**
1. Requester (and actual user) can never approve their own request. Such a step goes to the next level up; the top approver's own request goes to their backup approver (Q14).
   - **[PROPOSAL]** `ApproverBackups`: `UserId`, `BackupUserId`, `ValidFrom`, `ValidTo?`, set by Admin; also used during leave. The backup must pass the same permission, scope and self-approval checks.
2. Approver must hold `expense.approve` with scope covering the request.
3. Steps are sequential; a step cannot be skipped except by admin-defined `MinAmount` logic at routing time.
4. Reject/correction/info require remarks.
5. Change to amount, vehicle or category after approval → re-route and fresh approval.
6. Approval never creates payment; payment requires `Approved` status.
7. Same user cannot approve and pay one request (setting, default on, Q15).
8. Every reimbursement requires an invoice (Q18). A missing-invoice exception requires `expense.approve.exception.invoice`, reason, audit entry.

### 4.7 Payments

- **PaymentTransactions**: `PaymentNo`, `RequestId` or `AdvanceId`, `RecipientType` (Employee/Vendor), `RecipientId`, `Method` (Cash, BankTransfer, DirectVendor, CompanyCard, PettyCash), `Amount`, `PaymentDate`, `Reference`, `PaidByUserId`, `CashCustodian?`, `PettyCashHolder?`, `ProofFileId?`, `Status` (Prepared, ReadyForCollection, Paid, Failed, Disputed, Reversed), `IdempotencyKey` (unique), `Remarks`.
- **PaymentAllocations**: `PaymentId`, `RequestId`, `AllocatedAmount`. Rule: sum of allocations ≤ `ApprovedAmount` unless an authorized adjustment exists.
- **PaymentAcknowledgements**: `PaymentId`, `EmployeeId`, `AmountReceived`, `At`, `Difference`; difference ≠ 0 creates **PaymentExceptions** for accountant review.
- Method rules: bank requires reference + verification; vendor requires vendor + invoice + proof; employee acknowledgement not required for vendor payments; acknowledgement never replaces proof.
- **PaymentAdjustments**: reason, authorized actor, amount delta. Original rows untouched.
- Derived values (approved, paid, outstanding) are computed from allocations, not stored as editable fields.

### 4.8 Advance settlement

**AdvanceSettlements** (own lifecycle):
- `AdvanceRequestId` (unique link), `AdvanceStatus` (Requested, Approved, PendingPayment, Issued, ExpensePending, SettlementSubmitted, UnderReconciliation, BalanceDueFromEmployee, AdditionalReimbursementDue, FullySettled, Overdue), `IssuedAmount`, `ActualExpenseAmount`, `InvoiceTotal`, `UnusedBalance`, `AdditionalPayable`, `ReturnedAmount`, `SettlementDate`, `DueDate` (from setting, if set), `AccountantRemarks`.
- **AdvanceSettlementLines**: actual expense lines linked to attachments/invoices.
- Closing requires `UnusedBalance - ReturnedAmount = 0` and `AdditionalPayable` paid via its own approval + payment. An unexplained balance blocks `FullySettled`.
- Additional reimbursement = a new linked reimbursement request, so it uses the normal approval and payment controls.

### 4.9 Notifications

- **Notifications** (in-app, primary record): user, event, title, link, `IsRead`.
- **NotificationDeliveries**: channel (InApp/Email/WhatsApp), template id, recipient, event, attempt no., provider response, delivery status, next retry.
- Sent from a background queue after the business transaction commits. Failure never rolls back or blocks a workflow. Message text carries no amounts or invoice details; only a secure link.

### 4.10 Maintenance

- **MaintenancePlans**: vehicle, service type, `IntervalDays?`, `IntervalKm?`, `LastDoneDate`, `LastDoneOdometer`, `NextDueDate`, `NextDueOdometer`, responsible user. Intervals configured per plan, never hardcoded.
- **MaintenanceHistory**: vehicle, service type, date, odometer, vendor, cost, invoice file, remarks, `ExpenseRequestId?`.

### 4.11 Settings, audit

- **SystemSettings**: key/value with type, e.g. `Vat.Rate`, `Advance.MaxAmount`, `Advance.SettlementDays`, `Advance.RestrictWhenOverdue`, `Approval.SeparatePayerFromApprover`, `Company.TimeZone`, `Files.MaxSizeMb`. Changes are audited.
- **AuditLogs** (append-only; no UPDATE/DELETE permission for the app DB user): `At`, `UserId`, `Action`, `EntityType`, `EntityId`, `OldValues`, `NewValues`, `IP`, `CorrelationId`. Covers login events, role/permission changes, workflow edits, settings, every financial status change, file downloads, exports, exceptions.

---

## 5. Key flows (state rules)

**Reimbursement:** Draft → Submitted (validate, route snapshot) → PendingApproval (step by step) → Approved → finance review → payment prepared → paid (and employee-acknowledged for cash/employee-directed) → closed when allocations equal approved amount.
**Advance:** same up to Approved → payment issued, employee acknowledges → expense submitted with invoices → settlement reconciliation → returned/additional resolved → FullySettled.
**Correction:** approver returns with instructions → creator edits → Resubmitted → new version; approval restarts at step 1 if amount, vehicle or category changed, otherwise at the returning step (Q19).

---

## 6. Security design

- Identity: password policy, lockout, secure HttpOnly cookie sessions (Q21).
- Rate limiting on login and uploads; CORS locked to the app origin; anti-forgery; security headers; HTTPS only.
- Uploads: allowlist (PDF, JPG, PNG), size cap, content sniffing, random storage names, outside web root, no direct URLs.
- Queries always filtered by the user's scope on the server, including exports.
- Secrets in user-secrets/environment, never in code.
- DB app account has no rights on audit/history tables beyond INSERT/SELECT.

## 7. Indexes (initial)
`ExpenseRequests(RequestStatus, CreatedAt)`, `(VehicleId, ExpenseDate)`, `(RequesterEmployeeId)`, `(BranchId, DepartmentId)`; `VehicleAssignments(VehicleId, EmployeeId, StartDate, EndDate)`; `PaymentTransactions(IdempotencyKey)` unique; `PaymentAllocations(RequestId)`; `ApprovalSteps(ApproverUserId, State)`; duplicate-invoice index on `(SupplierId, InvoiceNumber, InvoiceDate)`; `VehicleDocuments(ExpiryDate)`.

## 8. Phase 1 build plan (after your approval)
1. Solution scaffold, config, logging, error handling, CI-style build script (the git repository already exists).
2. Identity, login, lockout, base permission check + scope filter.
3. Roles / permissions / user-role assignment (admin UI + API).
4. Branches, departments, employees, vendors.
5. Vehicles, vehicle documents, assignments with history.
6. Categories/subcategories, settings, audit log.
7. i18n en/ar + RTL shell, layout, tests for permission/scope/assignment rules.
Each step is demonstrated and tested before the next.

## 9. Open items
None. The earlier items are decided (decisions Q15, Q19–Q22, Q29).
