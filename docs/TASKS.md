# FEMS — Shared task board

Status: `todo` · `in-progress` · `review` · `done` · `blocked`.
Claim a task (set owner) and push before starting. Add a handoff note when you stop.
Task IDs are `<phase>.<n>`. Later phases are milestone-level; split them into smaller tasks when the phase starts.
Every task ends with a QA pass (tests + manual check) before it moves to `done`.

## Progress snapshot
| Phase | Name | Release | Status | Tasks done |
|---|---|---|---|---|
| 0 | Design & sign-off | — | done | 10 / 10 |
| 1 | Foundation | 1st production release | **in review** | 0 / 10 (all 10 built and merged, waiting for the demo) |
| 2 | Expense submission | 1st production release | **in review** | 0 / 10 (2.1 to 2.8 built and merged, waiting for the demo; 2.9 and 2.10 in review) |
| 3 | Approval workflow | 1st production release | **in review** | 0 / 8 (all 8 built, waiting for review and the demo) |
| 4 | Finance operations | 1st production release | todo | 0 / 9 |
| 5 | Notifications | 2nd release | todo | 0 / 5 |
| 6 | Dashboards & reports | 2nd release | todo | 0 / 6 |
| 7 | Maintenance | later release | todo | 0 / 4 |
| 8 | Odoo integration | later release | todo | 0 / 4 |

**Phases left: 8 of 9 (1–8).** First production release = Phases 1–4.

## UX standard (applies to every frontend task)
The system must look professional for Gulf companies and be usable by staff with low literacy:
- Each user picks their language (Arabic / English) on first login; the choice is saved per user and can be changed anytime. Full RTL in Arabic.
- One main action per screen, big buttons with icon + short label, clear colours for status (green/orange/red) plus an icon, never colour alone.
- Camera-first receipt capture on mobile; minimal typing (pick lists, pre-filled vehicle/date).
- Plain words, no jargon; every error says what to do next.
- Works on a phone (PWA) as well as desktop; Saudi date/number formats, SAR currency.

---

## Phase 0 — Design & sign-off (no code)
Goal: an approved design so Phase 1 can start. Exit: product owner signs off the design + open items decided.

| # | Task | Owner | Status |
|---|------|-------|--------|
| 0.1 | Review Phase 0 design (`docs/Phase0-Design.md`) | Mohammed | done |
| 0.2 | Decide the 7 open items in Phase0-Design §9 (time zone, finance review stages, resubmission restart, approve+pay same person, cookie vs JWT, odometer rule, retention) | Mohammed | done |
| 0.3 | Confirm with product owner: each user chooses their language (ar/en) and it is saved per user (`PreferredLanguage`); record as a new entry in `decisions.md` | Mohammed | done |
| 0.4 | Fix design-doc inconsistencies: repo path (`D:\CAR-MS` → this repo), "git init when code starts" (repo exists), make `decisions.md` the only decisions source | Iqra | done |
| 0.5 | UX design: screen list per role (Employee, Approver, Accountant, Admin, Management) + low-fidelity wireframes for the key screens, following the UX standard above | Iqra | done |
| 0.6 | Confirm initial permission catalog (§4.1) and seeded starter roles | Iqra | done |
| 0.7 | Test strategy: frameworks (backend xUnit + integration tests, frontend Vitest + React Testing Library), what must be tested (calculations, routing, access control, settlement), QA checklist per task | Iqra | done |
| 0.8 | Dev environment & conventions: pinned .NET 10 SDK (`global.json`), Node version, local SQL Server setup, branch/commit/PR rules, secrets handling | Iqra | done |
| 0.9 | Phase 1 acceptance criteria written per task (what the demo must show) | Iqra | done |
| 0.10 | Product owner sign-off on the Phase 0 design → unblocks Phase 1 | Mohammed | done |

## Phase 1 — Foundation (FR-001–009, FR-025)
Exit (BRD 17): admin can configure master data; permissions and assignment history work.

| # | Task | Owner | Status |
|---|------|-------|--------|
| 1.1 | Scaffold monorepo: `/backend` (.NET 10 layered: Api/Application/Domain/Infrastructure + test projects), `/frontend` (React + TS strict + AntD), build scripts, logging, error handling | Iqra | review |
| 1.2 | Database baseline: EF Core setup, table conventions (audit columns, RowVersion, UTC), first migration, `docs/updatedb.md` entry | Iqra | review |
| 1.3 | Identity & login: local accounts, password policy, lockout, session (per decision 0.2), rate limiting | Iqra | review |
| 1.4 | Permission + data-scope authorization on every endpoint; tests for access control | Iqra | review |
| 1.5 | Roles, permissions, user-role assignments with scope + dates (admin API + UI) | Iqra | review |
| 1.6 | Branches, departments, employees, vendors (API + UI) | Iqra | review |
| 1.7 | Vehicles, vehicle types, vehicle documents, dated assignments with history (no overwrite); tests for assignment rules | Iqra | review |
| 1.8 | Expense categories/subcategories (ar/en names, VAT default, policy version), system settings | Iqra | review |
| 1.9 | Append-only audit log for logins, role/permission changes, settings, master data | Iqra | review |
| 1.10 | App shell: language choice on first login, RTL, responsive layout, PWA manifest, simple navigation per role; Phase 1 QA + demo | Iqra | review |
| 1.11 | Company of a vehicle (Q61); import of vehicles, drivers and document dates from the Excel template (Q62) | Mohammed | review |
| 1.12 | Employee master from the HR list with permanent codes, vehicles from the Tamm export (Q63); page that links vehicles to drivers (Q64); vehicles follow their driver's branch (Q65); replaces the template of 1.11 | Mohammed | review |

