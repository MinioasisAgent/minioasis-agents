- **Access:** Level 1
- **Last Updated:** 2026-12-24

# 057 — Renew a late book from a past date

- **Status:** draft
- **Size:** risky. The feature cancels money that a patron owes, and it makes two writes to Koha that can stop half-way.
- **Changes data in Koha:** yes
- **Related:** brief 021 (renew a loan; this brief changes its rule 4 for one new route), briefs 022 and 037 (waivers and nightly fines), brief 051 (the fine cap), and brief 030 (suspension).

## 1. Goal

Staff renew a late book as if the patron had renewed it on an earlier day, so that the library can be lenient with a patron who forgot. The fine for the days after that earlier day is cancelled.

For example, a book was due on 1 December, the fine is 0.50 a day, and a renewal lasts 14 days. On 10 December the patron owes 4.50.

| Staff renew from | New due date | The patron still owes | Cancelled |
| --- | --- | --- | --- |
| 1 December (the due date) | 15 December | 0.00 | 4.50 |
| 4 December | 18 December | 1.50, for 3 late days | 3.00 |
| 10 December (today) | 24 December | 4.50, for 9 late days | 0.00 |

If the patron still has the book after the new due date, a new fine starts from 0.

## 2. What staff do and see

1. **The button.** In "Books on loan", "Renew" on the row of an overdue book opens the dialog "Renew a late book" instead of sending the renewal of brief 021. "Renew" on every other row does not change.
2. **The dialog** shows the title, the barcode, the due date, and the fine so far. Its field "Renew from" is a list of the dates that staff may choose, earliest first, with the earliest chosen. Below the field, the dialog shows "New due date: {date}" and "The patron still owes: {amount}" for the chosen date. The buttons are "Renew" and "Cancel".
3. **A book that is very late.** A date is not in the list when its new due date has already passed. If the due date itself is missing for this reason, the dialog adds "A renewal from before {earliest date} would already be late again. To cancel more of the fine, renew the book and then press Waive on the Fines tab." For example, a book due on 1 November can be renewed on 24 December from 10 December at the earliest.
4. **Renewed.** While the request is in progress, the button reads "Renewing…", and further presses do nothing (`FE-007`). The dialog then closes, and the page says "Renewed: {title} ({barcode}), due {due date}. Fine cancelled: {amount}. Fine still owed: {amount}." The table, "Owes", the patron's status, and the Fines tab reload.
5. **The fine was not cancelled.** If the renewal succeeded and the cancellation did not, the page says in yellow "Renewed: {title} ({barcode}), due {due date}. The fine could not be cancelled. Wait one minute, then check the Fines tab and press Waive if the fine is still owed." Waive cancels the whole fine, also a part that rule 4 would keep.
6. **Refused.** For a 400, 404, or 409 answer, the dialog closes, the page shows the title and detail, and the table reloads.
7. **Failure.** When Koha fails, times out, or cannot be reached, the dialog closes, and the page shows the failure and "The book may have been renewed. Wait one minute, reload the page, and check its due date. If the date has changed, check the fine on the Fines tab." The parts of step 4 reload. If the dates of the dialog cannot be loaded, the dialog shows the failure with "Try again".
8. **"Renew all", the "Renew" tab, and the patrons' Telegram bot** still refuse an overdue book. The detail that staff see becomes "This book is overdue. Press Renew on its row in Books on loan." The bot's text does not change.

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| GET | `/api/v1/patrons/{id}/loans/{itemId}/late-renewal` | 200 | `getLateRenewal` (new): the fine so far and the dates, each with its new due date and the fine still owed |
| POST | `/api/v1/patrons/{id}/loans/{itemId}/late-renewal` | 200 | `renewLateLoan` (new): takes `renewFrom`; answers the loan, `fineCancelled`, and `fineOwed` |

`fineCancelled` and `fineOwed` are both `null` in the case of step 5. This pull request adds both routes to the contract.

