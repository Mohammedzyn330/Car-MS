# FEMS — Confirmed decisions log

Append new decisions at the bottom (date + number). To change one, add a new entry that supersedes it.

- **Q1 (2026-12-20):** Seed BRD approval thresholds as editable defaults (1–500 Dept Mgr; 501–2000 +Finance Mgr; 2001–5000 +General Mgr; >5000 +Authorized Executive). Must stay configurable, never hardcoded.
- **Q2 (2026-12-20):** Advance max amount and settlement deadline = configurable settings, no defaults; overdue-restriction off until management decides.
- **Q3 (2026-12-20):** Traffic fines = separate category; liability decided case by case (company cost / employee liability / under investigation) by an authorized user.
- **Q4 (2026-12-20):** VAT 15% as a configurable rate; employee enters VAT-inclusive total, server splits taxable/VAT; missing-invoice exception approvable only by Finance Manager (reason + audit mandatory).
- **Q5 (2026-12-20):** Phase 0 = design docs only, no code until approved. Then build Phase 1 stepwise. Tooling: .NET 8 SDK, SQL Server, Node.js.
- **Q6 (2026-12-20):** Files stored in a protected server folder outside web root, metadata in SQL, served via an authorized download endpoint, behind a storage interface.
- **Q7 (2026-12-20):** ASP.NET Identity local accounts.
- **Q8 (2026-12-20):** Monorepo (`/backend`, `/frontend`, `/docs`).
- **Q9 (2026-12-20):** English + Arabic from day one, RTL ready, English default.
- **Q10 (2026-12-20):** Roles are NOT fixed. Admin can create/rename roles, assign permissions per role, grant roles to users, and build/edit approval workflows from the UI. The 7 BRD roles are seeded only as editable starter data. Backend checks are permission-based; system-protected rules remain (e.g. no self-approval).
- **Q10b (2026-12-20):** Admin-built workflows are flexible (steps/order/amounts/conditions/approvers), but core safety rules are locked in code: no self-approval, audit trail, route snapshot, approval ≠ payment, no payment before approval.