## Phase 2 — Expense submission (FR-010–012)
Exit: both request types submit correctly with unique IDs and valid evidence.

| # | Task | Owner | Status |
|---|------|-------|--------|
| 2.1 | Secure file storage (outside web root, storage interface, type/size/content checks, authorized download) | Iqra | review |
| 2.2 | Reimbursement request: form, validations (amount > 0, no future date, vehicle authorized on date), drafts | Iqra | review |
| 2.3 | Advance request: estimated amount, expected date, quotation per policy | Iqra | review |
| 2.4 | Server-side VAT split from VAT-inclusive total (configurable rate) + tests | Iqra | review |
| 2.5 | Request numbering (`REQ-YYYY-000123`), category/policy snapshot, versions | Iqra | review |
| 2.6 | Duplicate invoice flag (supplier + invoice no. + date + amount + file hash), never silent | Iqra | review |
| 2.7 | Employee screens: camera-first receipt upload, "My requests" with clear status icons | Iqra | review |
| 2.8 | Phase 2 QA + demo | Iqra | review |
| 2.9 | Fixes from the review of 2026-12-26 (list below), before 3.2 starts | Iqra | review |
| 2.10 | A second admin confirms important roles and password resets (Q47), also when such a permission is added to an existing role (Q58), before go-live; design in PR #29 | Iqra | in-progress |

### 2.9 — what to fix
Found by Mohammed's review (all of 1.1 to 3.1, on the branch of 3.1). "Seen" = reproduced in the running app; "read" = from the code.
- [x] **Duplicates (Q48), seen:** two receipts with the same number, date and amount but no supplier are not marked (`DuplicateCheck.cs`, `ReceiptFacts.LooksLike`). Also when only one of the two has a supplier.
- [x] **Backup and own login (Q46), seen:** an admin can name themselves as a backup (`ApproverBackupService`) and link their own login to another employee (`UserService`), whose requests they then see.
- [x] **Vehicle under maintenance (Q50), seen:** refused at sending (`ExpenseRequestService.CheckCompleteAsync`).
- [x] **Quotation switch per category (Q55):** new column, so also `docs/updatedb.md`.
- [ ] **Second admin (Q47), now task 2.10, seen for roles, read for passwords:** one admin can make a second admin login and use it to give themselves Finance Manager. Larger; may be its own task, but before go-live.
- [x] **Downloads not in the activity log, read:** Phase0-Design 4.11 asks for it; opening a receipt or vehicle document writes no row.
- [x] **Small, seen:** on a phone in Arabic the filter labels of "My requests" are cut off, so the counts do not show.

### 2.10 — the agreed design (Q47)
- An admin gives a role that can approve, pay or administer: it is "Waiting" and has no effect until another admin confirms or refuses it. The admin who asked and the person who gets the role cannot confirm it.
- A password reset for someone who has such a role works the same way.
- If no second admin can sign in, someone with access to the server confirms it with a command, and that is logged.
- Other roles, such as Employee, work at once.

In PR #27 (3.1), before it is merged:
- [x] **Approver who cannot approve, seen:** a route accepts a role or a person without `expense.approve`, for example Accountant (Q11). Such a request would get stuck. Refuse it when saving; 3.2 must check it again at sending, because roles change later.
- [x] **Search for a person, seen:** typing a name in the step "One person" finds nothing. The `Select` in `WorkflowDrawer.tsx` searches the id; the label is not text.

For 3.4: check self-approval against the employee and also the login that made the request (`CreatedBy`), because a login can be linked to another employee later.

## Phase 3 — Approval workflow (FR-013–015)
Exit: correct route is applied; unauthorized/self-approval is blocked.

| # | Task | Owner | Status |
|---|------|-------|--------|
| 3.1 | Admin workflow builder: workflows, rules, steps (versioned); seed BRD thresholds as editable defaults (Q1) | Iqra | review |
| 3.2 | Routing engine + route snapshot at submission; tests at threshold boundaries | Iqra | review |
| 3.3 | Approve / reject / request correction / request information, mandatory remarks, append-only history | Iqra | review |
| 3.4 | Locked rules: no self-approval, scope check, re-route on material change after approval; tests | Iqra | review |
| 3.5 | Correction & resubmission flow (restart point per decision 0.2), version history | Iqra | review |
| 3.6 | Missing-invoice exception (Finance Manager permission, reason, audit); traffic-fine liability decision | Iqra | review |
| 3.7 | Approver screens: simple inbox, one-tap approve/reject with reason, duplicate/exception warnings | Iqra | review |
| 3.8 | Phase 3 QA + demo | Iqra | review |
| 3.9 | One person may not approve two steps of a request, also not as a backup (Q59); a fine the employee pays closes the request without payment (Q60); tests; update `docs/Phase3-Demo.md` | Iqra | todo |

## Phase 4 — Finance operations (FR-016–020)
Exit: payments and balances reconcile; no unapproved payment can be processed.