Both routes answer as `renewLoan` does for an invalid identifier, a patron who does not exist, a book that is not on loan to the patron, an expired membership, and a terminated patron. `renewLateLoan` also passes on Koha's refusals as brief 021, rule 6, does, for example `renewals.limit_reached` and `renewals.reserved`, except that Koha's `overdue` gives `renewals.refused`, because only a wrong Koha setting causes it. These answers are new or different:

| Situation | Status | Code | Title / detail shown to staff |
| --- | --- | --- | --- |
| The body is not a JSON object with a date `renewFrom` (`YYYY-MM-DD`). | 400 | `invalid_request` | As brief 021. |
| The loan is not overdue. | 409 | `renewals.not_overdue` | "Not overdue" / "This book is not overdue. Check its due date in Books on loan." |
| `renewFrom` is not one of the dates of rule 2. | 409 | `renewals.date_not_allowed` | "Date not allowed" / "This book cannot be renewed from {date}. Open Renew again and choose a date from the list." |
| Rule 1. | 409 | `patrons.owes_deposit` | As brief 030, where {owed} leaves out the fines of books still at home. |

**Koha requests,** each with the time limit of brief 001:

- Reads, for both routes: the patron, the patron types, the account, and the checkouts, as `renewLoan` reads them; `GET /circulation_rules?patron_category_id={category}&rules=renewalperiod,issuelength,fine,chargeperiod,lengthunit` in effective mode; `GET /libraries/{library_id}/closed_dates` for the library of `MINIOASIS_KOHA_LIBRARY_ID`; and `GET /patrons/{id}/account/debits` with a `q` of `{"type":"OVERDUE","checkout_id":<checkout_id>}` and `_per_page=-1`. `renewLateLoan` sends this last read again after write A.
- Write A: `POST /checkouts/{checkout_id}/renewal` with exactly `{"due_date": "{new due date}T23:59:00{offset}"}`, where the offset is that of `MINIOASIS_TIME_ZONE` on that date.
- Write B: `POST /patrons/{id}/account/credits` with the four properties of brief 022, rule 5: `credit_type` `WRITEOFF`, `amount`, `account_lines_ids` with one charge, and `library_id`.

The answers hold no personal data, and nothing is logged beyond what brief 022 allows.

**Rules the backend enforces** (each has a test):

1. A patron who owes at least the deposit is refused, as in brief 030, rule 3, but the fines of books still at home (brief 037, rule 2) do not count for these two routes.
2. **The dates** run from the loan's due date to today, both included, without each date whose new due date is before today. Today and the due date are dates in `MINIOASIS_TIME_ZONE`.
3. **The new due date** is `renewFrom` plus the patron type's renewal days (`renewalperiod`, or `issuelength` when the first is empty, as Koha does). If the library is closed on that day, it is the next open day. If neither rule holds a usable whole number, or `lengthunit` is not days, both routes answer `renewals.refused` with the reason `no_renewal_days`, and nothing is written.
4. **The fine still owed** is the fine per day (brief 004, part 3) times the days from the due date to `renewFrom`, and never more than the loan's fine in Koha. For the due date itself it is always 0. If Koha holds no usable fine per day, the whole fine stays owed for every later date. `renewLateLoan` takes the loan's fine from the charge of rule 5, after write A. `getLateRenewal` takes it from the loan's `UNRETURNED` fine, and applies no limit when there is none. The two can differ on a day when the nightly job did not run, because write A brings the fine up to date; step 4 then shows the final amounts.
5. `renewLateLoan` makes write A first. It then reads the loan's fines again and takes the one whose status is `RENEWED` and which did not have that status before write A. Write B cancels what that charge still owes above the amount of rule 4. If there is no such charge, or nothing to cancel, write B is not sent.
6. Each write is sent once and never repeated (`EX-010`). A failure of write A gives the masked failure of brief 001. Any failure after write A gives 200 with `fineCancelled` and `fineOwed` `null`.

