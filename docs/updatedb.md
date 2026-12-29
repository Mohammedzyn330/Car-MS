# FEMS — Database change log

Every table/column change is logged here so the other developer can see what changed and migrate their database.
Add new entries at the **top** (newest first). One entry per EF Core migration.

## How to apply changes on your machine
```bash
git pull
dotnet ef database update --project backend/src/Fems.Infrastructure --startup-project backend/src/Fems.Api
```
Run it from the project folder. The first time, set your connection string first (`docs/Dev-Environment.md` §3).
The integration tests rebuild `Fems_Test` by themselves.

## Entry template
```
### YYYY-MM-DD · <developer> · <MigrationName>
- **Task:** TASKS.md #<n> — <reason for the change>
- **Apply:** the command above
- **Added tables:**
  - `TableName` — purpose
    - `ColumnName` <type>, <NULL | NOT NULL>, <PK/FK/default/notes>
- **Added / changed columns on existing tables:**
  - `TableName.ColumnName` <type>, <NULL | NOT NULL> — what changed
- **Removed:** (tables/columns, or "none")
```

## Changes
### 2026-12-29 · Mohammed · VehicleFollowsDriver
- **Task:** TASKS.md #1.12 — branch and department of a vehicle follow its main driver (Q65)
- **Apply:** the command above. **It deletes the branch and department stored on vehicles.** A vehicle without a main driver shows "No driver" afterwards; link one on the page "Vehicle drivers"
- **Added tables:** none
- **Added / changed columns on existing tables:**
  - `Companies.MoiNumber` nvarchar(20), NULL, unique when filled — the number at the top of the Tamm files of the company
- **Removed:** `Vehicles.BranchId` and `Vehicles.DepartmentId`, with their foreign keys and indexes

### 2026-12-29 · Mohammed · AddEmployeeMasterAndTamm
- **Task:** TASKS.md #1.12 — employee list, Tamm import and driver page (Q63, Q64)
- **Apply:** the command above
- **Added tables:** none
- **Added sequence:** `EmployeeNumbers` (bigint, from 1) — the number in the codes `EMP-0001` and on
- **Added / changed columns on existing tables:**
  - `Employees.NationalId` nvarchar(10), NULL, unique when filled — Iqama or Saudi ID number; the import finds people by it. Masked in the activity log
  - `Employees.NameAr` nvarchar(150), NULL — full name in Arabic
  - `Employees.CompanyId` bigint, NULL, FK to `Companies` (no cascade), indexed — who employs the person
  - `Vehicles.SequenceNumber` nvarchar(20), NULL, unique when filled — number of the traffic department; the Tamm import finds vehicles by it
  - `Vehicles.TammDriverId` nvarchar(20), NULL — ID number of the actual driver in the last Tamm file; only suggests a driver. Masked in the activity log
- **Removed:** none

### 2026-12-28 · Mohammed · AddVehicleCompanies
- **Task:** TASKS.md #1.11 — every vehicle belongs to a company (Q61), needed for the import from Excel (Q62)
- **Apply:** the command above
- **Added tables:**
  - `Companies` — the companies that vehicles belong to; starts empty
    - `Id` bigint, NOT NULL, PK, identity
    - `NameEn` nvarchar(100), NOT NULL, unique
    - `NameAr` nvarchar(100), NOT NULL, unique
    - `IsActive` bit, NOT NULL
    - `CreatedAt` datetime2, NOT NULL · `CreatedBy` bigint, NULL · `UpdatedAt` datetime2, NULL · `UpdatedBy` bigint, NULL · `RowVersion` rowversion, NOT NULL
- **Added / changed columns on existing tables:**
  - `Vehicles.CompanyId` bigint, NULL, FK to `Companies` (no cascade), index `IX_Vehicles_CompanyId` — NULL only for vehicles from before this change; the screen asks for it at the next edit
- **Removed:** none

