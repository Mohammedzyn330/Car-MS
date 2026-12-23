# FEMS — Test strategy (Phase 0, task 0.7)

Status: **APPROVED** by the product owner (2026-12-23); Iqra may adjust technical details. Design only, no code. Defaults chosen for the three open questions are marked **[default]**; the product owner or developer can change them before Phase 1 starts.

Sources: `docs/Phase0-Design.md` (§2 architecture, §5 flows, §6 security), `docs/Permissions.md`, `docs/decisions.md`, `CLAUDE.md` guardrails ("tests required for calculations, approval routing, access control and advance settlement"; "no TypeScript `any`"), BRD §18 (test requirements).

---

## 1. Goals

1. Money is right: VAT split, totals, allocations, balances and settlement reconcile to the cent.
2. Nobody sees or approves what they should not: access is enforced on the server, for every endpoint, for every permission and data scope.
3. Approval routing is right at every threshold boundary, and the route snapshot does not change after submission.
4. Every task ends with a QA pass (automated tests plus a manual check) before it moves to `done` on `docs/TASKS.md`.

---

## 2. Test levels and tools

| Level | What it covers | Backend | Frontend |
|---|---|---|---|
| Unit | Pure rules and calculations in `Domain` and `Application` | **xUnit** + **FluentAssertions** + **NSubstitute** (fakes for ports) | **Vitest** |
| Component | Screens and forms in isolation | — | **Vitest** + **React Testing Library** (`@testing-library/react`, `user-event`) |
| Integration | API + EF Core + SQL Server, in a real DB, with real auth and permission checks | **xUnit** + `WebApplicationFactory` + **SQL Server** test database (one per run, migrations applied) | — |
| End-to-end | Full user flows in a browser (submit, approve, pay, settle) | — | **Playwright** **[default: added in Phase 2, one smoke flow per phase]** |
| Manual QA | Claude checks phone layout and Arabic RTL in a phone-sized browser view (Q24). Camera capture and PWA install need one real-phone check before release | — | Checklist in §6 |

**Database in integration tests [default]:** real **SQL Server** (Docker or the local instance from task 0.8), not EF Core in-memory. In-memory does not enforce unique indexes, `rowversion` concurrency or real transactions, and those are exactly what the financial rules depend on. Each test class runs in its own transaction or database and is rolled back or dropped afterwards.

**Coverage target [default]:** no global percentage. Instead, each must-test area in §3 has a checklist, and every item must have at least one test. Coverage reports are produced in CI for information only.

---

## 3. What must be tested (mandatory)

These areas are required by `CLAUDE.md`. A task touching one of them cannot move to `done` without its tests.

### 3.1 Calculations (`Domain`/`Application`, unit tests)
- VAT split from a VAT-inclusive total at the configured rate (15%, Q4): rounded half-up to 2 decimals once per request, taxable + VAT = total (Q17), tested at .005 boundaries and at amounts of 0.01.
- "No VAT" requests (Q16): VAT is 0 and taxable equals total.
- Rate changes: a new rate applies only to requests created after the change; old requests keep their stored rate (policy snapshot).
- Money uses `decimal` only. Tests fail if a `double` or `float` appears in a money path (review rule, plus one test on the DTO mapping).
- Amount must be > 0; no future expense date; advance maximum and deadlines read from settings (Q2), never hardcoded.
- Payment allocations: approved, paid and outstanding are computed from transactions; partial payments; over-payment rejected.

### 3.2 Approval routing (unit + integration)
- Thresholds from Q1 (≤500, >500–2000, >2000–5000, >5000) tested at each boundary: 0.01, 500, 500.01, 2000, 2000.01, 5000, 5000.01. Every amount above 0 has a route.
- Own request of an approver goes to the next level up; the backup approver is used for leave and for the top approver's own requests (Q14).
- Route is **snapshotted** at submission: changing the workflow afterwards does not change a request already in approval.
- Re-route on material change after approval (task 3.4): a material change creates a new route; a non-material change does not.
- Admin-built workflow steps and order are honoured; core rules (below) cannot be removed by workflow configuration.

### 3.3 Access control (integration, the most important group)
For **every protected endpoint**, a test matrix:
- No token → 401.
- Token without the required permission key → 403.
- Permission present but outside data scope (other branch, department, or vehicle not assigned on that date) → 403 or empty result, never the data.
- Correct permission and scope → allowed.
- Permission checked by key, never by role name: a test renames a role and confirms access is unchanged; a role with the key gets access, a role without it does not.

Locked rules (must always hold, regardless of permissions or workflow):
- **No self-approval:** the requester cannot approve their own request, even with `expense.approve` and Finance Manager role. 
- **Approve then pay:** blocked for the same user by default; allowed only if the setting is switched off (Q15).
- **Accountant cannot approve** with the seeded role (Q11).
- **Approval ≠ payment:** an approved request is not marked paid without a payment transaction.
- **No payment before approval:** payment on an unapproved request is rejected at the API and in the domain.
- **Separation of duties (D3):** Accountant cannot call `finance.payment.adjust` or `finance.fine.decide`; Finance Manager can.
- **Audit trail:** every approval, rejection, payment and permission change writes one audit row; audit rows cannot be updated or deleted (test with the app DB account, which has INSERT/SELECT only).
- **Exports and reports** use the same scope filter as the screens (§5 of the design).

