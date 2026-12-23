# FEMS — Phase 1 acceptance criteria (Phase 0, task 0.9)

Status: **Reviewed by Iqra and approved by Mohammed (2026-12-23, PR #6).** Phase exit (BRD §17): admin can configure master data; permissions and assignment history work.

Each task is demonstrated to the product owner before it is marked `done` (Q36), using invented data (Q37). Every task also needs the QA checklist in `docs/Testing-Strategy.md` §6, including English and Arabic (RTL).

## 1.1 Project setup
- [ ] A fresh clone builds backend and frontend by following `docs/Dev-Environment.md`.
- [ ] One command each runs backend and frontend tests.
- [ ] TypeScript is strict; `any` fails the check.
- [ ] An error returns a safe message to the user and a detailed log entry, with no secrets in either.

## 1.2 Database baseline
- [ ] The first migration creates the database from empty.
- [ ] Tables have audit columns and `RowVersion`; times are stored in UTC.
- [ ] `docs/updatedb.md` has the entry.

## 1.3 Login (Q21, Q34, Q35)
- [ ] A correct email and password signs in. (Email only, no usernames: Iqra, 2026-12-23.)
- [ ] Two accounts cannot have the same email, also not with different capital letters.
- [ ] A password shorter than 8 characters, or without both letters and numbers, is refused.
- [ ] 5 wrong tries lock the account for 15 minutes; the message says what to do.
- [ ] 30 minutes without activity signs the user out.
- [ ] The session cookie is HttpOnly and secure.
- [ ] Repeated login requests are rate limited.
- [ ] A deactivated user cannot sign in.

## 1.4 Access control
- [ ] Not signed in → refused (401).
- [ ] Signed in without the permission → refused (403), even when calling the API directly.
- [ ] Permission but outside the branch or department scope → no data.
- [ ] Renaming a role changes nothing about access.

## 1.5 Roles and assignments
- [ ] Admin creates, renames and deactivates roles, and picks their permissions.
- [ ] Admin gives a user a role with a scope and start/end dates; an expired assignment gives no access.
- [ ] Starter roles and the 31 permissions exist as in `docs/Permissions.md`.
- [ ] Admin names a backup approver (Q14).

## 1.6 Branches, departments, employees, vendors
- [ ] Admin adds, edits, deactivates and searches each one; nothing is hard-deleted.
- [ ] Duplicate branch code, department code or employee number is refused.
- [ ] Lists are paged and searched on the server.
- [ ] Vendor bank details are seen and edited only with `vendor.bank.manage` (Accountant, Finance Manager); Admin cannot see them (Q39).

## 1.7 Vehicles and assignments
- [ ] Admin adds vehicles, types and documents (Istimara, Fahas, insurance) with expiry dates.
- [ ] Duplicate plate number (among vehicles not disposed) or VIN is refused.
- [ ] Two employees can be assigned to the same vehicle at the same time.
- [ ] The same employee cannot have two overlapping assignments for one vehicle.
- [ ] Ending or changing an assignment keeps the old record in history.
- [ ] Renewing a document keeps the old one.

## 1.8 Categories and settings
- [ ] Admin manages categories and subcategories with Arabic and English names and a VAT default (Q16).
- [ ] Changing a category raises its policy version.
- [ ] Settings (VAT rate, advance limit and deadline, approve-and-pay block) can be changed. The advance limit and deadline have no default; the admin must set them before advances can be submitted (Q2).

## 1.9 Audit log
- [ ] Logins, failed logins, role and permission changes, settings and master-data changes are recorded with who, when, old and new value.
- [ ] The application cannot edit or delete audit rows.
- [ ] Only users with `audit.view` can read it.

## 1.10 App shell
- [ ] First login asks Arabic or English; the choice is saved and can be changed.
- [ ] Arabic is fully right-to-left.
- [ ] Menus show only what the user may do (the server still checks).
- [ ] Works on a phone-sized screen (checked in the browser, Q24); camera and install checked once on a real phone before release.