### 2026-12-26 · Iqra · AddAccessConfirmation
- **Task:** TASKS.md #2.10 — a second admin confirms important roles and password resets (Q47)
- **Apply:** the command above
- **Added tables:** none
- **Added / changed columns on existing tables:**
  - `UserRoleAssignments.Confirmation` nvarchar(20), NULL — Waiting, Confirmed or Refused; empty when no second admin is needed. Roles given before this change stay empty and keep working
  - `Users.PendingPasswordHash` nvarchar(256), NULL — hash of a new password that waits for a second admin
  - `Users.PendingPasswordBy` bigint, NULL, FK to `Users.Id`, indexed — the admin who asked for it
  - `Users.PendingPasswordAt` datetime2, NULL — when, in UTC
- **Removed:** none

### 2026-12-26 · Iqra · AddInvoiceExceptionAndFineLiability
- **Task:** TASKS.md #3.6 — a missing receipt, and who pays a traffic fine
- **Apply:** the command above
- **Added tables:** none
- **Added / changed columns on existing tables:**
  - `ExpenseRequests.IsInvoiceException` bit, NOT NULL, default 0 — the employee has no receipt (Q18)
  - `ExpenseRequests.InvoiceExceptionReason` nvarchar(500), NULL — why; needed to send
  - `ExpenseRequests.FineLiability` nvarchar(30), NULL — Undecided, UnderInvestigation, CompanyCost or EmployeeLiability; empty when it is not a fine (Q3)
  - `ApprovalSteps.IsInvoiceException` bit, NOT NULL, default 0 — approving this step also allows the missing receipt
  - `ApprovalSteps.IsFineDecision` bit, NOT NULL, default 0 — this step decides who pays the fine
  - `ApprovalSteps.WorkflowStepId` bigint — now NULL instead of NOT NULL; empty for a step that was added for a missing receipt or a fine
  - `ApprovalHistory.FineLiability` nvarchar(30), NULL — what was decided about the fine
  - `ApprovalHistory.Action` — no change of the column; new value DecideFine
- **Removed:** none
- **Different from the Phase 0 design:** no `FineDecidedBy` and `FineDecidedAt`; `ApprovalHistory` holds who and when, for every decision

### 2026-12-26 · Iqra · AddResubmission
- **Task:** TASKS.md #3.4 and #3.5 — correct and send again, answer a question
- **Apply:** the command above
- **Added tables / columns:** none
- **Changed:**
  - `ApprovalHistory` — check constraint `CK_ApprovalHistory_Remarks`: `Remarks` may now also be empty for Resubmit
  - `ApprovalHistory.Action` — no change of the column; new values ProvideInformation, Resubmit
  - `ExpenseRequests.RequestStatus` — no change of the column; new value Resubmitted
- **Removed:** none

### 2026-12-26 · Iqra · AddApprovalHistory
- **Task:** TASKS.md #3.3 — approve, reject, send back, ask for information
- **Apply:** the command above. Routes that exist already get the branch and department where the employee works today
- **Added tables:**
  - `ApprovalHistory` — what an approver decided. A trigger refuses changes and deletes
    - `Id` bigint, NOT NULL, PK, identity
    - `RequestId` bigint, NOT NULL, FK `ExpenseRequests`
    - `StepId` bigint, NOT NULL, FK `ApprovalSteps`
    - `StepOrder` int, NOT NULL — the approval level
    - `ActorUserId` bigint, NOT NULL, FK `Users`
    - `OnBehalfOfUserId` bigint, NULL, FK `Users` — filled when a backup decided
    - `Action` nvarchar(30), NOT NULL — Approve, Reject, RequestCorrection or RequestInformation
    - `FromStatus`, `ToStatus` nvarchar(30), NOT NULL
    - `Remarks` nvarchar(1000), NULL — only allowed to be empty for Approve
    - `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`, `RowVersion` — as in every table
- **Added / changed columns on existing tables:**
  - `ApprovalRouteSnapshots.BranchId` bigint, NOT NULL, FK `Branches` — where the employee worked when it was sent
  - `ApprovalRouteSnapshots.DepartmentId` bigint, NOT NULL, FK `Departments`
  - `ExpenseRequests.RequestStatus` — no change of the column; new values PendingApproval, CorrectionRequired, Approved, Rejected
  - `ApprovalSteps.State` — no change of the column; new values Approved, Rejected
- **Removed:** none

