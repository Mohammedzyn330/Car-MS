# FEMS — UX screen list and low-fidelity wireframes (Phase 0, task 0.5)

Status: **DRAFT for review** (owner: Iqra). No code. Nothing here is implemented until the product owner signs off Phase 0.

Sources: BRD v1.0 §3 (roles), §6 (requests), §7 (approval), §8 (accountant/payments), §9 (advance settlement), §11 (notifications), §13 (dashboards), §15.4 (usability). Business rules are not invented here. Where the BRD is silent, the item is marked **[OPEN]**.

Roles are **editable from the UI** (decision Q10). The five roles below are the **starter roles** that the seed data will create. Each screen is gated by a **permission** on the backend, not by the role name. Hiding a menu item is not authorization.

---

## 1. Standards that apply to every screen

From the UX standard on `docs/TASKS.md`, plus BRD §15.4:

- **Language:** first login asks Arabic or English. The choice is saved per user and changeable anytime. Arabic is full RTL (mirrored layout, right-aligned forms).
- **One main action per screen**, as a big button with an icon and a short label (for example "Add receipt").
- **Status** always shows colour **and** an icon and a word: green check = done/approved, orange clock = waiting, red cross = rejected/failed. Never colour alone.
- **Plain words**, no jargon. Every error says what to do next.
- **Receipts:** camera-first on phones. Pick lists for vehicle, category and date. Minimal typing.
- **Phone first (PWA)**, with a full desktop layout. Lists are searchable.
- **Formats:** dates and numbers in Saudi style, currency **SAR**, VAT shown separately.
- **Sensitive data:** notifications (WhatsApp, email) never show amounts or invoice details. They open a secure link that asks the user to log in first.

---

## 2. Screen list by role

Column "BRD" gives the source section. Items marked **[OPEN]** are questions in §4.

### 2.1 Shared (all roles)

| Screen | Purpose | BRD |
|---|---|---|
| Login | Sign in with a local account. Lockout message in plain words. | §3, Q7 |
| Language choice (first login) | Pick Arabic or English. | Q9, UX |
| My profile | Change language, see own role and name. | §4.1 |
| Notifications list | In-app notices; tap to open the related request. | §11 |
| Secure link landing | Requires login before any detail is shown. | §11.2 |

### 2.2 Employee (BRD: Authorized Vehicle User)

| Screen | Purpose | BRD |
|---|---|---|
| Home | Four big buttons: New expense, My requests, Corrections to do, Ready for collection. | §13.2 |
| My vehicles | Vehicles I am authorized for today (only active assignments). | §4.4 |
| New reimbursement | Camera-first receipt, vehicle, category, date (not future), amount (VAT-inclusive), remarks. Save as draft or submit. | §6.1–6.3 |
| New advance | Estimated amount, expected date, purpose, quotation upload. | §6.1B |
| Drafts | Edit or delete my own drafts. | §6.3 |
| My requests | List with status icon + word for each request. Filter by status. | §10.1 |
| Request detail | Status, amounts, attachments, approval trail, remarks. | §7.3 |
| Correction screen | Edit a request marked "Correction required" and resubmit (new version kept). | §6.3, §7.2 |
| Confirm cash received | Confirm the amount I actually received; difference goes to accountant. | §8.5 |
| Acknowledge receipt | Confirm reimbursement received where applicable. | §6.1A |
| My advances | Open advances, their due dates, and **settlement submission** (actual expenses + invoices). | §9 |
| Maintenance reminders | Read-only: reminders and document expiry for my vehicles. | §12.2–12.3, §13.2 |

### 2.3 Approver (BRD: Department Manager / Approver)

| Screen | Purpose | BRD |
|---|---|---|
| Approval inbox | Requests waiting for my action, oldest first, with a warning icon for duplicates or exceptions. | §7.2, §3 |
| Approval detail | Invoice view, amount, vehicle, remarks. Buttons: **Approve**, **Reject** (reason mandatory), **Request correction** (instructions mandatory), **Request information**. | §7.2 |
| My decisions | History of what I approved or rejected, with timestamps. | §7.3 |
| Team requests (read-only) | Requests inside my branch/department scope. | §3, §7.2 |

Approver can only act inside their branch, department, category and amount authority. Requester cannot approve their own request (screen does not show the buttons, and the backend also blocks it).

### 2.4 Accountant