| # | Task | Owner | Status |
|---|------|-------|--------|
| 4.1 | Accountant work queue (all BRD 8.1 queues), finance review stage | — | todo |
| 4.2 | Payment transactions: 5 methods with their required proof, idempotency key | — | todo |
| 4.3 | Partial payments & allocations; approved / paid / outstanding computed; tests | — | todo |
| 4.4 | Cash collection confirmation by employee; difference → exception | — | todo |
| 4.5 | Payment adjustments (reason, authorized actor; originals untouched) | — | todo |
| 4.6 | Advance settlement lifecycle, reconciliation, returned balance, additional reimbursement; tests | — | todo |
| 4.7 | Separation of duties setting (approve vs pay) per decision 0.2 | — | todo |
| 4.8 | End-to-end financial + security test suite (BRD 18.2, 18.3) | — | todo |
| 4.9 | Phase 4 QA, UAT with real users, production readiness checklist (BRD 19) → **first production release** | — | todo |

## Phase 5 — Notifications (FR-021–022)
Exit: correct recipients notified; delivery failure never blocks workflow.

| # | Task | Owner | Status |
|---|------|-------|--------|
| 5.1 | In-app notifications (background queue after commit) | — | todo |
| 5.2 | Email channel | — | todo |
| 5.3 | WhatsApp Business Platform: templates (ar/en), opt-in, no amounts in text, secure link | — | todo |
| 5.4 | Delivery log, retries, failure handling | — | todo |
| 5.5 | Phase 5 QA + demo | — | todo |

## Phase 6 — Dashboards & reports (FR-023–024, FR-029)
Exit: reports match transactions and enforce access rules.

| # | Task | Owner | Status |
|---|------|-------|--------|
| 6.1 | Management dashboard (BRD 13.1) | — | todo |
| 6.2 | Role dashboards: accountant, employee | — | todo |
| 6.3 | The 12 BRD reports with filters, scoped to the viewer | — | todo |
| 6.4 | Excel and PDF exports (ar/en, same access rules) | — | todo |
| 6.5 | Report totals reconciled against source transactions (tests) | — | todo |
| 6.6 | Phase 6 QA + demo | — | todo |

## Phase 7 — Maintenance (FR-026–028)
Exit: reminders and maintenance records work for configured vehicles.

| # | Task | Owner | Status |
|---|------|-------|--------|
| 7.1 | Maintenance history (linked to expense requests) | — | todo |
| 7.2 | Maintenance plans: date and odometer intervals, configurable | — | todo |
| 7.3 | Reminders + vehicle document expiry alerts (Istimara, Fahas, insurance) | — | todo |
| 7.4 | Phase 7 QA + demo | — | todo |

## Phase 8 — Odoo integration (FR-030)
Exit: no duplicate sync; failures recoverable and reconciled.

| # | Task | Owner | Status |
|---|------|-------|--------|
| 8.1 | Accounting export interface + outbox table | — | todo |
| 8.2 | Odoo mapping (accounts, journals, vendors) | — | todo |
| 8.3 | Sync with retries, idempotency, reconciliation report | — | todo |
| 8.4 | Phase 8 QA + demo | — | todo |

---

## Questions for Mohammed
Big questions only (see `CLAUDE.md`). Format: date · task # · question · recommendation. Log the answer in `docs/decisions.md`, then remove the line.

None open (answered 2026-12-26: Q46 to Q57; 2026-12-28: Q58 to Q62; 2026-12-29: Q63, Q64).

