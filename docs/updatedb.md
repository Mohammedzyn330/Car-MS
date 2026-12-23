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
