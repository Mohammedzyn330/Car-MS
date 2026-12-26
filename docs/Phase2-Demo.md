# FEMS — Phase 2 demo (task 2.8)

For Mohammed: one walk through expense submission, with invented data only (Q37).
Setup is in `docs/Dev-Environment.md`; run the database command in `docs/updatedb.md` first.

You need two accounts: an **admin** (scope All) and an **employee** (role Employee, linked to an employee record,
with a vehicle assigned). Since task 3.2 a request is only sent when someone can approve it: give the department of
the employee a manager who has a login and the role Approver (scope: that department), and stay at or below SAR 500,
or also give someone the role Finance Manager. Have one receipt file ready (PDF, JPG or PNG).

| # | Do this | You should see | Task |
|---|---|---|---|
| 1 | Employee: My requests → New expense | Step 1 of 3. On a phone: "Take photo" and "Choose receipt file" | 2.7 |
| 2 | Press "Save for later" with nothing filled in | A request "Not sent yet" in the list | 2.2 |
| 3 | Continue it: add the receipt, vehicle and date; Next; category, amount 230.50, receipt number; Next | Step 3 shows 200.43 without VAT and 30.07 VAT (rate 15%) | 2.4, 2.7 |
| 4 | Write what it was for and send | The status is "Sent" with a number `REQ-year-000001` or higher | 2.2, 2.5 |
| 5 | Open the sent request | Everything is shown; nothing can be changed | 2.2 |
| 6 | Make a second expense with the same receipt file and send it | It is sent, and marked "Will be checked" | 2.6 |
| 7 | Try a date in the future, and an amount of 0 | Refused with a message at the field | 2.2 |
| 8 | Ask for an advance while the two advance settings are empty | It can be saved, not sent | 2.3 |
| 9 | Admin: Settings → set "Highest advance" and "Days to settle an advance" | Saved | 2.3 |
| 10 | Employee: send the advance, then one above the highest amount | The first is sent; the second is refused | 2.3 |
| 11 | Use the filter "Not sent yet" and "Sent" | Only those requests | 2.7 |
| 12 | Choose Arabic and repeat steps 1 to 3 | Right-to-left, all words in Arabic | 2.7 |
| 13 | Sign in as another employee | None of the first employee's requests | 2.2 |
| 14 | Send two expenses with the same receipt number and amount, without a supplier, with different files | The second is marked "Will be checked" | 2.9 |
| 15 | Admin: set the vehicle to "Under maintenance". Employee: send an expense for it | It is sent | 2.9 |
| 16 | Admin: Expense categories → switch on "Price quote needed for an advance". Employee: send an advance without a quote | Refused, and led back to step 1 | 2.9 |
| 17 | Admin: Activity log → "File opened" | Who opened which receipt or document | 2.9 |

Not in Phase 2: approval and correction (Phase 3), payments and advance settlement (Phase 4).

Before the first release: check the camera on a real phone (Q24) and the virus check of uploaded files.
