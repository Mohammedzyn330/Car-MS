# FEMS — Permission catalog and starter roles (Phase 0, task 0.6)

Status: **CONFIRMED** by the product owner (decisions Q11–Q13, Q25–Q28). No code. Nothing here is implemented until Phase 0 sign-off.

Sources: `docs/Phase0-Design.md` §4.1 (catalog), BRD v1.0 §3, §6.3, §7, §8, §13, `docs/UX-Screens.md`, `docs/decisions.md` Q3, Q4, Q10, Q10b, Q11–Q16, Q18.

**How access works (decisions Q10 and Q10b):**
- Roles are **not** hardcoded. Admin can create, rename and deactivate roles, and edit which permissions each role has.
- The backend checks **permission keys**, never role names. Hiding a button in the frontend is not security.
- Locked in code, not editable: no self-approval, approval is not payment, no payment before approval, append-only audit trail.

---

## 0. Choices and the decisions that settle them

D1 = Q25, D2 = Q11, D3 = Q26, D4 = Q12, D5 = Q27, D6 = Q28.

| # | Question | Applied choice |
|---|---|---|
| D1 | One `expense.approve` key, or one per approval level? | **One key.** The approval level comes from the workflow configuration (Q10b), not from the permission. |
| D2 | Can Accountant approve by default? | **No** (confirmed, Q11). The Accountant verifies, pays and reconciles. |
| D3 | Who adjusts payments and decides traffic-fine liability? | **Finance Manager only.** Accountant records payments but does not adjust them or decide fine liability (separation of duties). |
| D4 | Can Management approve? | **Yes**, high-value requests only (confirmed, Q12). The amount limit comes from the workflow. |
| D5 | Seed the Finance Manager role now? | **Yes.** It is needed for the approval route and the missing-invoice rule. |
| D6 | Is the 30-key catalog final? | **Yes**, as the initial catalog. |

---

## 1. Permission catalog (31 keys)

| Module | Key | What it allows |
|---|---|---|
| Admin | `admin.users.manage` | Create users, set language, assign roles with scope and dates |
| Admin | `admin.roles.manage` | Create and rename roles, edit role permissions |
| Admin | `admin.masters.manage` | Branches, departments, employees, vendors |
| Admin | `admin.categories.manage` | Expense categories and subcategories |
| Admin | `admin.workflows.manage` | Build approval routes (versioned) |
| Admin | `admin.settings.manage` | Thresholds, VAT rate, advance limits and deadlines |
| Vendors | `vendor.bank.manage` | See and edit vendor bank details (Q39) |
| Vehicles | `vehicle.view` | See vehicles |
| Vehicles | `vehicle.manage` | Create and edit vehicles, change status |
| Vehicles | `vehicle.assign` | Create dated vehicle assignments |
| Expense | `expense.create` | Submit reimbursement and advance requests |
| Expense | `expense.view.own` | See own requests |
| Expense | `expense.view.scope` | See requests inside own branch, department or category scope |
| Expense | `expense.cancel.own` | Cancel own requests before approval |
| Approval | `expense.approve` | Approve, reject, request correction or information (within scope, amount authority and workflow level) |
| Approval | `expense.approve.exception.invoice` | Approve a missing-invoice exception (BRD §6.3, Q4) |
| Finance | `finance.queue.view` | See the accountant work queue |
| Finance | `finance.verify` | Verify approved requests before payment |
| Finance | `finance.payment.prepare` | Prepare a payment |
| Finance | `finance.payment.record` | Record a payment transaction with proof |
| Finance | `finance.payment.adjust` | Adjust a payment (original kept, reason required) |
| Finance | `finance.advance.reconcile` | Reconcile advances and settlements |
| Finance | `finance.fine.decide` | Decide traffic-fine liability (Q3) |
| Receipt | `payment.confirm.own` | Confirm own cash or reimbursement receipt |
| Reports | `report.view` | See reports (scoped to viewer) |
| Reports | `report.export` | Export Excel/PDF (same access rules) |
| Reports | `dashboard.management` | See management dashboard |
| Maintenance | `maintenance.view` | See maintenance history and reminders |
| Maintenance | `maintenance.manage` | Create maintenance plans and records |
| Maintenance | `vehicle.documents.manage` | Manage vehicle documents (Istimara, Fahas, insurance) |
| Audit | `audit.view` | Read the audit log |

