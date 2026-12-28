- **Access:** Level 1
- **Last Updated:** 2026-12-28

# 021 — Renew a loan

- **Status:** built
- **Size:** normal. The feature writes to Koha, so it is not small. It is not risky, because each renewal is one Koha request that either renews the loan or changes nothing, and Minioasis takes no money.
- **Changes data in Koha:** yes
- **Changed on 2026-12-26:** reservations placed by Minioasis no longer stop a renewal (brief 023, decision 11), so `renewals.reserved` appears only for a reservation that is not non-priority, a recall, or a booking.
- **Changed on 2026-12-27:** a book can be renewed only in the last days before its due date, and a renewal counts its days from the day of the renewal (decision 7). Both are Koha settings (`koha-config.md`), so Minioasis's code does not change; the test Koha check changes. This change is built (2026-12-28). Not proven until the maintainer sets the two preferences on the test Koha and the check runs again: that a renewal counts from the day of the renewal, and that the number of days counts whole days.
- **Related briefs:** 004 (the renewals of a patron type), 007 (check out, the loan and its dates), 017 and 020 (the patron's page and "Books on loan"). The two new columns can be resized as `FE-009` says.

The Koha behavior in this brief comes from Koha's source at `v26.11.00`: `Koha/REST/V1/Checkouts.pm` (`renew`), `C4/Circulation.pm` (`CanBookBeRenewed`), and `Koha/REST/V1/CirculationRules.pm` (`list_rules`).

## 1. Goal

Staff renew a patron's books on the patron's page, one book or all of them, and see each new due date and how many renewals are left. Staff never need Koha to renew a loan.

## 2. What staff do and see

Staff renew in three ways (tundx, 2026-12-11). All three show their messages above "Books on loan" and reload it when they finish. A new renewal replaces the messages of the previous one. While any renewal is in progress, every renewal control ignores further presses (`FE-007`).

1. **The "Renewals" column.** "Books on loan" (brief 017, step 11) gains the column "Renewals" after "Due date". It shows how often the loan has been renewed and how many renewals the patron type allows, such as "1 of 2". If Koha holds no number for the patron type, it shows only the count, such as "1".
2. **A "Renew" button on each row,** in a last column without a heading. While its request is in progress, the button reads "Renewing…".
3. **"Renew all",** a button beside the heading "Books on loan ({N})", shown when the patron has at least one loan. It renews the loans one after another, in the order of the table, with the request of step 2. While it runs, it reads "Renewing {n} of {N}…". When it ends, the page says "Renewed {k} of {N} books." and lists each book that was not renewed as "{title} ({barcode}): {detail}".
4. **A "Renew" tab** beside "Check out" in the tab area of brief 017, step 10. It holds the barcode form of brief 007, part 2, steps 2 to 4 and 6, with the button "Renew" and the waiting text "Renewing…".
5. **Renewed.** After step 2 or 4, the page says "Renewed: {title} ({barcode}), due {due date}." The tab clears its field and keeps the focus in it.
6. **Refused.** For a 400, 404, or 409 response (part 3), the page shows its title and detail.
7. **Failure.** When Koha fails, times out, or cannot be reached, the page shows the failure as brief 003, part 2, step 9, defines it, then: "The book may have been renewed. Check its due date below before you renew it again." In "Renew all", that book is listed with this sentence as its detail.
8. "Renew all" stops after a failure of step 7 and after `patrons.not_found` or `renewals.patron_expired`, because the next books would get the same response. When the sign-in has expired, `FE-004` applies, and "Renew all" stops.

## 3. The API and the rules

| Method | Route | Success | Operation | Used by |
| --- | --- | --- | --- | --- |
| POST | `/api/v1/patrons/{id}/loans/{itemId}/renewal` | 200 | `renewLoan` | Steps 2 and 3 |
| POST | `/api/v1/patrons/{id}/renewals` | 200 | `renewLoanByBarcode` | Step 4 |

`renewLoan` has no request body. `renewLoanByBarcode` takes a `barcode`, as `checkOutBook` does. Both return the renewed loan in the `Loan` schema of brief 007. This pull request adds both routes to the contract.

`listPatronLoans` also changes. `Loan` gains the required field `renewals` (`"type": "integer", "minimum": 0`), which `checkOutBook` returns too. `PatronLoans` gains the required field `renewalsAllowed` (`"type": ["integer", "null"], "minimum": 0`). A new required field would break the frontend's type check before the frontend uses it, so the coordinator adds both fields, with the examples, to the contract and regenerates the types as the first commit of the build, before the coders start.

| Situation | Status | Code | Title / detail shown to staff |
| --- | --- | --- | --- |
| The patron id is not valid. | 400 | `patrons.invalid_identifier` | As in brief 003. |
| The item id is not a valid Koha item number (brief 001, part 3). | 400 | `renewals.invalid_identifier` | "Invalid item identifier" / "The item identifier must be a valid positive identifier." |
| The body is not a JSON object with a string `barcode`, or the content type is not `application/json`. | 400 | `invalid_request` | "Invalid request" / "The request is not in the form that Minioasis expects." |
| The trimmed barcode is empty or longer than 32 characters. | 400 | `renewals.invalid_barcode` | "Invalid barcode" / "Scan or type a barcode of 1 to 32 characters." |
| Koha has no patron with that number. | 404 | `patrons.not_found` | As in brief 003. |
| No item has the barcode. | 404 | `renewals.book_not_found` | "Book not found" / "No book has the barcode {barcode}." |
| The patron has no current loan of the book. | 404 | `renewals.not_on_loan` | "Not on loan" / "This book is not on loan to this patron." |
| The membership has expired. | 409 | `renewals.patron_expired` | "Membership expired" / "This patron's membership has expired, so the patron cannot renew." |
| The loan has been renewed as often as Koha allows. | 409 | `renewals.limit_reached` | "Renewal limit reached" / "This book has been renewed as many times as the patron type allows." |
| Another patron is waiting for the book with a reservation that is not non-priority (brief 023, decision 11). | 409 | `renewals.reserved` | "Reserved" / "Another patron is waiting for this book, so it cannot be renewed." |
| The book is overdue. | 409 | `renewals.overdue` | "Overdue" / "This book is overdue, so it cannot be renewed. Return it first." |
| Koha refuses because of a restriction on the patron. | 409 | `renewals.patron_blocked` | "Patron cannot renew" / "Koha does not allow this patron to renew now because of a restriction." |
| The patron owes more than Koha allows for renewing. | 409 | `renewals.patron_owes` | "Patron owes money" / "This patron owes more than Koha allows for renewing." |
| Koha does not allow a renewal this early. | 409 | `renewals.too_soon` | "Too soon to renew" / "Koha does not allow this book to be renewed yet." |
| Koha refuses for another reason. | 409 | `renewals.refused` | "Renewal refused" / "Koha does not allow this renewal ({reason}). Tell the maintainer." |
| Koha fails, times out, or cannot be reached. | As in brief 001 | | Masked, with the trace identifier. |

**Koha requests,** each with the 10-second time limit of brief 001:

- Both renewal routes: `GET /patrons/{patron_id}`; `GET /patrons/{patron_id}/checkouts` with `x-koha-embed: item.biblio` and `_per_page=-1`, as `listPatronLoans` reads it; and the one write, `POST /checkouts/{checkout_id}/renewal`. `renewLoanByBarcode` also finds the item with `GET /items?external_id={barcode}&_match=exact`, as `checkOutBook` does. The coder copies `renewCheckout` into `contracts/checkouts.openapi.json` (`EX-002`).
- `listPatronLoans`: `GET /patrons/{patron_id}`, `GET /circulation_rules?patron_category_id={category}&rules=renewalsallowed`, and the read of the checkouts as before. All three are reads.

**Patron data.** The backend logs neither the patron's name nor Koha's responses.

**Rules the backend enforces:**

1. The item id must be valid by brief 001, part 3; otherwise the response is `renewals.invalid_identifier`. The barcode is trimmed and checked by brief 007, rule 1, with the codes `renewals.invalid_barcode` and `invalid_request`. In both cases Koha is not called.
2. The backend reads the patron first. If Koha has none, the response is `patrons.not_found`. If Koha's `expired` value for the patron is true, the response is `renewals.patron_expired`, and nothing is written.
3. The barcode is matched exactly, as in brief 007, rule 3. If no item has it, the response is `renewals.book_not_found`.
4. The backend refuses an overdue loan (brief 007, rule 8) with `renewals.overdue`, and nothing is written.
5. The backend renews only a current loan of this patron. It finds the loan among the patron's current checkouts by the item number, and otherwise responds with `renewals.not_on_loan`. If Koha's renewal responds with 404, because the book was returned in the meantime, the response is also `renewals.not_on_loan`.
6. When Koha refuses the renewal, it responds with 403 and an `error_code`. The response is the row below that names the code. A 403 without an `error_code` is handled as in brief 001.

   | Koha's `error_code` | Response |
   | --- | --- |
   | `too_many`, `too_unseen` | `renewals.limit_reached` |
   | `on_reserve`, `recalled`, `booked` | `renewals.reserved` |
   | `overdue` | `renewals.overdue` |
   | `restriction` | `renewals.patron_blocked` |
   | `too_much_owing` | `renewals.patron_owes` |
   | `too_soon` | `renewals.too_soon` |
   | Any other code | `renewals.refused`, with Koha's code as `{reason}` |

7. The backend sends no body, no `seen` parameter, and no `x-koha-override` header to Koha. Koha therefore calculates the new due date from its circulation rules, and Koha's settings decide which renewals it refuses (`koha-config.md`, section 8).
8. The renewed loan takes its title, barcode, and record number from the read of rule 5, and its due date and `renewals` from Koha's renewal response. Dates and `overdue` follow brief 007, rules 7 and 8.
9. `renewals` is Koha's `renewals_count` of the checkout, in every `Loan`.
10. `renewalsAllowed` is the value of Koha's effective rule `renewalsallowed` for the patron's category, and `null` when the value is not a usable whole number by the test of brief 004, part 3. In effective mode, Koha returns one entry whose context is `*`, so the context filter of brief 004 does not apply. `listPatronLoans` reads the patron first, and responds with `patrons.not_found` if Koha has none.
11. If Koha fails, times out, or cannot be reached, the response is brief 001's masked error. The backend never repeats the renewal by itself (`EX-010`).

The test Koha check (`TS-013`) creates and deletes its own patron and items. It covers a renewal that moves the due date and raises `renewals`, a renewal by barcode, rule 5 for a returned loan, rule 6 for `too_many`, and rule 10. Since decision 7, it sets "No renewal before", the renewals allowed, and the renewal days in the default rule only for its run, and it covers rule 6 for `too_soon` with a loan that is due later than the number of days, and a renewal inside those days with its exact new due date. Koha's API cannot write a preference, so the check reads the two preferences. It expects the due date that `ManualRenewalPeriodBase` means: the day of the renewal plus the renewal days only when the test Koha holds "the current date". It sets one more day when `NoRenewalBeforePrecision` is "exact_time".

## 4. Decisions

1. **Three ways to renew** (tundx, 2026-12-11): a button on each row, "Renew all", and a "Renew" tab with a barcode field. Reason: a button suits a patron who telephones, the tab suits a patron who brings the book to the desk, and "Renew all" suits a patron who wants everything renewed.
2. **"Renew all" is a sequence of single renewals that the page sends,** not a route of its own. Reason: each renewal is independent and has its own outcome, so the page can list each refusal with its reason, and the backend needs no second write path. Consequence: leaving the page during "Renew all" stops it, and the books renewed so far stay renewed.
3. **An overdue book cannot be renewed; the patron returns it first** (tundx, 2026-12-11, rule 4). The patron's other books can still be renewed. Minioasis enforces this itself, instead of Koha's preference `OverduesBlockRenewing` ("blockitem"). Reason: Koha's default is "allow", so a preference left unchanged in one Koha would renew an overdue book without any message, and the backend already holds the due date from the read of rule 5. Consequence: Koha's setting does not matter for this rule.
4. **A patron with an expired membership cannot renew** (tundx, 2026-12-11, rule 2). Reason: it matches check-out. Koha refuses an expired patron only for automatic renewals (`CanBookBeRenewed`, `auto_account_expired`), so Minioasis enforces this rule.
5. **The renewal limit comes from the patron type** (tundx, 2026-12-11: "Total renewal time should be governed by patron types."). The number of renewals and the length of each renewal are the patron type's values, which staff set on the patron types page (brief 004). The column shows Koha's effective rule, because Koha applies that value when it refuses (rule 10). Consequence: `listPatronLoans` makes two more reads, and a type that is "Not set" in Minioasis shows the limit of Koha's default rule.
6. **The row route names the item, not Koha's checkout number.** Reason: the `Loan` schema already holds the item number, and Koha's renewal checks only the checkout's own patron, not the patron on staff's screen. Rule 5 therefore makes sure that an out-of-date page never renews another patron's loan.
7. **A book can be renewed only in the last days before its due date, and a renewal counts from the day of the renewal** (tundx, 2026-12-27: "A book can only be renewed within the last X days (should be configurable). Renewal adds days from the renewal date."). The number of days is one value for the whole library, which the maintainer sets in Koha as "No renewal before" of the default rule (tundx's choice on 2026-12-27; the alternative was a value for each patron type, set on the Patron types page). Koha's preference `ManualRenewalPeriodBase` is "the current date". Reason: before this change, a patron could use every renewal on the day of the check-out, and each renewal added its days to the old due date. Example: with 21 loan days, 14 renewal days, and 3 days, a book checked out on 1 January is due on 22 January; a renewal on 18 January is refused with `renewals.too_soon`; a renewal on 20 January makes it due on 3 February. Consequence: Minioasis's code does not change, because Koha already refuses with `too_soon` (rule 6) and Koha calculates the new due date (rule 7). The refusal does not say from which day the book can be renewed. The number of days must not be larger than the smallest renewal days of any patron type (`koha-config.md`).

**Not included:** a due date chosen by staff, overrides, and the renewal history. No new package.

## 5. Failure and retry

Each renewal makes one write, `POST /checkouts/{checkout_id}/renewal`, which either renews the loan or changes nothing. A failure before it changes nothing.

- **Koha fails, times out, or the response is lost.** The loan may or may not be renewed. Unlike a check-out, a repeated renewal is not harmless: if the first one succeeded, a second renewal uses another renewal and moves the due date again. The page therefore tells staff to check the due date in the reloaded table first (part 2, step 7). A loan renewed twice by mistake has a later due date and one renewal fewer left, and Minioasis cannot undo it.
- **Koha's state changes between the reads and the write.** Koha refuses, and rule 5 or rule 6 applies.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