## Handoff notes
<!-- Newest first. Format: YYYY-MM-DD · name · task # · done / next / open issues -->
- 2026-12-29 · Mohammed · 1.12 changed after a remark from Mohammed (Q65), same pull request (#38). A vehicle has no `BranchId`/`DepartmentId` any more: read them from the main driver through `VehicleAccess.MainDrivers()`, which also decides who sees the vehicle. This replaces what the note below says about choosing a branch per file and moving a vehicle or giving a reason. An admin of one branch can hand a vehicle to a driver of another branch and then no longer sees it; if they end the main driver without a new one, only an admin with full access sees the vehicle; and only an admin with full access can add vehicles. The company of a Tamm file is chosen once and then known by its MOI number (also on the page "Companies"). All tests pass (115 unit, 326 integration, 92 frontend); tried in the browser with invented files, in both languages on a desktop. Not checked: a phone. Next for Iqra: review, above all the access rule in `VehicleAccess.cs`.
- 2026-12-29 · Mohammed · 1.12 in review, built with Claude on top of 1.11 (Q63, Q64). "Load employee list" on Employees, "Load Tamm file" on Vehicles, new page "Vehicle drivers" (`/vehicle-drivers`, permission `vehicle.assign`). The template of 1.11 and its import are gone. 5 new columns and 1 sequence (`docs/updatedb.md`). Choices: gender and nationality in the list are not stored; companies, branches and departments that the list names and the system does not have are added, and shown before saving; an old list does not bring back someone who left; an older Istimara or Fahas date never replaces a newer one; a new vehicle needs a branch, department and type, asked once per file; a driver from another branch means moving the vehicle or giving a reason (Q45). All tests pass (115 unit, 324 integration, 90 frontend); tried in the browser with invented files, in both languages on a desktop. Not checked: a phone. Next for Iqra: review.
- 2026-12-28 · Mohammed · 1.11 in review, built with Claude on top of 2.10 (PR #36): page "Companies", company on every vehicle, and "Import from Excel" on the Vehicles page with the template to download. 1 new table and 1 new column (`docs/updatedb.md` on the branch). All tests pass (115 unit, 329 integration, 86 frontend); tried in the running app with 500 invented vehicles, in both languages on a desktop. Not checked: a phone. Next for Iqra: review the pull request, above all `BeginOrJoinAsync` in `SaveExtensions.cs`, which other services now use. Before the real import: fill in the template outside the repo (Q37).
- 2026-12-26 · Iqra · 2.10 in review (Q47). A role that can approve, pay or administer waits until another admin confirms or refuses it; so does a new password for a user with such a role (the old one works until then). Not the admin who asked, and not the person who gets it. The Users page shows what waits, the home tile how many. Without a second admin: the command `confirm-access` on the server (`docs/Dev-Environment.md`), logged. 4 new columns (`docs/updatedb.md`). Iqra's choices: `vendor.bank.manage` and the finance permissions count as "pay" (list in `docs/Permissions.md` 4a); an important role cannot be made longer, it is given again and confirmed; roles given before this change keep working. `RoleAssignmentQueries.InForce` is now the one place that says when a role counts: use it for anything that gives access. Good to know: an admin knows the temporary password they set, so the second admin should confirm a role for a new person only after that person chose their own password. Open: a permission added to a role that people already have (question for Mohammed). Tests: 101 unit, 292 integration, 83 frontend. Screens checked in English and Arabic at 390 and 1280 wide in a separate Chrome; not on a real phone. Next: review, demo.
- 2026-12-26 · Iqra · 3.8 in review: Phase 3 tested as a whole; the walk for Mohammed is `docs/Phase3-Demo.md`. New tests: every level decides only in its turn, at 2,000 / 2,000.01 / 5,000 / 5,000.01; an approver whose account was switched off is replaced when the admin names a backup; an advance goes through the same approval, with a correction. One fault found and fixed: on the last step of a returned request "Send" was a small button under a larger "Back" (only styling, so checked on the screen, not by an automated test). Good to know: when an approver leaves or loses the role while a request waits for them, it stays with them until the admin names a backup; nobody gets a warning yet (Phase 5 could add one). No database change. Tests: 101 unit, 275 integration, 80 frontend. Screens checked in English and Arabic at 390 and 1280 wide in a separate Chrome; not on a real phone. Next: review of the open pull requests, then the demo.
- 2026-12-26 · Iqra · 3.7 in review. New page "To approve" (`/to-approve`, permission `expense.approve`), with the number waiting on its home tile (Q30). Two lists: "Waiting for you" (oldest first, also as a backup) and "Decided by you" (newest first, 20 on a page). A request opens with the receipt (pictures shown, a PDF as a button), the details, the steps and the history. Approve is one tap; Reject, Send back and Ask need a reason. Warnings: no receipt (and whether approving allows it), a receipt that looks sent before, with the number, date, amount and status of the matching requests but no person's name (Q49), and an open question. A traffic fine asks first who pays. The approver sees what was sent, not a correction the employee is still making; opening a file is logged. Someone who decided about a request can still open it when a new route has no step for them, if their role still covers it. No database change. API: `GET /api/approvals`, `/decided`, `/{id}/attachments/{attachmentId}`. Tests: 101 unit, 269 integration, 80 frontend. Screens checked in English and Arabic at 390 and 1280 wide in a separate Chrome; not on a real phone. Not built: the read-only "Team requests" list of UX-Screens 2.3, which has no row on this board. Next: 3.8.
- 2026-12-26 · Iqra · 3.6 in review. Missing receipt (Q4, Q18): the employee switches on "I have no receipt" and says why. The route then always has a step for someone with `expense.approve.exception.invoice`: an existing step of the Finance Manager, or an extra last step when the route has none (for example up to SAR 500). Approving that step allows it; a backup needs the same permission; nobody allows their own. Without anyone who may allow it, the request cannot be sent. No receipt means no VAT and no receipt number (Q16). When the receipt is found in a correction, the exception ends; when it is lost, or the reason changes after the Finance Manager agreed, the Finance Manager is asked again. Traffic fine (Q3, Q26): the same kind of step for `finance.fine.decide`; who pays is decided with a reason (`DecideFine`), as often as needed until it is approved. "Being checked" and "The employee pays" cannot be approved. 7 columns on 3 tables (`docs/updatedb.md`). Also fixed from 3.3: the steps showed the email of an approver instead of the name. For 3.7: show the missing receipt with its reason, and the fine with its choice, before the approve button; the API gives both. Tests: 101 unit, 263 integration, 70 frontend pass; lint and build pass. Screens checked in English and Arabic at 390 and 1280, in a separate Chrome.
- 2026-12-26 · Iqra · 3.4 and 3.5 in review, together, because approving again after a change needs the correction. The employee corrects a request that was sent back (same form, with the reason on top) and sends it again under the same number; or answers a question with text and, if needed, a file (`/api/expense-requests/{id}/answer`). A change of the amount, vehicle or category starts the approval again at step 1, with a new route; anything else goes on at the step that sent it back (Q19). The change is measured against the version sent last. Earlier versions are kept and shown (`/versions`). A request that was sent once cannot be deleted. Only a question that is the last entry of the history can be answered, once; the approver may also decide without an answer. No new tables or columns; one constraint changed (`docs/updatedb.md`). For 3.6: a correction without a receipt is refused, like a first sending. For 3.7: the approver should see the earlier versions and the answer; the API for approvers gives the history, not yet the versions. Still open: when the only approver of a sent request leaves, and nothing important changed, the correction goes back to that same person (an admin names a backup). Seen on the way, not changed: uploads are limited to 60 a minute per internet address, so a whole office shares them; look at it before go-live. Tests: 99 unit, 253 integration, 67 frontend pass; lint and build pass. Screens checked in English and Arabic at 390 and 1280, in a separate Chrome.
- 2026-12-26 · Iqra · 3.3 in review: an approver can approve, reject, send back or ask (`/api/approvals/{id}` and `/decisions`); the last three need a reason. 1 new table that cannot be changed, 2 new columns (`docs/updatedb.md`). Rules: only an approver of the route who may still approve for that branch or department, or their active backup (Q14; the history says for whom), never the requester; steps go in order; a decision names the step it is for, so when two people decide at once only the first counts. An employee who moves to another branch does not take the request along. New statuses for the employee: "Being approved", "Please correct", "Approved", "Rejected"; "My requests" shows the decisions with their reasons. There is no screen for approvers yet (3.7). For 3.4: self-approval, the scope and the login that made the request are checked already; still to do are the re-route after a change and more tests. For 3.5: the employee can read "Please correct" and a question, but cannot change or answer yet; the returning step stays Active (Q19). For 3.7: a list of waiting requests, the content and the receipt for the approver. Open: what happens when the only approver of a sent request leaves (for now an admin names a backup). Tests: 99 unit, 242 integration, 64 frontend pass; lint and build pass. On this computer single tests timed out or lost the database connection when memory ran out, and passed when run again. Screens checked in English and Arabic at 390 and 1280, in a separate Chrome.
- 2026-12-26 · Iqra · 3.2 in review: when a request is sent, the server picks the route (lowest priority number that fits), works out who may approve each step and keeps it with the request; later changes of routes, roles or managers do not touch it. 3 new tables (`docs/updatedb.md`). Rules: branch and department are those of the employee; a condition on a category group also matches its items; an approver needs `expense.approve` with a scope that covers the employee's branch or department, and an active login. An approver's own request goes to the next level up, even if the amount alone would not need that level or a colleague has the same role; at the top level to their backup (Q14). When no route fits or a step has nobody, sending is refused and the draft is kept. So every department needs a manager with a login and the role Approver. The request status stays "Submitted"; approval statuses come with 3.3. For 3.3: check the permission again when someone approves; let an active backup act for an approver on leave; decide what happens when the only approver of a sent request leaves; requests sent before 3.2 have no route (development data only). Tests: 99 unit, 232 integration, 63 frontend pass; lint and build pass. The refusal was checked on screen in English and Arabic at 390 and 1280, in a separate Chrome. On a computer with little free memory run the frontend tests with `npx vitest run --maxWorkers=2`; with more workers some time out.
- 2026-12-26 · Iqra · 3.1 in review (PR #27): `main` merged in and both review points fixed. A route refuses a role without `expense.approve`, and a person who has no such role today; the lists offer only those who may approve. The search finds a person by name or email. Also fixed: the headings in the route form were too large. No new database changes. Tests: 77 unit, 219 integration, 60 frontend pass; lint and build pass. Screens checked in English and Arabic at 390 and 1280 in a separate Chrome without the extension; saving a route on screen is covered by tests only, and a real phone was not checked. For 3.2: check at sending that every step has someone who may approve (roles end or change, and managers are known only then). PR #29 (2.9) changes some of the same files: whichever is merged second needs `main` merged in first.
- 2026-12-26 · Iqra · 2.9 in review: all points of the list except the second admin (Q47), which is now task 2.10. 1 new column (`docs/updatedb.md`). Choices: an admin also cannot make their own backup period longer, or remove their own employee link; the price quote switch counts for the category itself, not for the items of a group, like "Needs a supplier"; the activity log says "File opened" with the request number or the plate, and leaves out vehicle photos, because the page shows them by itself. Tests: 84 unit, 221 integration, 60 frontend. The changed screens were checked in English and Arabic at 390 and 1280 wide, in a separate Chrome, because the "Iqra Developer Work" browser was not connected. Still open: a real phone (Q24). Next: Mohammed reviews the pull request; Iqra finishes PR #27.
- 2026-12-26 · Mohammed · review of PRs #7 to #26 with Claude: approved and merged into `main` through one pull request, because merging them one by one gave conflicts in this file only. All questions answered (Q46 to Q57). On the branch of 3.1: 77 unit, 218 integration and 59 frontend tests pass, lint and build pass, no known vulnerable packages. Checked in the running app: access rules, amounts, dates, file types; all admin pages in both languages at 390 and 1280 wide; the first two steps of a new expense in Arabic at 390. Not checked: a real phone, and the advance form and step 3 on screen. Tasks stay in `review` until the demo (Q36). Next for Iqra: 1) `git pull`, new branch for 2.9; 2) finish PR #27 (now on top of `main`) with its two points; 3) then 3.2. Next for Mohammed: demo with `docs/Phase1-Demo.md` and `docs/Phase2-Demo.md`. `feature/1.10-motion` stays paused and unmerged.
- 2026-12-25 · Iqra · 3.1 built and tested, browser check still to do: "Approval routes" under Administration (needs `admin.workflows.manage` with scope All). Every save makes a new version. "Standard approval" holds the BRD thresholds as editable defaults (Q1): Department manager, over 500 Finance Manager, over 2,000 General Manager, over 5,000 Authorized Executive. 3 new tables (`docs/updatedb.md`). Choices: a step is used when the amount is above its limit, a condition matches above its "from" and up to its "to"; one step must have no limit; each priority once among routes in use. Left out of Phase0-Design 4.6: the request type on the route itself (it is on the condition), step names and "IsRequired" (no rule says what an optional step does). For 3.2: a condition on a category group must also match its items; refuse sending when no route fits.
- 2026-12-25 · Iqra · 2.3 to 2.8 in review. Browser check: Iqra reported that everything is fine; Claude did not see the screens (no extension connected), and which languages and screen sizes were covered is not recorded. Camera on a real phone still to do (Q24). Next: Mohammed reviews PRs #19 to #26 in order with `docs/Phase2-Demo.md`; then Phase 3.
- 2026-12-25 · Iqra · 2.8 in progress: demo guide `docs/Phase2-Demo.md`; all tests pass (77 unit, 214 integration, 57 frontend); the employee flows were walked through the running API (drafts, refusals, VAT, number, duplicate mark, advance closed, no access to admin), with no fault found. Still open: the browser check of 2.3 to 2.7 (English and Arabic, desktop and phone); then fix what it finds and mark the pull requests ready.
- 2026-12-25 · Iqra · 2.7 built and tested, NOT seen in a browser yet: the draft form is three steps as in UX-Screens 3.2 (receipt, vehicle, date; amount; check and send), with "Take photo" on touch devices and "Choose receipt file"; step 3 saves the draft and shows the VAT the server worked out; "My requests" has a filter All / Not sent / Sent. No database changes. Left out: search in the list and more statuses (come with approval). Next: browser check of 2.3 to 2.7, then 2.8.
- 2026-12-25 · Iqra · 2.6 built and tested, browser check still to do: at send, a reimbursement is marked (`DuplicateSuspected`) when the receipt file is the same as in a sent request, or the supplier and receipt number are the same, or (unless the numbers differ) the supplier, date and amount. Nothing is refused. Receipt number and date are optional. Iqra's choice: they are asked once on the request, not per file as in Phase0-Design 4.4. 4 new columns (`docs/updatedb.md`). For 3.7 and 4.1: show which request it matches. 1 new question for Mohammed. Next: browser check of 2.3 to 2.6.
- 2026-12-25 · Iqra · 2.5 built and tested, browser check still to do: a number `REQ-year-000001` is given at send (reimbursement and advance share the count, by the company's year, without gaps); the category names and policy version are copied onto the request; what was sent is kept in `ExpenseRequestVersions`, which cannot be changed. 2 new tables, 5 new columns (`docs/updatedb.md`). Phase 3 resubmission keeps the number and adds version 2. Next: browser check of 2.3 to 2.5.
- 2026-12-25 · Iqra · 2.4 built and tested, browser check still to do: the server splits the total (Q4, Q16, Q17) on every save and again at send, with the rate of that moment, then keeps it. No VAT: rate empty, VAT 0. Advances are not split. 3 new columns (`docs/updatedb.md`). Choice: the split is shown on a sent request, not while typing. Next: browser check of 2.3 and 2.4, then their pull requests (2.3 on top of #20, 2.4 on top of 2.3).
- 2026-12-25 · Iqra · 2.3 built and tested, browser check still to do: "Ask for an advance" on "My requests" (estimated amount, expected day, purpose, optional price quote; no receipt, no VAT). No database changes. To send, "Highest advance" and "Days to settle" must both be set in Settings. Iqra's choice: the expected day is today or later. Other choices: the vehicle must be assigned on the expected day; the limit is per request; a price quote is stored as "Other file"; the expected day uses the same column as the expense date. For 2.4: an advance has no VAT split. 2 new questions for Mohammed above (quotation, limit). Next: browser check, then the pull request (on top of #20).
- 2026-12-25 · Iqra · 2.2 in review: "My requests" with reimbursement drafts and sending; 2 new tables (`docs/updatedb.md`). Iqra decided: a draft is saved without a receipt, which is required to send; 2.2 includes Send. Checks at send: vehicle, category, date (not future), amount above 0, remarks, supplier where the category asks, vehicle active and assigned to the employee on that day, receipt. A sent request cannot be changed. Choices: only the own requests are visible (scope viewing comes with approval); one `CategoryId` holds the chosen item (no separate subcategory column); files download through the request (`/api/expense-requests/{id}/attachments/{id}`). Not built yet: request number and category snapshot (2.5), VAT split (2.4), invoice number and date (2.6), camera-first screens (2.7), cancel after sending, missing-invoice exception (Phase 3). The odometer is stored but not compared with the last reading. 3 questions for Mohammed above.
- 2026-12-25 · Iqra · 2.1 in review: uploaded files are kept on disk under random names, outside the program; 1 new table and 2 new columns (`docs/updatedb.md`). Vehicle documents take a file, vehicles take a photo. PDF, JPG and PNG only, checked by content; largest size is a setting (20 MB, at most 25). Choices by Iqra: each file is downloaded through its own record (`/api/vehicles/{id}/documents/{id}/file`, `/api/vehicles/{id}/photo`) instead of the general `/files/{id}` of the design, so the record's own access rules apply; number ids like the other tables, not GUIDs; replaced files are kept; a replaced document takes no new file. Next: 2.2 attaches invoices the same way (`IFileStore`). Open: virus check (question above); if saving the record fails after the file is written, an unused file stays on disk.
- 2026-12-25 · Iqra · 1.10 in review: the first login asks for Arabic or English, before anything else; the choice is saved for the user (1 new column, `docs/updatedb.md`) and can be changed at the top of every page and in "My profile", which also shows the own name and roles. The login page starts in the language last used on that device. The menu and the home page are grouped (Fleet, Company, Administration) and show only what the user may open. App icons and a manifest, so it can be installed on a phone. New look, chosen by Iqra: white, forest green buttons, emerald highlights, soft shadows, a light glass effect on the top bar and login; animations stop for people who switched motion off. Rings and charts come with the dashboards (Phase 6). Not built: an admin setting the language of another user (`docs/UX-Screens.md` 2.5), because every user chooses it at the first login (Q21). Every page checked in a separate Chrome in English on a desktop and in Arabic on a phone. Still to do before release: camera and install on a real phone. Next: Mohammed reviews Phase 1 in order (PR #7 first) with `docs/Phase1-Demo.md`.
- 2026-12-25 · Iqra · 1.9 in review: the audit log ("Activity log" on the screen) and its table (`docs/updatedb.md`). Every save writes its log rows by itself, in the same transaction: both are saved, or neither. Logged: logins, failed logins with the reason, sign-outs, and all changes to users, roles, permissions, settings, categories, vehicles and other master data, with the old and new value. Never logged: passwords and full bank details (Q43: only the last 4 digits of an IBAN); a failed login keeps the typed email only when it looks like one, because people sometimes type their password there. The database refuses to change or delete a row. Reading needs `audit.view` with scope All. For go-live: the account of the program gets only the database role `fems_app`. Changes made before 1.9 are not in the log. Every screen checked in a separate Chrome in English and Arabic, on a desktop and a phone. Next: 1.10.
- 2026-12-25 · Iqra · 1.8 in review: screens for expense categories and settings; 1 new table (`docs/updatedb.md`). Choice by Iqra: the system starts with all categories of the BRD. Other choices: two levels only (main group and items); switching off a group also switches off its items; each real change raises the policy version; only an admin with scope All changes categories and settings. The advance limit and days start as "Not set yet" (Q2). The settings are saved but nothing uses them yet: VAT and advances come with Phase 2, the approve-and-pay block with Phase 4. Not built until Mohammed answers: default limit and extra approval per category; the VAT defaults may also change. The company time zone stays in `appsettings.json`. Fixed on the way: number boxes changed a wrong number quietly (VAT 150 became 100, also vehicle year and odometer); now they refuse it with a message. Every screen checked in a separate Chrome in English and Arabic, on a desktop and a phone. Next: 1.9.
- 2026-12-24 · Iqra · 1.7 in review: screens for vehicles (with drivers and documents), vehicle types and assignment types; 5 new tables (`docs/updatedb.md`). Choices by Iqra: the admin manages the assignment types, starting with Permanent, Temporary (needs a last day) and Pool; an assignment may start in the past, but then a reason is needed. Other choices: one main driver at a time; a vehicle that is still assigned cannot be disposed; the same plate is found with other spaces, capitals or Arabic digits; scope Own shows an employee the vehicles assigned to them today and changes nothing. Q44 and Q45 are followed. Files and the vehicle photo come with the file storage (2.1); the check "was the vehicle assigned on the expense date" with 2.2. A driver stopped with "End now" shows the day it happened, also for roles and backups; a new odometer reading needs a new day. Every screen checked in a separate, empty Chrome in English and Arabic, at phone width, and as a normal employee; not yet in the "Iqra Developer Work" browser, because its extension was not connected. **To check by Mohammed:** PRs #7 to #14, then 1.7. Next: 1.8. Q41, Q42 and the fixes of PRs #13 and #14 are in this branch too, through 1.5.
- 2026-12-24 · Iqra · 1.5 in review: screens for users and roles; a user gets roles for the company, a branch, a department or their own records, with a first and last day. "End now" stops a role at once and keeps it as history. Backup approvers can be named (Q14); they are used from Phase 3. Choices: the admin sets a temporary password and the user must choose their own at the first login, before that they can do nothing (also for a forgotten password); only an admin with scope All manages users and roles; the last full admin cannot be removed. Added 2026-12-25: an admin cannot give themselves a role or extend one (Q41), nor add permissions to a role they have or activate such a role (Q42); taking away is allowed. So `make-admin` is needed for two accounts (README). The fixes of PRs #13 and #14 are merged into this branch. New table `ApproverBackups` and three columns (`docs/updatedb.md`). Checked in the browser in English and Arabic and at phone width. **To check by Mohammed:** PRs #7 to #11, then 1.5, and the question above. Next: 1.7.
- 2026-12-24 · Iqra · 1.6 in review (built before 1.5, because giving a role for one branch needs the branches): screens for branches, departments, employees and vendors, with search, paging and deactivate; menu and home page by permission. All kinds of master data share one tested base (`MasterDataService`, `ResourcePage`). Choices: vendors belong to the whole company, so only an admin with scope All changes them; an IBAN's check digits and a Saudi VAT number's format are checked. New libraries: react-router and zod (both MIT). **To check by Mohammed:** PRs #7 to #11, in order. Next: 1.5.
- 2026-12-23 · Iqra · 1.4 in review: every endpoint names its permission with `[RequirePermission]`; one that forgets is refused for everyone. Permissions are read from the database at each request. `WhereInScope` limits lists and single records to the user's branch, department or own records; anything outside is "not found". New tables: `Permissions`, `Roles`, `RolePermissions`, `UserRoleAssignments` (`docs/updatedb.md`), with the 8 starter roles. `make-admin` command for the first admin (README). Tests also attack login and addresses with SQL injection. Branch and department limits are tested with test data until real records exist (1.6). **To check by Mohammed:** PRs #7, #8, #9, then 1.4. Next: 1.5.
- 2026-12-23 · Iqra · 1.3 in review: login with email and password, new table `Users` (`docs/updatedb.md`). Email only, no usernames (Iqra's choice; the acceptance list said "email or username"). Passwords: PBKDF2-HMAC-SHA512, 210,000 rounds, own salt. Lock after 5 wrong tries for 15 minutes, sign-out after 30 idle minutes, 20 login requests per minute per network address; all in the `Auth` section of `appsettings.json`. Every endpoint now needs a login unless marked otherwise. The first account is made with the `create-user` command (README). Fixed from 1.1: requests were missing from the log. **To check by Mohammed:** PRs #7, #8, then 1.3. Before production (4.9): keep the cookie encryption keys in a protected folder on the server, or every restart may sign people out. Next: 1.4.
- 2026-12-23 · Iqra · 1.2 in review: first migration `InitialBaseline` creates the database with one table, `SystemSettings` (see `docs/updatedb.md`). Every table gets number ids, who/when columns, UTC times and `RowVersion`, checked by tests on a real SQL Server (`Fems_Test`). **To check by Mohammed:** PR for 1.1 (#7) first, then the PR for 1.2, which builds on it. Iqra continues without waiting and collects the approvals. Demo: run the update command in `docs/updatedb.md`, open `Fems_Dev` in SSMS, look at `SystemSettings`. Next: 1.3.
- 2026-12-23 · Iqra · 1.1 in review: backend (4 layers, 2 test projects), frontend (Vite, React, AntD, Arabic/English with RTL), safe error answers with a support reference, daily JSON log that masks secrets, `check.ps1` and GitHub checks. No database changes. Choices: Vite, Serilog, FluentAssertions kept on 7.x (8.x needs a paid licence). The start page is temporary until 1.10. Demo: run both parts (README), switch language, press "Show a test error", find the reference in the log, stop the backend and press "Check again". Next: Mohammed's demo and PR approval, then 1.2.
- 2026-12-23 · Iqra · 1.1 claimed (in-progress). Next: scaffold backend (.NET 10 layered) and frontend (React + TS strict + AntD), build and test scripts, then QA and demo for Mohammed before done.
- 2026-12-23 · Mohammed · 0.8, 0.9, 0.10 done: PR #6 approved and merged, Phase 0 signed off (Q40). Phase 1 tasks set to todo. Next: Iqra claims 1.1 and starts; order 1.1 to 1.10, with a demo to Mohammed after each task (Q36). Open: none.
- 2026-12-23 · Iqra · 0.8, 0.9 reviewed (PR docs/0.8-0.9-review). Answers recorded in Dev-Environment.md: SQL Server 2025 Express + SSMS 2022 (2022-or-later rule), Node 24, npm bundled, DB names Fems_Dev/Fems_Test, branch and commit format, seed script. Phase1-Acceptance.md: 1.8 advance limit and deadline have no default (Q2). Phase 1 order confirmed: 1.1 to 1.10 in order. Next: Mohammed approves the PR; then Phase 0 sign-off (0.10), Phase 1 tasks set to todo, and 1.1 claimed.
- 2026-12-23 · Mohammed · 0.1, 0.4, 0.5, 0.7 done (Q39, Q40). Next: Iqra reviews 0.8 and 0.9; 0.10 then closes automatically and Phase 1 starts.
- 2026-12-23 · Mohammed · 0.8, 0.9 drafted (docs/Dev-Environment.md, docs/Phase1-Acceptance.md, global.json; decisions Q31–Q37). Next: Iqra reviews (see CLAUDE.md "Pending for Iqra"). Open: permission for vendor bank details.
- 2026-12-23 · Mohammed · 0.6 done: decisions Q25–Q30 settle all open design questions. Next: Iqra reviews PR #5; 0.8 and 0.9 status to confirm; then 0.1 and 0.10.
- 2026-12-23 · Mohammed · 0.2, 0.3 done: decisions Q11–Q24 logged and applied to the design, permissions, screens and test strategy. Open: 0.6 choices D1, D3, D5, D6 (docs/Permissions.md §0); category/amount approval limits (design §9); Employee home vs approver inbox (UX §4). Next: Iqra reviews the changes; 0.8 and 0.9 status to confirm.
- 2026-12-23 · Iqra · 0.7 in review: test strategy in docs/Testing-Strategy.md (xUnit + SQL Server integration tests, Vitest + RTL, Playwright from Phase 2, mandatory must-test list, QA checklist). Defaults chosen for 3 open questions, awaiting developer confirmation; open for Mohammed: VAT rounding rule (§7 item 4) and who does phone QA (item 5). 0.4, 0.5 and 0.6 still in review. Next: QA pass on 0.4/0.5, then Phase 0 sign-off by Mohammed (0.10).
- 2026-12-23 · Iqra · 0.6 in review: permission decisions D1–D6 applied in docs/Permissions.md (Iqra decision, pending Mohammed confirmation before logging in decisions.md). 0.4 and 0.5 still in review. Next: 0.7 after confirmation.
- 2026-12-21 · Iqra · board · Expanded board into per-phase tasks (old #1 → 0.1, #2 → 0.2, #3 → 1.1). Added UX standard and language-choice item (0.3, needs product-owner confirmation). Next: Phase 0 tasks.
- 2026-12-21 · Mohammed · setup · Repo created with shared context (CLAUDE.md, decisions log, task board). Next: finish Phase 0 review.