---

## 2. Starter roles (seeded, editable by Admin)

### 2.1 Employee (BRD: Authorized Vehicle User)

| Permission | Given? |
|---|---|
| `vehicle.view` | Yes (only assigned vehicles, by scope) |
| `expense.create` | Yes |
| `expense.view.own` | Yes |
| `expense.cancel.own` | Yes |
| `payment.confirm.own` | Yes |
| `maintenance.view` | Yes (own vehicles) |
| Everything else | No |

### 2.2 Approver (BRD: Department Manager / Approver)

| Permission | Given? |
|---|---|
| `vehicle.view` | Yes (scope) |
| `expense.create` | Yes (they also submit; see UX-Screens §4 Q2) |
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
| `vendor.bank.manage` | Yes (Q39) |
| `expense.view.scope` | Yes |
| `expense.approve` | **No** (Q11) |
| `report.view`, `report.export` | Yes |
| `vehicle.view` | Yes |
| `finance.payment.adjust` | **No** (D3, Finance Manager only) |
| `finance.fine.decide` | **No** (D3, Finance Manager only) |

### 2.4 Admin (BRD: System Administrator)

| Permission | Given? |
|---|---|
| All `admin.*` (6 keys) | Yes |
| `vehicle.view`, `vehicle.manage`, `vehicle.assign`, `vehicle.documents.manage` | Yes |
| `maintenance.view`, `maintenance.manage` | Yes |
| `audit.view` | Yes |
| `report.view`, `report.export` | **No.** Reports include payment data. |
| Any `finance.*` | **No.** BRD §3: financial actions only if separately authorized. |
| `expense.approve` | No |

### 2.5 Management

| Permission | Given? |
|---|---|
| `dashboard.management` | Yes |
| `report.view`, `report.export` | Yes |
| `expense.view.scope` | Yes |
| `vehicle.view` | Yes |
| `expense.approve` | Yes, high-value requests only (Q12). Amount limit from workflow. |

---

## 3. Finance Manager (BRD role; seeded now per D5)

| Permission | Given? |
|---|---|
| `expense.approve` | Yes (finance approval step, within scope) |
| `expense.approve.exception.invoice` | Yes (only this role, BRD §6.3, Q4) |
| `expense.view.scope`, `report.view`, `report.export` | Yes |
| `vendor.bank.manage` | Yes (Q39) |
| `finance.queue.view` | Yes (needed to open the payments they adjust) |
| `finance.payment.adjust` | Yes (D3) |
| `finance.fine.decide` | Yes (D3) |

## 3a. General Manager and Authorized Executive (seeded, Q13)

Both are approval steps in the default route (BRD §7.1). Each starter role has the same permissions:

| Permission | Given? |
|---|---|
| `expense.approve` | Yes (their approval step, within scope) |
| `expense.view.scope` | Yes |
| `vehicle.view` | Yes |
| Everything else | No |

---

## 4. Security checks that must be tested (task 0.7 and Phase 1)

- Employee cannot call an approve or payment endpoint, even by typing the URL.
- Approver cannot approve their own request.
- Approver cannot approve outside their branch, department, category or amount.
- Accountant cannot approve a request.
- Accountant cannot pay a request that is not approved.
- The same user cannot approve and pay one request (setting on by default, Q15).
- Accountant cannot adjust a payment or decide traffic-fine liability.
- Admin without any `finance.*` permission cannot see payment records.
- Management cannot approve a request above its workflow amount limit.
- Changing a role's permissions takes effect on the next request.

---

## 4a. Roles that need a second admin (Q47)
A role with one of these permissions works only after another admin confirmed it, and so does a new password for a user
with such a role: every `admin.*`, `expense.approve`, `expense.approve.exception.invoice`, `finance.verify`,
`finance.payment.prepare`, `finance.payment.record`, `finance.payment.adjust`, `finance.advance.reconcile`,
`finance.fine.decide` and `vendor.bank.manage`. The list is `PermissionKeys.Important`.

## 5. Notes

The amount limit for Management approval comes from the workflow setting; no number is set here.
