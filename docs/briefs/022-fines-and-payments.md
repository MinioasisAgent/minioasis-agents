- **Access:** Level 1
- **Last Updated:** 2026-12-28

# 022 — Fines and payments

- **Status:** built
- **Size:** risky. The feature records money in Koha, and Koha accepts a repeated payment, so a lost answer followed by a second press could record one payment twice; part 5 says how the backend prevents that.
- **Changes data in Koha:** yes
- **Changed on 2026-12-27:** staff confirm a waiver by typing "confirm" (brief 014, part 2, step 7) (part 2, step 5).
- **Changed on 2026-12-28:** "Charges" shows the dates of the loan that a charge comes from (part 2, step 8; part 3, rule 9; decision 12). The change only reads from Koha.
- **Changed again on 2026-12-28:** rule 9 finds a charge's loan by Koha's `checkout_id` and `old_checkout_id`, and by date only when both are empty and one loan fits (part 3, rule 9). The change only reads from Koha.
- **Related briefs:** 003 (the enrolment fee and its payment), 004 (the fine per day of a patron type), 007 (a patron who owes money cannot borrow), 008 (Koha charges the overdue fine at the return), 017 and 020 (the patron's page and its summary card), 021 (the "Renew" tab).

The Koha behavior in this brief comes from Koha's source at `v26.11.00` (`Koha/REST/V1/Patrons/Account.pm`, `Koha/Account.pm`, `Koha/Account/Line.pm`, `C4/Circulation.pm`) and from the test Koha on 2026-12-11.

## 1. Goal

Staff see on the patron's page what the patron owes and an estimate of the fines that late books still on loan will bring, take payment of the whole amount, waive a single charge, and see the charges, payments, and waivers of the past. Staff never need Koha for a patron's money.

## 2. What staff do and see

Amounts are shown with two decimal places and no currency sign, as in brief 004. Dates use `YYYY-MM-DD`.

1. **The summary card** of brief 020 gains two rows after "Group". "Owes" shows the amount in red, such as "5.00", or "Nothing" when the patron owes nothing. "Late books" shows "About 2.00 so far" when a book on loan is overdue, and "None" otherwise. Until the amounts arrive the values are empty. If they cannot be loaded, both rows show "Not available" and the rest of the page works.
2. **A "Fines" tab** beside "Check out" (brief 017, step 10) and "Renew" (brief 021). Its label is "Fines" when the patron owes nothing, and "Fines (5.00)" otherwise.
3. **Paying.** At the top of the tab is the line "Owes: 5.00" and the button "Pay 5.00". The button is shown only when the patron owes more than 0. Pressing it opens the dialog "Take payment" with the text "Record a payment of 5.00 from {first name} {last name}? This pays every charge below that is owed." and the buttons "Record payment" and "Cancel". While the request is in progress, the dialog shows "Recording…", and further presses do nothing (`FE-007`).
4. **Paid.** The dialog closes, the tab says "Payment of 5.00 recorded.", and the summary card, the tab label, and both tables are loaded again.
5. **Waiving.** Each charge that is still owed has the button "Waive" in its last column. Pressing it opens the dialog "Waive charge" with the text "Waive {owed} for {charge}? The patron will not have to pay it.", where {charge} is the Charge column of step 8, followed by " for {title}" when the charge names a book, and the buttons "Waive" and "Cancel". Staff confirm by typing as brief 014, part 2, step 7, says. While the request is in progress, the dialog shows "Waiving…". When it succeeds, the dialog closes, the tab says "Charge of {owed} waived.", and the page loads the amounts again as in step 4.
6. **Refused.** For a 400, 404, or 409 answer (part 3), the dialog closes, the tab shows the answer's title and detail, and the page loads the amounts again, so that staff see what Koha now holds.
7. **Failure.** When Koha fails, times out, or cannot be reached, the dialog closes, and the tab shows the failure as brief 003, part 2, step 9, defines it, then: "The payment may have been recorded. Wait one minute, then check the charges below before you try again." (for a waiver: "The charge may have been waived. Wait one minute, …"). The page loads the amounts again at once and again after one minute, and hides "Pay" and every "Waive" during that minute. Part 5 says why.
8. **"Charges"** is a table of every charge of the patron: Date, Charge, Book, Checked out, Due, Checked in, Amount, Owed, and the column of step 5. Charges that are still owed come first, the largest owed amount first; then the settled charges, newest first. Charge is the kind of charge: "Overdue fine", "Lost book", "Enrolment fee", "Membership renewal fee", "Processing fee", "Rental fee", or "Other charge". Book is "{title} ({barcode})" when the charge names a book, and "—" otherwise or when the book was deleted. Checked out, Due, and Checked in are the dates of the loan that the charge comes from (rule 9), as `YYYY-MM-DD` in the library's time. Checked in is empty while the book is still on loan. All three are empty for a charge that comes from no loan, such as an enrolment fee. Owed is the amount still owed, or "Settled" when it is 0. With no charges the tab shows "No charges."
9. **"Payments and waivers"** is a table below "Charges": Date, Kind ("Payment", "Waiver", or "Other credit"), and Amount, newest first. With none, it shows "No payments or waivers."
10. **"Late books not yet returned"** is a table below "Payments and waivers", shown only when a book on loan was due before today: Book, Due date, Days late, and Fine so far, the most overdue first. Below it is the line "These amounts are estimates. Koha charges the fine when the book is returned." Days Late does not count the days when the library is closed. Late books are not part of "Owes" and cannot be paid before the return.
11. **Paging.** The tables of steps 8 and 9 are paged as `FE-008` says, and every table of the tab has the column handles of `FE-009`, each with its own "Previous" and "Next". A payment or waiver returns both tables to page 1.
12. **Loading.** If a table cannot be loaded, it shows the failure as brief 003, part 2, step 9, defines it, with "Try again"; the other parts of the tab still work. While the amount owed is not known, "Pay" is not shown.
13. **A payment that Koha has not applied.** If the patron has credit that Koha has not set against a charge, the tab shows above "Pay" the warning "This patron has {amount} of credit that Koha has not set against the charges. Tell the maintainer." and does not show "Pay" or "Waive". Part 5 says how this can happen.
14. When the sign-in has expired, `FE-004` applies.

Brief 003, part 2, step 4, changes: when the payment of the enrolment fee was not confirmed, the warning ends with "Check the patron's Fines tab." in place of "Tell the maintainer."

## 3. The API and the rules

| Method | Route | Success | Operation | Used by |
| --- | --- | --- | --- | --- |
| GET | `/api/v1/patrons/{id}/fines` | 200 | `getPatronFines` | Steps 1 to 3, 10, and 13 |
| GET | `/api/v1/patrons/{id}/fines/charges` | 200 | `listPatronCharges` | Step 8 |
| GET | `/api/v1/patrons/{id}/fines/credits` | 200 | `listPatronCredits` | Step 9 |
| POST | `/api/v1/patrons/{id}/fines/payment` | 204 | `payFines` | Steps 3 and 4 |
| POST | `/api/v1/patrons/{id}/fines/charges/{chargeId}/waiver` | 204 | `waiveCharge` | Step 5 |

`getPatronFines` returns the amount owed, the unapplied credit, and the late books with their estimates and total. The two lists take `page` and `pageSize` and return a page with its total (`FE-008`, `EX-014`). `payFines` takes the amount that staff saw on the button. `waiveCharge` has no body. `contracts/minioasis.openapi.json` holds the fields. `Charge` gains the required field `loan`: `null`, or an object with `checkoutDate` and `dueDate` (dates and times) and `checkinDate` (a date and time, or `null` while the book is on loan); the build of the change of 2026-12-28 commits it to the contract first.

| Situation | Status | Code | Title / detail shown to staff |
| --- | --- | --- | --- |
| The patron id is not valid. | 400 | `patrons.invalid_identifier` | As in brief 003. |
| The charge id is not a valid Koha number (brief 001, part 3). | 400 | `fines.invalid_identifier` | "Invalid charge identifier" / "The charge identifier must be a valid positive identifier." |
| `page` or `pageSize` is not valid. | 400 | `fines.invalid_page` | As `patrons.invalid_page` of brief 016. |
| The body of `payFines` is not a JSON object with a number `amount` above 0 and with at most two decimal places, or the content type is not `application/json`. | 400 | `invalid_request` | "Invalid request" / "The request is not in the form that Minioasis expects." |
| Koha has no such patron, or the patron is the service account. | 404 | `patrons.not_found` | As in brief 003. |
| The patron has no charge with this number. | 404 | `fines.charge_not_found` | "Charge not found" / "This patron has no such charge." |
| The patron owes nothing. | 409 | `fines.nothing_owed` | "Nothing owed" / "This patron owes nothing." |
| The amount owed is not the amount sent. | 409 | `fines.amount_changed` | "Amount changed" / "This patron now owes {amount}. Check the charges and pay again." |
| The charge owes nothing. | 409 | `fines.already_settled` | "Already settled" / "This charge has already been paid or waived." |
| The patron has unapplied credit. | 409 | `fines.unapplied_credit` | "Credit not applied" / the warning of step 13. |
| Koha fails, times out, or cannot be reached. | As in brief 001 | | Masked, with the trace identifier. |

**Koha requests,** each with the 10-second time limit of brief 001: `GET /patrons/{id}` and `GET /patron_categories` (read, for rule 1), `GET /patrons/{id}/account` (read), `GET /checkouts` of the patron (read), and, only when a loan is late, `GET /circulation_rules` with `effective` and the patron's category and `GET /sysprefs` for `FinesIncludeGracePeriod`, taking the row whose name is exactly that, and `GET /libraries/{library_id}/closed_dates` for the library of `MINIOASIS_KOHA_LIBRARY_ID` (read, for the estimate), `GET /patrons/{id}/account/debits` and `/credits` with `_page`, `_per_page`, and `_order_by` (read), `GET /items` for the books that a page of charges names (read), `GET /checkouts` of the patron for those books, once for the loans still out and once with `checked_in` for the returned ones (read, for rule 9), `GET /patrons/{id}/account/debits/{debit_id}` (read), and `POST /patrons/{id}/account/credits` (write).

**Patron data.** The answers hold amounts, dates, and titles, and no personal data beyond the patron number. Nothing about a payment is logged except the patron number, the charge number, and the trace identifier.

**Rules the backend enforces:**

1. Every route reads the patron first and answers 404 `patrons.not_found` for a patron who does not exist or whose category type is "Staff", as brief 009, rule 4, does.
2. The backend checks a request in this order: the request itself (400), the patron (rule 1), the charge (rule 5), the unapplied credit (rule 3), then the amount or the settled charge (rules 4 and 5). The amount owed is Koha's `outstanding_debits.total`, and the unapplied credit is Koha's `outstanding_credits.total` as a positive number, both rounded to two decimal places.
3. `payFines` and `waiveCharge` read the account immediately before the write, and refuse with `fines.unapplied_credit` when the unapplied credit is above 0. They write nothing then.
4. `payFines` compares the amount sent with the amount owed, both in cents. It answers `fines.nothing_owed` when the amount owed is 0, and `fines.amount_changed` when they differ. Otherwise it sends exactly one `POST .../account/credits` with a body of exactly three properties, `credit_type` `PAYMENT`, `amount`, and `library_id` (the setting `MINIOASIS_KOHA_LIBRARY_ID` of brief 003), so that Koha applies the payment to every owed charge.
5. `waiveCharge` reads the charge with `GET /patrons/{id}/account/debits/{chargeId}`, which Koha answers only for the patron's own charges. A 404 from Koha, which covers a charge of another patron, a credit, and an unknown number, answers `fines.charge_not_found`; a charge whose owed amount is 0 answers `fines.already_settled`. Otherwise it sends exactly one `POST .../account/credits` with a body of exactly four properties: `credit_type` `WRITEOFF`, `amount`, which is the charge's owed amount, `account_lines_ids`, which holds only that charge, and `library_id` as in rule 4. The build's test Koha checks confirm that Koha answers 404 for another patron's charge and for a credit.
6. The backend never sends `payment_type`, `cash_register_id`, `date`, `description`, or `note`, and never sends a credit of another type.
7. **The estimate** of a late book follows Koha's `C4::Overdues::CalcFine` at `v26.11.00` with the effective rules of the patron's category for all libraries and item types (brief 004): a loan is late when its due date is before today, both dates taken in the UTC offset of Koha's due date-time, as brief 007, rule 7, does. Days late is the number of calendar days from the due date to today, minus each closed day from the due date to today, both included, as Koha's `Koha::Library::Calendar`, `days_between`, counts them when `finesCalendar` is `noFinesWhenClosed` (`koha-config.md`, section 9). The closed days come from Koha's `closed_dates`, which allows at most 365 days in one request, so for an older due date only the last 365 days are checked; if days late minus `firstremind` (the grace period) is not above 0, or `chargeperiod` is empty or 0, the estimate is 0; otherwise the units are days late when `FinesIncludeGracePeriod` is on and days late minus `firstremind` when it is off, the charge periods are units divided by `chargeperiod`, rounded up when `chargeperiod_charge_at` is 1 and down otherwise, the estimate is charge periods times `fine`, and it is at most `overduefinescap` when that is above 0. Rules for a single library or item type do not exist (`koha-config.md`, section 3), and the fine unit is days. The total is the sum of the estimates. The estimate ignores recalls, `cap_fine_to_replacement_price`, and `MaxFine`.
8. `listPatronCharges` orders by owed amount, largest first, then by date, newest first, then by account line number, highest first, in Koha (`EX-014`); `listPatronCredits` orders by date, then account line number, both newest first. It maps Koha's debit type to the kind of step 8: `OVERDUE`, `LOST`, `ACCOUNT`, `ACCOUNT_RENEW`, `PROCESSING`, and every type that starts with `RENT`; every other type is "other". `listPatronCredits` maps `PAYMENT` to payment, `WRITEOFF` and `FORGIVEN` to waiver, and every other type to other.
9. **The loan of a charge.** Koha records the loan of a charge in two fields of the debit: `checkout_id` while the loan is still out, and `old_checkout_id` once the book is checked in, when Koha empties `checkout_id` (test Koha, 2026-12-28: a debit added with the `checkout_id` 1741 had `checkout_id` null and `old_checkout_id` 1741 after `POST /checkins`; Koha's source at `v26.11.00`, `Koha/Checkout.pm`, `mark_returned`, moves the number of each account line from `issue_id` to `old_issue_id`). A charge that names no item has no loan. For a charge that names an item, the backend finds the loan as follows:
   1. When exactly one of the two fields holds a number, the loan is the loan with that number: a loan still out for `checkout_id`, a returned loan for `old_checkout_id`. The loan counts only if its patron is the charge's patron and its item is the charge's item. When no loan with that number fits, the charge has no loan, and the backend does not match by date.
   2. When both fields hold a number, the two fields contradict each other, and the charge has no loan.
   3. When neither field holds a number, the candidates are the patron's loans of the charge's item, still out or returned, that began at or before the charge's date and time and were not checked in before it. When there is exactly one candidate, it is the loan; otherwise the charge has no loan.

   Matching by date alone is unsafe when a patron checks in a book and borrows it again within a few seconds: the fine of the first loan is then easily shown with the dates of the second. Item 3 therefore still shows the second loan for a charge without loan numbers that Koha dated after the second loan began. A charge without a loan shows three empty dates (step 8). A Koha failure while reading the loans fails the whole list, as a failure of `GET /items` does.

## 4. Decisions

1. **See, pay, and waive** (tundx, 2026-12-11, decision card). Reporting a lost book and charges that staff type by hand come in later briefs.
2. **Only the whole amount is paid** (tundx, 2026-12-11, decision card). Reason: it is the simplest desk routine and leaves no part-paid charge to explain. Consequence: a patron who cannot pay everything pays nothing in Minioasis; staff may waive single charges.
3. **A waiver is for one whole charge.** Reason: it matches the whole-amount payment, and Koha records it against that charge only.
4. **The history is shown** (tundx, 2026-12-11, decision card), as two paged tables. Koha's REST API keeps charges and credits in two lists and does not say which credit settled which charge, so Minioasis cannot show "paid" or "waived" on a single charge. The two tables together answer "did the patron pay?".
5. **Koha charges an overdue fine when the book is returned** (tundx, 2026-12-11, decision card). No nightly fine job runs. Koha charges nothing for a day when the library is closed (tundx, 2026-12-11), and the estimate skips the same days. Consequence: a late book still on loan adds nothing to "Owes" until it is returned. Koha would also charge it at a renewal, but brief 021 refuses to renew an overdue book. The test Koha has `finesMode` off, so Koha charges no overdue fine today; `koha-config.md`, section 9, asks the maintainer to set it.
6. **"Owes" and an estimate for late books in the summary card** (tundx, 2026-12-11, in the thread and by decision card): staff see both whenever they open the patron's page. Koha's REST API has no route that calculates a fine, so the backend repeats Koha's calculation (rule 7). The estimate is shown apart from "Owes" and marked "About", because the patron type's fine or the closed days can change before the return, and it cannot be paid, because Koha holds no charge for it yet.
7. **The amount sent with a payment is a guard, not a choice.** Reason: Koha accepts a payment when nothing is owed and keeps it as unapplied credit (test Koha, 2026-12-11). Comparing the amount stops a repeated press after a lost answer from paying twice, and stops a payment of an amount that changed since staff told the patron.
8. **The backend checks that a waived charge is the patron's own.** Reason: Koha applies a credit to any charge number it is given, also another patron's (`Koha/REST/V1/Patrons/Account.pm`, `add_credit`; test Koha, 2026-12-11: a waiver sent for patron A settled a charge of patron B).
9. **Unapplied credit blocks paying and waiving.** Reason: Koha's route `POST .../account/credits` does not apply an older credit, and Koha's REST API has no route that does. Paying over it would take more money than the patron owes. It arises only from part 5 or from work in Koha, so the maintainer resolves it in Koha.
10. **No receipt, payment type, or cash register.** Reason: the library takes cash at one desk. `RequirePaymentType` and `UseCashRegisters` stay off (`koha-config.md`, section 2).
11. **No new package.**
12. **"Charges" shows the loan's dates** (tundx, 2026-12-28, in the thread and by decision card: Checked out, Due, and Checked in). Reason: a fine counts from the due date, and once the book is back no other page shows that loan's due date, so staff could not explain a fine to the patron. Consequence: each page of charges costs two more reads of Koha, and a loan that Koha has anonymised or deleted leaves the three dates empty.

## 5. Failure and retry

Each payment and each waiver is one Koha write. Koha stores the credit and then, in its own transaction, sets it against the charges (`Koha/Account/Line.pm`, `apply`). So a write can end in four ways:

- **Nothing is stored.** The charges are still owed, and staff may press again.
- **The credit is stored and set against the charges, but the answer is lost.** The page loads the amounts again (step 7) and shows the charges as settled. A second press is refused by rule 4 or rule 5, so nothing is recorded twice.
- **Koha is still working when the backend's 10-second limit ends.** Rules 3 to 5 read Koha before the write, so they cannot see a write that Koha has not finished. A second press in that moment would record a second credit: a doubled payment stays as unapplied credit (step 13), and a doubled waiver settles another owed charge of the patron, because Koha sets the rest of a credit against the other charges (`Koha/REST/V1/Patrons/Account.pm`, `add_credit`). Koha's REST API offers no way to close this gap. Minioasis therefore hides "Pay" and "Waive" for one minute after a failure (step 7), as brief 004 asks staff to wait after a failed save. If a doubled credit happens anyway, the maintainer corrects it in Koha.
- **The credit is stored but not set against the charges.** The page shows the warning of step 13, and rule 3 refuses every further payment and waiver until the maintainer applies or removes the credit in Koha. The patron's balance in Koha is correct meanwhile.

Staff may repeat a payment or a waiver one minute after a failure, once the charges show that it was not recorded.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
