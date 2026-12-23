# Car-MS
Car Management System used for company car expenses 

## Run it
Install the tools in `docs/Dev-Environment.md` §1, then use two terminals from the project folder:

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