### 2026-12-26 · Iqra · AddApprovalRouteSnapshots
- **Task:** TASKS.md #3.2 — the approval route of a request, kept when it is sent
- **Apply:** the command above
- **Added tables:**
  - `ApprovalRouteSnapshots` — one row per sent version of a request
    - `Id` bigint, NOT NULL, PK, identity
    - `RequestId` bigint, NOT NULL, FK `ExpenseRequests`
    - `RequestVersionNo` int, NOT NULL — unique together with `RequestId`
    - `WorkflowId` bigint, NOT NULL, FK `ApprovalWorkflows` — one version of a route
    - `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`, `RowVersion` — as in every table
  - `ApprovalSteps` — the steps of that request, in order
    - `Id` bigint, NOT NULL, PK, identity
    - `RouteId` bigint, NOT NULL, FK `ApprovalRouteSnapshots`
    - `StepOrder` int, NOT NULL — unique together with `RouteId`
    - `WorkflowStepId` bigint, NOT NULL, FK `ApprovalWorkflowSteps`
    - `State` nvarchar(20), NOT NULL — Waiting, Active or Skipped
    - `ByBackup` bit, NOT NULL — the backup of the requester approves
    - `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`, `RowVersion` — as in every table
  - `ApprovalStepApprovers` — who may approve a step
    - `Id` bigint, NOT NULL, PK, identity
    - `StepId` bigint, NOT NULL, FK `ApprovalSteps`
    - `UserId` bigint, NOT NULL, FK `Users` — unique together with `StepId`
    - `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`, `RowVersion` — as in every table
- **Added / changed columns on existing tables:** none
- **Removed:** none

### 2026-12-26 · Iqra · AddAdvanceQuotationSwitch
- **Task:** TASKS.md #2.9 — a switch per category: a price quote is needed for an advance (Q55)
- **Apply:** the command above
- **Added tables:** none
- **Added / changed columns on existing tables:**
  - `ExpenseCategories.AdvanceNeedsQuotation` bit, NOT NULL, default 0 — off for every category at the start
- **Removed:** none

### 2026-12-25 · Iqra · AddApprovalWorkflows
- **Task:** TASKS.md #3.1 — approval routes built by the admin
- **Apply:** the command above. It also adds "Standard approval" (BRD 7.1 thresholds) when there is no route yet
- **Added tables:**
  - `ApprovalWorkflows` — one row per version of a route
    - `Id` bigint, NOT NULL, PK, identity
    - `Name` nvarchar(100), NOT NULL, unique among current rows
    - `IsActive` bit, NOT NULL
    - `Version` int, NOT NULL
    - `ValidFrom` date, NOT NULL
    - `IsCurrent` bit, NOT NULL
    - `PreviousId` bigint, NULL, FK `ApprovalWorkflows`, unique
    - `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`, `RowVersion` — as in every table
  - `ApprovalWorkflowRules` — which requests use a route
    - `Id` bigint, NOT NULL, PK, identity
    - `WorkflowId` bigint, NOT NULL, FK
    - `Priority` int, NOT NULL
    - `MinAmount`, `MaxAmount` decimal(18,2), NULL
    - `BranchId`, `DepartmentId`, `CategoryId` bigint, NULL, FK
    - `RequestType` nvarchar(20), NULL
    - `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`, `RowVersion` — as in every table
  - `ApprovalWorkflowSteps` — who approves, in order
    - `Id` bigint, NOT NULL, PK, identity
    - `WorkflowId` bigint, NOT NULL, FK
    - `StepOrder` int, NOT NULL — unique together with `WorkflowId`
    - `ApproverType` nvarchar(30), NOT NULL
    - `RoleId`, `UserId` bigint, NULL, FK
    - `ScopeRule` nvarchar(20), NOT NULL
    - `MinAmount` decimal(18,2), NULL
    - `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`, `RowVersion` — as in every table
- **Added / changed columns on existing tables:** none
- **Removed:** none

