# Car-MS
Car Management System used for company car expenses 

## Run it
First time only: install the tools (`docs/Dev-Environment.md` §1), set your connection strings (§3), then create the database with the command in `docs/updatedb.md`.

Then create an account to sign in with (it asks for a password of at least 8 characters with letters and numbers):

```
dotnet run --project backend/src/Fems.Api -- create-user you@example.com
```

Make it an admin. Do this for two accounts: an admin cannot give roles to themselves, so another admin must do it (Q41).

```
dotnet run --project backend/src/Fems.Api -- make-admin you@example.com
```

Use two terminals from the project folder:

```
dotnet run --project backend/src/Fems.Api
```
```
cd frontend
npm ci
npm run dev
```
Open http://localhost:5173. The API runs on http://localhost:5227 and writes its log to `backend/src/Fems.Api/logs`.

## Test it
| What | Command |
|---|---|
| Backend tests | `dotnet test backend` |
| Frontend tests | `npm test --prefix frontend` |
| Everything (builds, tests, lint), before a pull request | `powershell -ExecutionPolicy Bypass -File check.ps1` |
