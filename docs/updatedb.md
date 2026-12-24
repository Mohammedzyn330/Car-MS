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