### 2026-12-25 · Iqra · AddDuplicateCheck
- **Task:** TASKS.md #2.6 — mark a receipt that looks like one sent before
- **Apply:** the command above
- **Added tables:** none
- **Added / changed columns on existing tables:**
  - `ExpenseRequests.InvoiceNumber` nvarchar(50), NULL — as typed
  - `ExpenseRequests.InvoiceNumberKey` nvarchar(50), NULL, indexed — letters and digits only, for comparing
  - `ExpenseRequests.InvoiceDate` date, NULL
  - `ExpenseRequests.DuplicateSuspected` bit, NOT NULL, default 0
  - New index on `ExpenseRequests.TotalAmount`
- **Removed:** none

### 2026-12-25 · Iqra · AddRequestNumbers
- **Task:** TASKS.md #2.5 — request numbers, category snapshot and kept versions
- **Apply:** the command above
- **Added tables:**
  - `ExpenseRequestVersions` — what was sent, one row per sending; a trigger refuses changes and deletes
    - `Id` bigint, NOT NULL, PK, identity
    - `RequestId` bigint, NOT NULL, FK `ExpenseRequests`
    - `VersionNo` int, NOT NULL — unique together with `RequestId`
    - `Content` nvarchar(max), NOT NULL — the request and its files as JSON
    - `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`, `RowVersion` — as in every table
  - `RequestNumberSequences` — the last number given in a year
    - `Id` bigint, NOT NULL, PK, identity
    - `Year` int, NOT NULL, unique
    - `LastNumber` int, NOT NULL
    - `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`, `RowVersion` — as in every table
- **Added / changed columns on existing tables:**
  - `ExpenseRequests.RequestNo` nvarchar(20), NULL, unique when set — empty for a draft
  - `ExpenseRequests.CurrentVersion` int, NOT NULL, default 0
  - `ExpenseRequests.CategoryNameEn` nvarchar(100), NULL — copied at sending
  - `ExpenseRequests.CategoryNameAr` nvarchar(100), NULL — copied at sending
  - `ExpenseRequests.CategoryPolicyVersion` int, NULL — copied at sending
  - Requests sent before this have no number and no kept version (only invented test data)
- **Removed:** none

### 2026-12-25 · Iqra · AddExpenseVat
- **Task:** TASKS.md #2.4 — the server splits the VAT-inclusive total into the amount without VAT and the VAT
- **Apply:** the command above
- **Added tables:** none
- **Added / changed columns on existing tables:**
  - `ExpenseRequests.VatRate` decimal(5,2), NULL — the rate used, in percent; NULL when there is no VAT, and for advances
  - `ExpenseRequests.TaxableAmount` decimal(18,2), NULL — total without VAT; NULL without a total, and for advances
  - `ExpenseRequests.VatAmount` decimal(18,2), NULL — 0 when there is no VAT; NULL without a total, and for advances
  - Check constraint `CK_ExpenseRequests_Vat`: `TaxableAmount + VatAmount = TotalAmount`
  - Requests saved before this stay empty in the three columns (only invented test data); a draft fills them when it is saved again
- **Removed:** none

### 2026-12-25 · Iqra · AddExpenseRequests
- **Task:** TASKS.md #2.2 — reimbursement requests with drafts
- **Apply:** the command above
- **Added tables** (both also have `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`, `RowVersion` as usual):
  - `ExpenseRequests` — one claim
    - `Id` bigint, NOT NULL, PK
    - `RequestType` nvarchar(20), NOT NULL — `Reimbursement` (advances come in 2.3)
    - `RequestStatus` nvarchar(30), NOT NULL — `Draft`, `Submitted`
    - `RequesterEmployeeId`, `ActualUserEmployeeId` bigint, NOT NULL, FK `Employees`
    - `VehicleId` bigint, NULL, FK `Vehicles`; `CategoryId` bigint, NULL, FK `ExpenseCategories`; `SupplierId` bigint, NULL, FK `Vendors`
    - `ExpenseDate` date, NULL; `TotalAmount` decimal(18,2), NULL, check: above 0; `HasVat` bit, NOT NULL
    - `Odometer` int, NULL; `SupplierName` nvarchar(150), NULL; `Remarks` nvarchar(1000), NULL
    - `SubmittedAt`, `DeletedAt` datetime2, NULL — a deleted draft is hidden, not removed
  - `ExpenseAttachments` — files of a request
    - `Id` bigint, NOT NULL, PK; `RequestId` bigint, NOT NULL, FK `ExpenseRequests`; `FileId` bigint, NOT NULL, FK `StoredFiles`
    - `Kind` nvarchar(20), NOT NULL — `Invoice`, `Support`
    - `RemovedAt` datetime2, NULL
