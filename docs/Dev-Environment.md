# FEMS — Development environment and conventions (Phase 0, task 0.8)

Status: **Reviewed by Iqra and approved by Mohammed (2026-12-23, PR #6).** All items below are confirmed by Iqra.

## 1. Tools (install on both computers)

| Tool | Version | Check with |
|---|---|---|
| .NET SDK | 10 (LTS), pinned in `global.json` (Q31) | `dotnet --version` |
| Node.js | 24 (LTS) | `node -v` |
| npm | the one bundled with Node | `npm -v` |
| SQL Server | 2022 or later (Developer or Express edition). Iqra uses SQL Server 2025 Express. SQL Server Management Studio 2022 is used to view the database. | `SELECT @@VERSION` |
| EF Core CLI | 10.x | `dotnet tool install --global dotnet-ef` |
| Git, GitHub CLI | current | `git --version`, `gh --version` |

## 2. Database (Q32)

- Each developer runs their own local SQL Server. There is no shared development database.
- Database names: `Fems_Dev` for running the app, `Fems_Test` for integration tests.
- Schema changes only through EF Core migrations, never by hand. Log each one in `docs/updatedb.md`.
- After `git pull`: read `docs/updatedb.md`, then run the command at the top of that file.
- The instance name differs per computer (for example `localhost` or `localhost\MSSQLSERVER01`), so it lives in your own secrets, not in the repo.

## 3. Secrets

- Never commit passwords, keys or connection strings.
- Backend, on your computer: .NET user-secrets. Run both once, from the project folder, with your own instance name:
  ```
  dotnet user-secrets set "ConnectionStrings:Default" "Server=<your instance>;Database=Fems_Dev;Integrated Security=true;TrustServerCertificate=true" --project backend/src/Fems.Api
  dotnet user-secrets set "ConnectionStrings:Test" "Server=<your instance>;Database=Fems_Test;Integrated Security=true;TrustServerCertificate=true" --project backend/src/Fems.Api
  ```
  The tests delete and rebuild `Fems_Test` on every run, so keep nothing in it.
  (`TrustServerCertificate=true` is for local development only.)
- Production: environment variables or protected server configuration.
- Frontend: `.env.local` (ignored by git). Anything in the frontend is visible to users, so no secrets there.
- If a secret is committed by mistake, change the secret. Deleting the file is not enough.

### Accounts from the command line
Run these on the server (or your computer), from the project folder. Each change is in the activity log as "The system".
```
dotnet run --project backend/src/Fems.Api -- create-user <email>      # asks for the password
dotnet run --project backend/src/Fems.Api -- make-admin <email>       # for the first admin
dotnet run --project backend/src/Fems.Api -- confirm-access <email>   # only when no second admin can sign in (Q47)
```
`confirm-access` confirms every role and new password that waits for that user.

### Uploaded files (task 2.1)
- Files are saved on disk, not in the database, in the folder named by `Files:Directory`.
- On a developer's computer the setting may be empty; the folder is then `%LOCALAPPDATA%\Fems\files`.
- On a server the setting is required. The folder must be outside the program and the website, the application pool may
  read and write it and nobody else, and it must be **backed up together with the database**.
- Never put real documents on a developer's computer (see "Data").

## 4. Data (Q37)

Use invented data only, in development, tests and demos. No real employee, vehicle or payment data in the repo or on developer computers. Demo data comes from a seed script.

## 5. Git rules

- Never push code directly to `main`. Only docs and task-board updates may go directly (see `CLAUDE.md`).
- One branch per task: `feature/1.3-login`, `fix/...`, `docs/...`.
- Commit messages: one short line saying what changed, with the task number.
- Every pull request is approved by the **other** developer before merge (Q33). This includes docs pull requests.
- Before opening a pull request: build and tests pass, and the QA checklist in `docs/Testing-Strategy.md` §6 is done.

## 6. Project layout

`/backend` (`src`: Api, Application, Domain, Infrastructure; `tests`: unit and integration), `/frontend`, `/docs`. See `docs/Phase0-Design.md` §2.
