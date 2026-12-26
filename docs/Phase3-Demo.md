# FEMS — Phase 3 demo (task 3.8)

For Mohammed: one walk through the approval of expenses, with invented data only (Q37).
Exit of the phase (BRD 17): the correct route is applied; unauthorized approval and self-approval are blocked.
Setup is in `docs/Dev-Environment.md`; run the database command in `docs/updatedb.md` first.

You need these accounts. All names are invented.

| Account | Role | Also |
|---|---|---|
| Admin | Admin, scope All | |
| Employee | Employee | linked to an employee, with a vehicle assigned |
| Manager | Approver, scope: the department | linked to an employee who is the manager of that department |
| Finance | Finance Manager, scope All | |
| Backup | Approver, scope: the department | |

A role that can approve, pay or administer works only after a second admin confirms it on the Users page (Q47).
For step 5 also a General Manager and an Authorized Executive, both with scope All. Have two receipt files ready.

| # | Do this | You should see | Task |
|---|---|---|---|
| 1 | Admin: Approval routes | "Standard approval": department manager; above 500 also Finance; above 2,000 also the General Manager; above 5,000 also the Executive | 3.1 |
| 2 | Employee: send an expense of 500.00. Manager: home page | "To approve" shows how many wait | 3.2, 3.7 |
| 3 | Manager: open it and press Approve | The receipt and all details, then "Approved": one level is enough | 3.3, 3.7 |
| 4 | Employee: send 500.01. Manager approves. Finance approves | After the manager it is "Being approved"; Finance sees it only then; after Finance "Approved" | 3.2, 3.3 |
| 5 | The same with 5,000.01 | Four levels, one after the other | 3.2 |
| 6 | Manager: reject a request without a reason, then with one | The button stays off until there is a reason; the employee reads it | 3.3 |
| 7 | Manager: "Ask a question". Employee: answer, with a file if you like | The request stays at its step; the manager sees the answer | 3.3, 3.5 |
| 8 | Finance: "Send back" a request the manager approved. Employee: change only the text, send again | Same number; it goes on at Finance; the manager is not asked again (Q19) | 3.5 |
| 9 | The same, but change the amount | It starts again at the manager; the earlier version is kept | 3.4, 3.5 |
| 10 | Manager: send an own expense | It goes to Finance; the manager cannot see it under "To approve" (Q14) | 3.4 |
| 11 | Admin: Users → the manager → add a backup for today. Backup: approve a request | The history says who approved, and for whom | 3.3 |
| 12 | Employee: send an expense with "I have no receipt" and a reason | The manager sees a warning; Finance must also allow it, also for a small amount (Q18) | 3.6 |
| 13 | Employee: send a traffic fine. Finance: open it | First "Who pays the fine?"; Approve works only after "The company pays" (Q3) | 3.6 |
| 14 | Employee: send the same receipt twice. Manager: open the second | "Receipt sent before?" with the number of the other request, without a name (Q49) | 3.7 |
| 15 | Admin: change a limit in the route, while a request waits | The waiting request keeps its old route; a new one takes the new route | 3.1, 3.2 |
| 16 | Admin: Activity log | Every decision, with who and when | 3.3 |
| 17 | Choose Arabic, and a phone width, and repeat steps 2, 3 and 7 | Right-to-left, all words in Arabic, nothing cut off | 3.7 |

Not in Phase 3: payment, receipt of the money and settlement of advances (Phase 4), messages to approvers (Phase 5).

Still to decide by Mohammed (see "Questions for Mohammed" in `docs/TASKS.md`): whether one person may approve two
steps of the same request, and what happens when the employee has to pay a fine.