- **Added / changed columns on existing tables:** none
- **Removed:** none

### 2026-12-25 · Iqra · AddStoredFiles
- **Task:** TASKS.md #2.1 — secure file storage
- **Apply:** the command above. The files themselves are not in the database: see `docs/Dev-Environment.md`, "Uploaded files".
- **Added tables:**
  - `StoredFiles` — one row for each uploaded file. Rows and files are never deleted.
    - `Id` bigint, NOT NULL, PK, identity
    - `OriginalName` nvarchar(200), NOT NULL — the name the user gave, only shown
    - `ContentType` nvarchar(100), NOT NULL — found from the content
    - `Size` bigint, NOT NULL — bytes
    - `Sha256` char(64), NOT NULL, indexed — for the duplicate-invoice check (2.6)
    - `StoragePath` nvarchar(100), NOT NULL, unique — random name on disk
    - `ScanStatus` nvarchar(20), NOT NULL — `NotScanned` until a virus scanner is chosen
    - `CreatedAt`, `CreatedBy` (the uploader), `UpdatedAt`, `UpdatedBy`, `RowVersion` — as in every table
- **Added / changed columns on existing tables:**
  - `Vehicles.PhotoFileId` bigint, NULL, FK `StoredFiles`, indexed — the vehicle photo
  - `VehicleDocuments.FileId` bigint, NULL, FK `StoredFiles`, indexed — the scan of the document
- **Removed:** none
- **Data:** the start of the program adds the setting `Files.MaxSizeMb` = 20 to `SystemSettings`.

### 2026-12-25 · Iqra · AddPreferredLanguage
- **Task:** TASKS.md #1.10 — language choice at the first login (Q21)
- **Apply:** the command above
- **Added tables:** none
- **Added / changed columns on existing tables:**
  - `Users.PreferredLanguage` nvarchar(2), NULL — `en` or `ar`; empty until the user chooses, so every existing user is asked once
- **Removed:** none

### 2026-12-25 · Iqra · AddAuditLog
- **Task:** TASKS.md #1.9 — audit log
- **Apply:** the command above
- **Added tables:**
  - `AuditLogs` — who did what, and when. Kept forever (Q22). Without the usual `CreatedAt` to `RowVersion`, because a row never changes.
    - `Id` bigint, NOT NULL, PK
    - `At` datetime2, NOT NULL, index — UTC
    - `UserId` bigint, NULL, index — empty for a failed login and for the system itself; no FK
    - `Action` nvarchar(20), NOT NULL — `Added`, `Changed`, `Removed`, `SignedIn`, `SignInFailed` or `SignedOut`
    - `EntityType` nvarchar(100), NOT NULL; `EntityId` bigint, NULL — which record; index on both
    - `EntityName` nvarchar(500), NULL — the name of the record at that moment (not in the design; without it nobody can read the log)
    - `OldValues` nvarchar(max), NULL; `NewValues` nvarchar(max), NULL — JSON with only the changed fields
    - `IpAddress` nvarchar(45), NULL; `CorrelationId` nvarchar(100), NULL — the same reference as in the log file
- **Added / changed columns on existing tables:** none
- **Added trigger:** `TR_AuditLogs_AppendOnly` refuses every UPDATE and DELETE on `AuditLogs`, for every account
- **Added database role:** `fems_app` — may read and write data, but not change or delete audit rows and not change tables. At go-live the account of the program gets only this role; migrations run with another account.
- **Removed:** none
- **For a new table:** add it to `AuditCatalog` and add its fields to `audit.record` / `audit.fields` in both text files. A test fails until that is done.

