# FEMS — Fleet Expense & Management System (shared project context)

This file is read automatically by every developer's Claude Code. It is the single source of truth
for project context. Keep it short; put details in `docs/`.

## Team & collaboration protocol (for humans and Claude)
- Two developers, each working with their own Claude Code, coordinating through this repo.
- Before starting work: `git pull`, then read `docs/TASKS.md` and `docs/decisions.md`.
- Claim a task in `docs/TASKS.md` (set owner + status) and push that change BEFORE coding, so nobody duplicates work.
- When finishing or pausing: update the task's status and add a short handoff note (what's done, what's next, open issues), then commit + push.
- New business decision confirmed by the product owner → append to `docs/decisions.md` (dated, numbered). Never silently change a past decision; add a new entry that supersedes it.
- Work on a feature branch, open a PR into `main`. Don't push directly to `main` except docs/task-board updates.
- Ask the user before implementing anything that the BRD or decisions log doesn't settle.
- On every task, ask the developer relevant development and business-logic questions before/while implementing.
- Database changes: whenever a table or column is added/changed/removed, tell the developer exactly which
  tables/columns changed, and log it in `docs/updatedb.md` in the same commit (date + developer, tables/columns
  with types and nullability, EF Core migration name + apply command, reason + TASKS.md item).

## Source documents
- `FEMS_BRD_Functional_Specification_v1.0.pdf` (18 pages, v1.0) — the spec. Text extract: `pdftotext -layout` (Git Bash).
- `docs/Phase0-Design.md` — Phase 0 design (draft, awaiting review; open items in section 9).
- `docs/decisions.md` — confirmed decisions log.
- `docs/TASKS.md` — shared task board.
- `docs/updatedb.md` — database change log (read it after `git pull`, then run the migrations).

## Stack (BRD 16.1)
React + Ant Design; ASP.NET Core Web API (.NET 8+); SQL Server; EF Core; ASP.NET Identity (local accounts);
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
Current status: **Phase 0 (design only) — no code until the design is approved.**

## Guardrails (BRD Appendix B)
- Don't invent tables, roles or thresholds.
- One milestone at a time; demo + test before moving to the next.
- No TypeScript `any`.
- Tests required for calculations, approval routing, access control and advance settlement.
