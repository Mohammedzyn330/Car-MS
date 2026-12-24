# FEMS — Phase 1 demo (task 1.10)

For Mohammed: one walk through everything built in Phase 1, with invented data only (Q37).
What each task must show is in `docs/Phase1-Acceptance.md`. Setup is in `docs/Dev-Environment.md`.

You need two accounts: an **admin** (scope All) and an **employee** with a branch.

| # | Do this | You should see | Task |
|---|---|---|---|
| 1 | Sign in as admin with a wrong password, then the right one | A plain message, then the first page | 1.3 |
| 2 | First login: choose Arabic | The whole system turns right-to-left | 1.10 |
| 3 | Change back to English at the top, sign out and in | Your last choice is remembered | 1.10 |
| 4 | Branches, Departments, Employees, Vendors: add one of each | It is in the list; the same code twice is refused | 1.6 |
| 5 | Open a vendor as admin | No bank details (Q39) | 1.6 |
| 6 | Vehicle types, then Vehicles: add a vehicle | The same plate twice is refused | 1.7 |
| 7 | Vehicle → Drivers: add a driver, then end it | The old driver stays in the history | 1.7 |
| 8 | Vehicle → Documents: add an insurance, then renew it | The old document is kept | 1.7 |
| 9 | Expense categories: change a VAT default | The policy version goes up | 1.8 |
| 10 | Settings: enter VAT 150 | It is refused with a message | 1.8 |
| 11 | Users: add the employee's account; give a role with a branch and a last day | The user must choose an own password at the first login | 1.5 |
| 12 | Sign in as the employee, on a phone or a narrow window | A short menu with only what they may do | 1.4, 1.10 |
| 13 | As admin: Activity log | Every step above, with who, when, old and new value | 1.9 |

After the demo, set the approved tasks to `done` in `docs/TASKS.md`. Three questions wait there under "Questions for Mohammed".

Before the first release: check the camera and the installation on a real phone (Q24).
