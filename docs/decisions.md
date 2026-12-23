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
- **Q11 (2026-12-23):** Accountant does not approve requests; they verify, pay and reconcile. (BRD §3)
- **Q12 (2026-12-23):** Management can approve high-value requests; the amount limit comes from the workflow settings. (Product-owner choice; BRD §3 lists Management as read-only by default.)
- **Q13 (2026-12-23):** General Manager and Authorized Executive each get a seeded starter role with approve and view permissions.
- **Q14 (2026-12-23):** A request from an approver (own request) goes to the next level up. Admin names a backup approver for leave and for the top approver's own requests.
- **Q15 (2026-12-23):** The same user cannot approve and pay one request: the setting is ON by default.
- **Q16 (2026-12-23):** Supersedes part of Q4: a "no VAT" option exists; VAT is split only when the invoice has VAT, with the default taken from the category. 15% stays the configurable rate.
- **Q17 (2026-12-23):** VAT is rounded half-up to 2 decimals, once per request; taxable + VAT = total.
- **Q18 (2026-12-23):** An invoice is required for every reimbursement; only the Finance Manager can approve a missing-invoice exception (Q4).
- **Q19 (2026-12-23):** After correction, approval restarts at step 1 if amount, vehicle or category changed; otherwise at the step that returned it.
- **Q20 (2026-12-23):** Finance review has its own status field, separate from request status.
- **Q21 (2026-12-23):** Time zone Asia/Riyadh; secure HttpOnly cookie sessions; odometer optional; each user picks Arabic or English at first login (saved per user).
- **Q22 (2026-12-23):** Invoices and audit logs are kept forever.
- **Q23 (2026-12-23):** All five payment methods are built; Admin can switch off unused ones.
- **Q24 (2026-12-23):** Claude checks mobile screens itself using a phone-sized view in the browser.
- **Q25 (2026-12-23):** One `expense.approve` permission; the approval level comes from the workflow configuration.
- **Q26 (2026-12-23):** Only the Finance Manager adjusts payments and decides traffic-fine liability.
- **Q27 (2026-12-23):** A Finance Manager starter role is seeded.
- **Q28 (2026-12-23):** The 30-key permission catalog is the initial catalog; keys can be added later.
- **Q29 (2026-12-23):** No per-person category or amount limits; approval routes (amount, branch, department, category) decide who approves.
- **Q30 (2026-12-23):** Users who also approve get one home screen: the employee home plus a "To approve" button with the waiting count.
