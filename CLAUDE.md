# FEMS — Fleet Expense & Management System (shared project context)

This file is read automatically by every developer's Claude Code. It is the single source of truth
for project context. Keep it short; put details in `docs/`.

## Team & collaboration protocol (for humans and Claude)
- Two people, each working with their own Claude Code, coordinating through this repo.
- **Roles (Q38):** Iqra does the development and handles all day-to-day choices. Mohammed is the product owner and checks the results.
- Before starting work: `git pull`, then read `docs/TASKS.md` and `docs/decisions.md`.
- Claim a task in `docs/TASKS.md` (set owner + status) and push that change BEFORE coding, so nobody duplicates work.
- When finishing or pausing: update the task's status and add a short handoff note (what's done, what's next, open issues), then commit + push.
- New business decision confirmed by the product owner → append to `docs/decisions.md` (dated, numbered). Never silently change a past decision; add a new entry that supersedes it.
- Work on a feature branch, open a PR into `main`; the other developer approves it before merge. Don't push directly to `main` except docs/task-board updates.
- On every task, ask Iqra relevant development and business-logic questions, one at a time, with a recommended answer.
- **Small questions** (code structure, naming, libraries, screen layout, validation messages, tests, bug fixes):
  Iqra and their Claude decide. Don't send them to Mohammed. Follow the BRD and decisions log, and note notable choices in the handoff note.
- **Big questions go to Mohammed** before building the affected part: money, VAT or payment rules; who may approve, pay or see data;
  changing a logged decision; adding, dropping or postponing a feature; anything that costs money, touches real data or
  goes to production. If the BRD and decisions log don't settle one of these, don't guess.
  Add it, with a recommendation, under "Questions for Mohammed" in `docs/TASKS.md`, push it, tell Iqra, and continue with other work.
- Database changes: whenever a table or column is added/changed/removed, tell the developer exactly which
  tables/columns changed, and log it in `docs/updatedb.md` in the same commit (date + developer, tables/columns
  with types and nullability, EF Core migration name + apply command, reason + TASKS.md item).

## Source documents
- `FEMS_BRD_Functional_Specification_v1.0.pdf` (18 pages, v1.0) — the spec. Text extract: `pdftotext -layout` (Git Bash).
- `docs/Phase0-Design.md` — Phase 0 design (approved 2026-12-23, Q40).
- `docs/decisions.md` — confirmed decisions log.
- `docs/TASKS.md` — shared task board.
- `docs/Dev-Environment.md` — tool versions, database, secrets, git rules.
- `docs/Phase1-Acceptance.md` — what each Phase 1 demo must show.
- `docs/updatedb.md` — database change log (read it after `git pull`, then run the migrations).

## Stack (BRD 16.1)
React + Ant Design; ASP.NET Core Web API (.NET 10 LTS, decision Q31); SQL Server; EF Core; ASP.NET Identity (local accounts);
IIS + HTTPS; SAR currency only; PWA; English + Arabic from day one (RTL ready, English default).
Monorepo layout: `/backend`, `/frontend`, `/docs`.

## Core rules (never break)
- Authorization enforced in the backend, permission-based (not role-name-based).
- Separate status fields: Request / Payment / Advance-settlement.
- Money as `decimal`. Audit log is append-only.
- Approval route is snapshotted at submission.
- No hardcoded thresholds/limits/rates — all configurable settings.
- No self-approval. Approval ≠ payment ≠ acknowledgement. No payment before approval.
- WhatsApp never counts as proof of payment.

## Phases
1 Foundation · 2 Expense submission · 3 Approval workflow · 4 Finance ops · 5 Notifications ·
6 Dashboards/reports · 7 Maintenance · 8 Odoo integration. First production release = phases 1–4.
Current status: **Phase 1 (Foundation). Phase 0 signed off on 2026-12-23 (Q40).**

## Guardrails (BRD Appendix B)
- Don't invent tables, roles or thresholds.
- One milestone at a time; demo + test before moving to the next.
- No TypeScript `any`.
- Tests required for calculations, approval routing, access control and advance settlement.