| Screen | Purpose | BRD |
|---|---|---|
| Work queue (tabs) | One tab per BRD queue: Approved reimbursements awaiting finance review · Approved advances awaiting payment · Under finance verification · Payments ready for collection · Awaiting employee acknowledgement · Partially paid · Outstanding advances and settlements. | §8.1 |
| Request verification | Check invoice, amount and vehicle authorization, then move to next step. | §8.1 |
| Record payment | Choose method (cash, bank transfer, direct vendor, company card, petty cash). Each method shows only its required fields and proof upload. | §8.2–8.3, §8.6 |
| Partial payments | Show approved amount, paid so far, outstanding. Block payments above the payable amount. | §8.4 |
| Cash handover | Record who hands the money over and when; employee is notified. | §8.5 |
| Exceptions | Differences between prepared and confirmed cash; duplicate flags. | §8.5, §6.3 |
| Advance and settlement | Issue advance; reconcile actual expenses; show returned balance or additional reimbursement. Separate from ordinary reimbursement. | §9 |
| Accountant dashboard | Approved requests, payments to prepare, ready for collection, unpaid, outstanding advances, exceptions. | §13.2 |

### 2.5 Admin (BRD: System Administrator)

| Screen | Purpose | BRD |
|---|---|---|
| Users | Create users, set language, assign roles with scope and dates. | §3, §4.1, Q10 |
| Roles and permissions | Create/rename roles, pick permissions per role. Seed roles are editable. | Q10 |
| Approval workflows | Build amount-based routes, steps and approvers. Core safety rules shown as locked. | §7.1, Q10b |
| Branches and departments | Master data list and edit. | §4 |
| Employees | Master data: ID, name, department, branch, job title, mobile, email, status, reporting manager, WhatsApp consent. | §4.1 |
| Vendors | Master data: suppliers and workshops. | §4 |
| Vehicles and types | Vehicle master, status (active, maintenance, unavailable, inactive, disposed). | §4.2–4.3 |
| Vehicle assignments | Dated assignments per vehicle and employee. Old records are never overwritten. | §4.4 |
| Vehicle documents | Istimara, Fahas, insurance: expiry dates and files. | §12.3 |
| Expense categories | Categories and subcategories, invoice rule, active flag. | §5 |
| System settings | Approval thresholds, VAT rate, advance limits and deadlines. All editable, none hardcoded. | Q1, Q2, Q4 |
| Audit log (read-only) | Logins, role and permission changes, settings, master data. | §15 |

### 2.6 Management (read-only by default)

| Screen | Purpose | BRD |
|---|---|---|
| Management dashboard | Vehicles, total and monthly spend, pending and approved-unpaid, outstanding advances, spend by category, branch, department and vehicle, trends. | §13.1 |
| Escalated requests | High-value or exceptional requests to approve. | §7.1, §3 |
| Reports | List of the 12 BRD reports, each with filters and export (Excel/PDF, same access rules). | §13.3 |

---

## 3. Low-fidelity wireframes (key screens)

Boxes show layout only. Final colours and fonts come later.

### 3.1 Employee home (phone)

```
+-------------------------------------+
|  FEMS                    [EN | AR]  |
|  Hello, Ahmed                       |
+-------------------------------------+
|                                     |
|  +-------------------------------+  |
|  |   [camera]                    |  |
|  |   NEW EXPENSE                 |  |
|  |   Take photo of receipt       |  |
|  +-------------------------------+  |
|                                     |
|  +--------------+ +--------------+  |
|  | [list]       | | [!] Fix it   |  |
|  | My requests  | | 2 corrections|  |
|  +--------------+ +--------------+  |
|  +--------------+ +--------------+  |
|  | [cash]       | | [car]        |  |
|  | Ready to get | | My vehicles  |  |
|  | 1 payment    | |              |  |
|  +--------------+ +--------------+  |
|                                     |
|  [home] [requests] [bell] [me]      |
+-------------------------------------+
```

### 3.2 New reimbursement (phone, camera-first)

```
+-------------------------------------+
|  < Back          New expense        |
+-------------------------------------+
|  Step 1 of 3: Receipt               |
|                                     |
|  +-------------------------------+  |
|  |                               |  |
|  |   [ camera preview ]          |  |
|  |                               |  |
|  +-------------------------------+  |
|  [ Take photo ]   [ Choose file ]   |
|                                     |
|  Vehicle:   [ Toyota Hilux 1234 v ] |
|  Date:      [ 22/12/2026        ]   |
|                                     |
|            [ NEXT >>> ]             |
+-------------------------------------+
```

Step 2 is category and amount (VAT split is shown by the server after the total is entered). Step 3 is remarks and a review screen. Save draft is always available.