### 2026-12-25 · Iqra · AddExpenseCategories
- **Task:** TASKS.md #1.8 — expense categories and system settings
- **Apply:** the command above. It also adds the categories of BRD §5 (9 groups, 55 items) when the table is empty, and every setting that is missing.
- **Added tables** (also with `Id` and the usual `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`, `RowVersion`):
  - `ExpenseCategories` — groups and the items below them, two levels
    - `ParentId` bigint, NULL, FK `ExpenseCategories` — empty for a group
    - `NameEn` nvarchar(100), NOT NULL; `NameAr` nvarchar(100), NOT NULL — each unique inside its group
    - `Description` nvarchar(300), NULL
    - `VatApplicableByDefault` bit, NOT NULL — Q16
    - `RequiresSupplier` bit, NOT NULL
    - `IsFine` bit, NOT NULL — traffic fines (Q3); an item follows its group
    - `PolicyVersion` int, NOT NULL — starts at 1, goes up with every change
    - `IsActive` bit, NOT NULL
    - Not built: `Code` (the name is enough), `DefaultLimit` and `ExtraApprovalRule` (question for Mohammed)
- **Added / changed columns on existing tables:** none
- **Added rows in `SystemSettings`:** `Vat.Rate` = 15 (Q4), `Advance.MaxAmount` and `Advance.SettlementDays` empty (Q2), `Advance.RestrictWhenOverdue` = false (Q2), `Approval.SeparatePayerFromApprover` = true (Q15)
- **Removed:** none

### 2026-12-24 · Iqra · AddVehicles
- **Task:** TASKS.md #1.7 — vehicles, their types, documents and assignments
- **Apply:** the command above. It also adds the first vehicle types (Car, Van, Truck) and assignment types (Permanent, Temporary, Pool) when these tables are empty.
- **Added tables** (each also has `Id` and the usual `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`, `RowVersion`):
  - `VehicleTypes` — list the admin manages
    - `NameEn` nvarchar(100), NOT NULL, unique; `NameAr` nvarchar(100), NOT NULL, unique
    - `IsActive` bit, NOT NULL
  - `VehicleAssignmentTypes` — list the admin manages
    - `NameEn`, `NameAr`, `IsActive` — as in `VehicleTypes`
    - `RequiresLastDay` bit, NOT NULL — an assignment of this type must have a last day
  - `Vehicles`
    - `VehicleNo` nvarchar(30), computed from `Id`, for example `VEH-000012`
    - `PlateNumber` nvarchar(20), NOT NULL — as the user wrote it
    - `PlateKey` nvarchar(20), NOT NULL — only letters and digits, in capitals; unique among vehicles that are not `Disposed`
    - `Brand` nvarchar(50), `Model` nvarchar(50), `Year` int — NOT NULL
    - `Color` nvarchar(30), NULL
    - `Vin` nvarchar(17), NULL, unique when filled
    - `VehicleTypeId` bigint, NOT NULL, FK `VehicleTypes`
    - `BranchId` bigint, NOT NULL, FK `Branches`; `DepartmentId` bigint, NOT NULL, FK `Departments`
    - `Ownership` nvarchar(20), NOT NULL — `Company`, `Leased` or `Other`
    - `Status` nvarchar(20), NOT NULL — `Active`, `UnderMaintenance`, `Unavailable`, `Inactive` or `Disposed`
    - `LatestOdometer` int, NULL — km; `LatestOdometerDate` date, NULL — both filled or both empty
    - No purchase date and price (Q44)
  - `VehicleAssignments` — which employee may use a vehicle, and when; ended ones stay
    - `VehicleId` bigint, NOT NULL, FK `Vehicles`; `EmployeeId` bigint, NOT NULL, FK `Employees`
    - `AssignmentTypeId` bigint, NOT NULL, FK `VehicleAssignmentTypes`
    - `IsPrimary` bit, NOT NULL — main driver
    - `Remarks` nvarchar(500), NULL
    - `ValidFrom` date, NOT NULL; `ValidTo` date, NULL — first and last day, Riyadh time
    - `EndedAt` datetime2, NULL — UTC; set when an admin stopped it by hand
    - The design's `AssignedBy` is `CreatedBy`; its `Status` follows from the dates and `EndedAt`
  - `VehicleDocuments` — a renewal is a new row
    - `VehicleId` bigint, NOT NULL, FK `Vehicles`
    - `Type` nvarchar(20), NOT NULL — `Istimara`, `Fahas`, `Insurance` or `Other`
    - `Name` nvarchar(100), NULL — only for `Other`
    - `Provider` nvarchar(150), NULL; `Reference` nvarchar(100), NULL
    - `IssueDate` date, NULL; `ExpiryDate` date, NOT NULL
    - `ResponsibleEmployeeId` bigint, NULL, FK `Employees`
    - `IsCurrent` bit, NOT NULL — 0 when a newer one replaced it; one current row per vehicle, type and name
    - `FileId` comes with the file storage (2.1)
