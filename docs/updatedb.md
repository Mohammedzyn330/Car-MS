# FEMS — Database change log

Every table/column change is logged here so the other developer can see what changed and migrate their database.
Add new entries at the **top** (newest first). One entry per EF Core migration.

## How to apply changes on your machine
```bash
git pull
cd backend
dotnet ef database update
```

## Entry template
```
### YYYY-MM-DD · <developer> · <MigrationName>
- **Task:** TASKS.md #<n> — <reason for the change>
- **Apply:** `dotnet ef database update <MigrationName>`
- **Added tables:**
  - `TableName` — purpose
    - `ColumnName` <type>, <NULL | NOT NULL>, <PK/FK/default/notes>
- **Added / changed columns on existing tables:**
  - `TableName.ColumnName` <type>, <NULL | NOT NULL> — what changed
- **Removed:** (tables/columns, or "none")
```

## Changes
_No database changes yet (Phase 0 — design only)._