### 3.4 Approval workflow actions (unit + integration)
- Approve, reject, request correction and request information: mandatory remarks (empty → rejected).
- Every action is appended to history; no history row is edited.
- Correction and resubmission: resubmitted request creates a **new version**; the old version stays readable. Restarts at step 1 if amount, vehicle or category changed, otherwise at the returning step (Q19); test both.
- Every reimbursement requires an invoice (Q18). Missing-invoice exception: only Finance Manager (Q4); requires reason; writes audit.

### 3.5 Advance settlement (unit + integration)
- Lifecycle: Approved → payment issued → employee acknowledges → expense submitted → settlement reconciliation → returned or additional balance → FullySettled.
- Returned balance = advance paid − settled expenses; additional reimbursement = settled expenses − advance paid. Both computed, both tested at zero, positive and negative cases.
- Cannot reach FullySettled while any linked expense is unapproved or unpaid.
- Concurrency: two simultaneous payments against the same request do not over-allocate (`rowversion` conflict → 409, one succeeds).
- Idempotency: the same `IdempotencyKey` twice creates one payment transaction.

### 3.6 Vehicles and assignments (unit + integration)
- Assignment overlap rules: several employees may be assigned to one vehicle at the same time (BRD §4.4); the same employee cannot have two overlapping assignments for the same vehicle; history is kept, never overwritten.
- Authorization on expense date: assignment where `StartDate <= expenseDate <= COALESCE(EndDate, ∞)` and status Active (design §4).
- Plate number unique among non-disposed vehicles; VIN unique where not null.

### 3.7 Uploads and files (integration)
- Allowlist: PDF, JPG, PNG only; a renamed `.exe` with a PDF extension is rejected (content sniffing).
- Size cap enforced server-side.
- Stored outside the web root with a random name; no direct URL works; download only through the authorized endpoint (Q6).
- Duplicate invoice flag (task 2.6): same supplier + invoice no. + date + amount + file hash raises a flag; never silent.

### 3.8 Frontend rules (Vitest + RTL)
- Money and dates display in SAR and Saudi format; RTL layout for Arabic.
- Buttons hidden by permission are a usability feature only: tests confirm the API still returns 403 when the button is forced on (integration test, not a UI test).
- No `any` in TypeScript: `tsc --strict` with `noImplicitAny` must pass in CI.
- Every error message shown to the user says what to do next (UX standard); tested on the three most common errors per screen.

---

## 4. Test data and environment

- **Seed data for tests:** the starter roles from `Permissions.md` (Q10 starter roles) and the Q1 thresholds, loaded from the same seed code used in production so tests catch seed mistakes.
- **Test users:** one per starter role, plus a second branch and a second department to test scope.
- **Clock:** the time zone is Asia/Riyadh (Q21). Tests inject a fake clock; no test reads the real system date.
- **Secrets:** test connection strings come from environment or user-secrets, never committed (task 0.8).
- **Naming:** `Method_Scenario_ExpectedResult` for xUnit; `describe`/`it` in plain English for Vitest.

---

## 5. Automation

- Every push to a feature branch runs: backend build, backend unit + integration tests, frontend lint, `tsc --strict`, Vitest.
- A PR into `main` cannot merge if any of these fail.
- Playwright smoke tests run on PRs from Phase 2 onward.
- Test results are attached to the PR description (pass/fail count per project).

---

## 6. QA checklist (every task, before `done`)

Copy this into the task's handoff note:

- [ ] Automated tests for the task are written and pass locally.
- [ ] The must-test items in §3 that the task touches are all covered.
- [ ] Access test matrix done for any new endpoint (§3.3).
- [ ] Migration applied on a clean database and on the existing test database; `docs/updatedb.md` updated if tables or columns changed.
- [ ] Manual check on the demo flow, in English and Arabic (RTL).
- [ ] Manual check on a phone-sized screen for any screen the employee uses.
- [ ] No money stored as float; no `any` in TypeScript; no hardcoded thresholds or rates.
- [ ] Error messages say what to do next.
- [ ] Demo recorded or described in the handoff note.

---

## 7. Open questions for the developer and product owner

1. **SQL Server for tests:** confirm **[default: yes]** real SQL Server in integration tests (needs Docker or the local instance from task 0.8).
2. **Playwright from Phase 2:** confirm **[default: yes]**.
3. **Coverage:** confirm **[default: no fixed percentage]**; the must-test list in §3 is the gate.
4. **Rounding rule for VAT:** decided, half-up once per request (Q17).
5. **Phone checks:** decided, Claude checks in a phone-sized browser view (Q24).