- **Added / changed columns on existing tables:** none
- **Removed:** none

### 2026-12-24 · Iqra · AddUserAdministration
- **Task:** TASKS.md #1.5 — users, their roles and their backup approvers
- **Apply:** the command above
- **Added tables** (also has `Id` and the usual `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`, `RowVersion`):
  - `ApproverBackups` — who approves instead of a user (Q14)
    - `UserId` bigint, NOT NULL, FK `Users`
    - `BackupUserId` bigint, NOT NULL, FK `Users`, must differ from `UserId`
    - `ValidFrom` date, NOT NULL; `ValidTo` date, NULL — first and last day, Riyadh time
    - `EndedAt` datetime2, NULL — UTC; set when an admin stopped it by hand
- **Added / changed columns on existing tables:**
  - `Users.EmployeeId` bigint, NULL, FK `Employees`, unique when filled
  - `Users.MustChangePassword` bit, NOT NULL, default 0 — the password is a temporary one from the admin
  - `UserRoleAssignments.EndedAt` datetime2, NULL — UTC; the role does not count from this moment on
- **Removed:** none

### 2026-12-24 · Iqra · AddOrganization
- **Task:** TASKS.md #1.6 — branches, departments, employees, vendors
- **Apply:** the command above
- **Added tables** (each also has `Id` and the usual `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`, `RowVersion`):
  - `Branches`: `Code` nvarchar(20) NOT NULL, unique · `Name` nvarchar(150) NOT NULL · `Address` nvarchar(300) NULL · `Phone` nvarchar(20) NULL · `Email` nvarchar(256) NULL · `ManagerEmployeeId` bigint NULL, FK `Employees` · `IsActive` bit NOT NULL
  - `Departments`: `Code` nvarchar(20) NOT NULL, unique · `Name` nvarchar(150) NOT NULL · `BranchId` bigint NULL, FK `Branches` (NULL = all branches) · `ManagerEmployeeId` bigint NULL, FK `Employees` · `IsActive` bit NOT NULL
  - `Employees`: `EmployeeNo` nvarchar(20) NOT NULL, unique · `Name` nvarchar(150) NOT NULL · `BranchId` bigint NOT NULL, FK · `DepartmentId` bigint NOT NULL, FK · `JobTitle` nvarchar(100) NOT NULL · `Mobile` nvarchar(20) NOT NULL · `Email` nvarchar(256) NULL · `EmploymentStatus` nvarchar(20) NOT NULL (`Active`, `OnLeave`, `Left`) · `ReportingManagerId` bigint NULL, FK `Employees` · `WhatsAppOptIn` bit NOT NULL · `WhatsAppConsentAt` datetime2 NULL
  - `Vendors`: `Code` nvarchar(20) NOT NULL, unique · `Name` nvarchar(150) NOT NULL · `Type` nvarchar(20) NOT NULL (`Workshop`, `Supplier`, `Other`) · `VatNumber` nvarchar(15) NULL · `ContactName` nvarchar(150) NULL · `Phone` nvarchar(20) NULL · `Email` nvarchar(256) NULL · `IsActive` bit NOT NULL
  - `VendorBankDetails` (apart from `Vendors`, because fewer people may see it, Q39): `VendorId` bigint NOT NULL, unique, FK · `BankName` nvarchar(150) NOT NULL · `AccountName` nvarchar(150) NOT NULL · `Iban` nvarchar(34) NOT NULL
- **Changed:** `UserRoleAssignments.BranchId` and `.DepartmentId` now have foreign keys to `Branches` and `Departments`
- **Removed:** none

