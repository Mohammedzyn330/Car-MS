# FEMS — Permission catalog and starter roles (Phase 0, task 0.6)

Status: **DRAFT for review** (owner: Iqra). No code. Nothing here is implemented until the product owner signs off Phase 0.

Sources: `docs/Phase0-Design.md` §4.1 (catalog), BRD v1.0 §3 (roles and access principles), §7.2 (approval rules), §8 (accountant), §13 (dashboards), `docs/UX-Screens.md` (screens per role), `docs/decisions.md` Q10 and Q10b.

**How access works (from decisions Q10 and Q10b):**
- Roles are **not** hardcoded. Admin can create, rename and deactivate roles, and edit which permissions each role has.
- The backend checks **permission keys**, never role names. Hiding a button in the frontend is not security.
- Locked in code, not editable: no self-approval, approval is not payment, no payment before approval, audit trail is append-only.

Items marked **[OPEN]** need Mohammed's decision (they match the open questions in `docs/UX-Screens.md` §4).

---

## 1. Permission catalog

32 keys from Phase0-Design §4.1. Confirmed as the initial set. Descriptions added for clarity.

| Module | Key | What it allows |
|---|---|---|
| Admin | `admin.users.manage` | Create users, set language, assign roles with scope and dates |
| Admin | `admin.roles.manage` | Create and rename roles, edit role permissions |
| Admin | `admin.masters.manage` | Branches, departments, employees, vendors |
| Admin | `admin.categories.manage` | Expense categories and subcategories |
| Admin | `admin.workflows.manage` | Build approval routes (versioned) |
| Admin | `admin.settings.manage` | Thresholds, VAT rate, advance limits and deadlines |
| Vehicles | `vehicle.view` | See vehicles |
| Vehicles | `vehicle.manage` | Create and edit vehicles, change status |
| Vehicles | `vehicle.assign` | Create dated vehicle assignments |
| Expense | `expense.create` | Submit reimbursement and advance requests |
| Expense | `expense.view.own` | See own requests |
| Expense | `expense.view.scope` | See requests inside own branch, department or category scope |
| Expense | `expense.cancel.own` | Cancel own requests before approval |
| Approval | `expense.approve` | Approve, reject, request correction or information (within scope and amount authority) |
| Approval | `expense.approve.exception.invoice` | Approve a missing-invoice exception (BRD §6.3, Q4) |
| Finance | `finance.queue.view` | See the accountant work queue |
| Finance | `finance.verify` | Verify approved requests before payment |
| Finance | `finance.payment.prepare` | Prepare a payment |
| Finance | `finance.payment.record` | Record a payment transaction with proof |
| Finance | `finance.payment.adjust` | Adjust a payment (original kept, reason required) |
| Finance | `finance.advance.reconcile` | Reconcile advances and settlements |
| Finance | `finance.fine.decide` | Decide traffic-fine liability (Q3) |
| Receipt | `payment.confirm.own` | Confirm own cash receipt or reimbursement receipt |
| Reports | `report.view` | See reports (scoped to viewer) |
| Reports | `report.export` | Export Excel/PDF (same access rules) |
| Reports | `dashboard.management` | See management dashboard |
| Maintenance | `maintenance.view` | See maintenance history and reminders |
| Maintenance | `maintenance.manage` | Create maintenance plans and records |
| Maintenance | `vehicle.documents.manage` | Manage vehicle documents (Istimara, Fahas, insurance) |
| Audit | `audit.view` | Read the audit log |

**Question on the catalog:** Is `expense.approve` enough, or do you want separate keys per approval level (department, finance, general manager, executive)? The BRD approval route (§7.1) has four levels. Right now the level comes from the workflow configuration, not the permission. **[OPEN]**

---

## 2. Starter roles (seeded, editable)

These are the BRD roles. They are starting data only. Admin can change them.

### 2.1 Employee (BRD: Authorized Vehicle User)