### 3.3 My requests (phone)

```
+-------------------------------------+
|  My requests          [ search ]    |
|  [All] [Waiting] [Fix] [Paid]       |
+-------------------------------------+
|  REQ-2026-000123                    |
|  (clock) Waiting for approval       |
|  Fuel - SAR 250                     |
|  -------------------------------     |
|  REQ-2026-000118                    |
|  (!) Correction needed              |
|  Tyre repair - SAR 90               |
|  -------------------------------     |
|  REQ-2026-000101                    |
|  (check) Paid                       |
|  Parking - SAR 35                   |
+-------------------------------------+
```

### 3.4 Approval detail (desktop, approver)

```
+-------------------------------------------------------------+
|  < Inbox    REQ-2026-000123   Waiting for you               |
+---------------------------+---------------------------------+
|  INVOICE (preview)        |  Employee: Ahmed (Riyadh)        |
|  +---------------------+  |  Vehicle:  Toyota Hilux 1234     |
|  |                     |  |  Category: Fuel                  |
|  |   [ invoice image ] |  |  Date:     21/12/2026            |
|  |                     |  |  Total:    SAR 250.00           |
|  |                     |  |  VAT 15%:  SAR 32.61 (incl.)    |
|  +---------------------+  |  Remarks:  Fuel for site visit   |
|  (!) Possible duplicate   |                                 |
|      - check before OK    |                                 |
+---------------------------+---------------------------------+
|  [ APPROVE ]  [ REJECT ]  [ ASK FOR FIX ]  [ ASK INFO ]     |
|  Reason is required for reject / fix / ask info.            |
+-------------------------------------------------------------+
```

### 3.5 Accountant: record payment (desktop)

```
+-------------------------------------------------------------+
|  < Queue    REQ-2026-000123   Approved - ready to pay       |
+-------------------------------------------------------------+
|  Approved amount: SAR 250.00   Paid so far: SAR 0.00         |
|  Still to pay:    SAR 250.00                                 |
|                                                             |
|  How is it paid?                                            |
|  ( ) Cash   (o) Bank transfer   ( ) Vendor   ( ) Card  ( ) Petty cash |
|                                                             |
|  Bank transfer fields                                       |
|  Reference: [ ____________ ]   Date: [ 22/12/2026 ]         |
|  Amount:    [ 250.00 SAR  ]                                 |
|  Proof:     [ Upload transfer proof ]  (required)           |
|                                                             |
|  [ SAVE PAYMENT ]          Note: WhatsApp is not proof.     |
+-------------------------------------------------------------+
```

### 3.6 Admin: approval workflow builder (desktop)

```
+-------------------------------------------------------------+
|  Approval route: Amount 501 - 2,000 SAR                     |
+-------------------------------------------------------------+
|  Step 1  [ Department Manager  v ]   Amount from [ 1   ]    |
|  Step 2  [ Finance Manager     v ]   Amount to   [ 2000 ]   |
|  [ + Add step ]                                             |
|                                                             |
|  Locked (system rules, cannot change):                      |
|  (lock) No self-approval   (lock) Approval is not payment   |
|  (lock) No payment before approval                          |
|                                                             |
|  [ SAVE AS NEW VERSION ]     Old requests keep their route. |
+-------------------------------------------------------------+
```

Note: the thresholds above are the BRD's illustrative examples. They are seeded as editable defaults (Q1), not approved policy.

---

## 4. Open questions for the product owner (Mohammed)

These block a final screen list. Please answer before Phase 0 sign-off.

1. **Finance Manager, General Manager and Authorized Executive** appear in the approval route (BRD §7.1) but are not in the five roles of task 0.5. Should they each get a starter role with an approver screen? **[OPEN]**
2. **Department Manager submits and approves.** Should one person see both the Employee home and the Approver inbox, or should they switch between them? **[OPEN]**
3. **Management access:** read-only only, or can Management approve escalated requests on screen (§7.1 says approval is needed for high amounts)? **[OPEN]**
4. **Payment methods on screen:** do you want all five methods visible, or only the ones the company uses? **[OPEN]**
5. **Employee language:** confirm each user picks Arabic or English on first login (task 0.3) before I finalise the first-login screen. **[OPEN]**

---

## 5. Next steps

- Wait for answers to §4, then update this doc (this doc is a design, so decisions go to `docs/decisions.md` first).
- Wireframes for the remaining screens (Accountant queue, Admin users, Management dashboard) after the screen list is approved.
- Task 0.5 moves to `done` only after Mohammed reviews this file.