### 2026-12-23 · Iqra · AddRolesAndPermissions
- **Task:** TASKS.md #1.4 — who may do what, and for which data
- **Apply:** the command above. It also fills in the 31 permissions and, in a database without roles, the 8 starter roles.
- **Added tables** (each also has `Id` and the usual `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`, `RowVersion`):
  - `Permissions` — copy of the list in code (`PermissionKeys.cs`); updated with every database update
    - `Key` nvarchar(100), NOT NULL, unique
    - `Module` nvarchar(50), NOT NULL
    - `Description` nvarchar(300), NOT NULL
  - `Roles`
    - `Name` nvarchar(100), NOT NULL, unique
    - `Description` nvarchar(300), NULL
    - `IsSystemSeeded` bit, NOT NULL — starter role
    - `IsActive` bit, NOT NULL
  - `RolePermissions` — unique per role and permission
    - `RoleId` bigint, NOT NULL, FK `Roles`
    - `PermissionKey` nvarchar(100), NOT NULL, FK `Permissions.Key`
  - `UserRoleAssignments` — gives a user a role for some data and some time
    - `UserId` bigint, NOT NULL, FK `Users`
    - `RoleId` bigint, NOT NULL, FK `Roles`
    - `ScopeType` nvarchar(20), NOT NULL — `All`, `Branch`, `Department` or `Own`
    - `BranchId` bigint, NULL — only for `Branch`; the FK comes with the `Branches` table (1.6)
    - `DepartmentId` bigint, NULL — only for `Department`; the FK comes with `Departments` (1.6)
    - `ValidFrom` date, NOT NULL; `ValidTo` date, NULL — first and last day, Riyadh time
    - The design's `AssignedBy` is the `CreatedBy` column
- **Added / changed columns on existing tables:** none
- **Removed:** none

### 2026-12-23 · Iqra · AddUsers
- **Task:** TASKS.md #1.3 — accounts for signing in
- **Apply:** the command above
- **Added tables:**
  - `Users` — one row per account (ASP.NET Identity uses this table)
    - `Id` bigint, NOT NULL, PK, identity
    - `Email` nvarchar(256), NOT NULL
    - `NormalizedEmail` nvarchar(256), NOT NULL, unique — email in capitals, so `A@x.com` and `a@x.com` are one account
    - `PasswordHash` nvarchar(256), NOT NULL — salted PBKDF2-HMAC-SHA512 hash; the password is never stored
    - `SecurityStamp` nvarchar(64), NOT NULL — changes with the password and ends old sessions
    - `AccessFailedCount` int, NOT NULL — wrong tries since the last login
    - `LockoutEnd` datetime2, NULL — UTC; locked until this time
    - `IsActive` bit, NOT NULL
    - `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`, `RowVersion` — as in every table
  - Later: `EmployeeId` comes with employees (1.6), `PreferredLanguage` with the language choice (1.10)
- **Added / changed columns on existing tables:** none
- **Removed:** none

### 2026-12-23 · Iqra · InitialBaseline
- **Task:** TASKS.md #1.2 — first migration; creates the database and sets the rules every later table follows
- **Apply:** the command above (it also creates the database `Fems_Dev`)
- **Changed 2026-12-24 (review):** sets the database collation to `Latin1_General_100_CI_AS`, so text compares the same on every server (capital letters do not matter). A `Fems_Dev` made before this keeps its old collation; to get the new one, run `dotnet ef database drop` with the same options, then the command above. This deletes everything in `Fems_Dev`.
- **Added tables:**
  - `SystemSettings` — values the admin can change without new code (design §4.11). Empty for now; task 1.8 fills it.
    - `Id` bigint, NOT NULL, PK, identity
    - `Key` nvarchar(100), NOT NULL, unique
    - `Value` nvarchar(500), NULL — NULL means "not set yet" (Q2)
    - `ValueType` nvarchar(20), NOT NULL — `Text`, `Number` or `Boolean`
    - `CreatedAt` datetime2, NOT NULL — UTC
    - `CreatedBy` bigint, NULL — user id; NULL means the system
    - `UpdatedAt` datetime2, NULL — UTC
    - `UpdatedBy` bigint, NULL
    - `RowVersion` rowversion, NOT NULL
- **Added / changed columns on existing tables:** none
- **Removed:** none