| Permission | Given? |
|---|---|
| `vehicle.view` | Yes (only assigned vehicles, by scope) |
| `expense.create` | Yes |
| `expense.view.own` | Yes |
| `expense.cancel.own` | Yes |
| `payment.confirm.own` | Yes (cash receipt, reimbursement receipt) |
| `maintenance.view` | Yes (own vehicles) |
| Everything else | No |

### 2.2 Approver (BRD: Department Manager / Approver)

| Permission | Given? |
|---|---|
| `vehicle.view` | Yes (scope) |
| `expense.create` | Yes (they also submit, see UX §4 Q2) |
| `expense.view.own` | Yes |
| `expense.view.scope` | Yes |
| `expense.approve` | Yes (within branch, department, category and amount authority) |
| `maintenance.view` | Yes (scope) |
| `payment.confirm.own` | Yes |
| Everything else | No |

### 2.3 Accountant

| Permission | Given? |
|---|---|
| `finance.queue.view` | Yes |
| `finance.verify` | Yes |
| `finance.payment.prepare` | Yes |
| `finance.payment.record` | Yes |
| `finance.advance.reconcile` | Yes |
| `expense.view.scope` | Yes |
| `expense.approve` | **[OPEN]** BRD §3 says accountant can "approve, reject, request correction", so default Yes, within scope. No self-approval is always enforced. |
| `report.view` | Yes |
| `report.export` | Yes |
| `vehicle.view` | Yes |
| `finance.payment.adjust` | **[OPEN]** Recommended No by default; needs an authorized user |
| `finance.fine.decide` | **[OPEN]** BRD Q3: "authorized user", not specified |

### 2.4 Admin (BRD: System Administrator)

| Permission | Given? |
|---|---|
| All `admin.*` (6 keys) | Yes |
| `vehicle.view`, `vehicle.manage`, `vehicle.assign`, `vehicle.documents.manage` | Yes |
| `maintenance.view`, `maintenance.manage` | Yes |
| `audit.view` | Yes |
| `report.view` | Yes |
| Any `finance.*` | **No.** BRD §3: financial actions only if separately authorized. |
| `expense.approve` | No |

### 2.5 Management

| Permission | Given? |
|---|---|
| `dashboard.management` | Yes |
| `report.view`, `report.export` | Yes |
| `expense.view.scope` | Yes |
| `vehicle.view` | Yes |
| `expense.approve` | **[OPEN]** Q3 in UX §4: escalated and high-value requests. Default No (read-only) until decided. |

---

## 3. BRD role not in the five starters

### 3.1 Finance Manager

BRD §7.1 has a Finance Manager approval step, and §6.3 says only the Finance Manager can approve a missing-invoice exception.

| Permission | Given? |
|---|---|
| `expense.approve` | Yes (finance approval step, within scope) |
| `expense.approve.exception.invoice` | Yes (only this role, per BRD §6.3 and Q4) |
| `expense.view.scope`, `report.view`, `report.export` | Yes |
| `finance.payment.adjust` | **[OPEN]** |
| `finance.fine.decide` | **[OPEN]** |

**Open:** should Finance Manager be a seeded role now, or added later? (UX §4 Q1.) **[OPEN]**

General Manager and Authorized Executive (BRD §7.1) are approval steps. Their roles are **not** drafted here until Mohammed confirms them.

---

## 4. Security checks that must be tested (task 0.7 and Phase 1)

- Employee cannot call an approve or payment endpoint, even by typing the URL.
- Approver cannot approve their own request.
- Approver cannot approve outside their branch, department, category or amount.
- Accountant cannot pay a request that is not approved.
- Admin without any `finance.*` permission cannot see payment records.
- Changing a role's permissions takes effect on the next request.

---

## 5. Decisions needed from Mohammed

1. Approval permissions: one `expense.approve` key, or per-level keys? (§1)
2. Accountant approval rights by default: Yes or No? (§2.3)
3. Who can adjust payments and decide traffic-fine liability? (§2.3, §3.1)
4. Management: read-only or can approve escalated requests? (§2.5)
5. Should Finance Manager be a seeded role now? (§3.1)
6. Are the 32 keys in §1 the final catalog?

After these answers, task 0.6 moves to `review`, then to `done` after Mohammed signs it off.