**Test Koha check (`TS-013`).** The check lends copies and makes each loan late with write A's request and a past `due_date`. It then renews the loan from the due date and confirms the new due date and that nothing is owed for the loan. It does the same from two days after the due date, when Koha held no fine before write A, and confirms that two days' fine stays owed. A later return of a loan that is late again confirms that the new fine counts from the new due date. The check also covers `renewals.not_overdue` and `renewals.date_not_allowed`, with no write.

## 4. Decisions

Evidence marked "test Koha" is from Koha 26.11 on 2026-12-24, on a patron, a title, and copies that the spike created and deleted. Source references are to Koha `v26.11.00`.

| Decision | Reason and consequence |
| --- | --- |
| 1. Staff may renew a late book from any day between the due date and today. | tundx's request of 2026-12-24, which replaces the decision of 2026-12-11 that a late book must be returned first. Today is in the list so that staff can stop a fine without cancelling any of it. |
| 2. The fine for the late days before the chosen date stays owed. | Recommended; tundx's answer on the decision card is awaited. It is what the patron would have owed after a renewal on that day. |
| 3. Minioasis sends the new due date to Koha. | Koha cannot take a past renewal date, but its renewal accepts a `due_date` (`Koha/REST/V1/Checkouts.pm`, `renew`; test Koha). Koha does not move that date off a closed day, so Minioasis does (rule 3). |
| 4. Minioasis cancels the fine itself, after the renewal. | Koha does not cancel it. At a renewal Koha raises the fine to today's amount, gives it the status `RENEWED`, and leaves it owed (`C4/Circulation.pm`, `AddRenewal`; test Koha: 10 late days at 0.50 left 5.00 owed, and a `WRITEOFF` of 4.00 left 1.00). A waiver before the renewal would not last (brief 037, decision 3). |
| 5. The next fine starts from 0. | Koha's nightly job raises only a fine with the status `UNRETURNED` (`C4/Overdues.pm`, `UpdateFine`), so it creates a new one from the new due date. Test Koha: a loan renewed to 21 December and returned on 24 December got a separate fine of 1.50, for 3 days. The return uses the same functions as the nightly job; the job itself was not run. The cap of brief 051 also starts again, so one loan can cost more than one cap in total. |
| 6. A new due date in the past is not offered. | The book would be late again at once, and tonight's job would charge a second fine. The rest of a long fine can be waived after the renewal, because the fine no longer grows (step 3). |
| 7. Fines of books still at home do not block this renewal (rule 1). | Otherwise the fine that staff want to cancel could suspend the patron and block its own cancellation. Those fines also cannot be paid before the return (brief 037, decision 6). Every other debt still blocks. |
| 8. The renewal counts towards the renewal limit, and a reservation by another patron still blocks it. | Koha enforces both. Skipping the limit needs a change to a Koha setting. Staff can check the book in and out again instead. |
| 9. The backend works out the dates and amounts, and the dialog shows them. | The frontend holds no library rule, and staff see the effect before they press "Renew". |

**Koha setting.** `OverduesBlockRenewing` must be "Allow", which is Koha's default and the test Koha's value (2026-12-24). With another value, Koha refuses every renewal of this brief. This pull request adds the line to `koha-config.md`.

**Not included:** renewing several late books in one step; a record of the chosen date, because History shows the renewal on the day staff made it and the Fines tab shows the waiver; Koha's optional grace period and hard due date (`koha-config.md`, section 3), which rules 3 and 4 ignore. No new package.

## 5. Failure and retry

- **Write A fails.** Nothing has changed, and staff may try again.
- **The answer to write A is lost.** The book may have been renewed, with the whole fine still owed. Staff see step 7. After the minute, a second press cannot renew the book twice, because the loan is no longer overdue and the answer is `renewals.not_overdue`. A second press while Koha is still working could use a second renewal, as in brief 021. Staff then waive the fine on the Fines tab.
- **The read or write B fails after write A.** The book is renewed. Staff see step 5 and waive the fine on the Fines tab. The minute's wait has the reason of brief 022, part 5.
- **Staff leave the page while the request runs.** The backend can stop between the two writes (`EX-012`), with the same result as a failure of write B.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
