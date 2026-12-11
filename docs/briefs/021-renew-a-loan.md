- **Access:** Level 1
- **Last Updated:** 2026-12-11

# 021 — Renew a loan

- **Status:** draft
- **Size:** normal. The feature writes to Koha, so it is not small. It is not risky, because each renewal is one Koha request that either renews the loan or changes nothing, and no money is taken.
- **Changes data in Koha:** yes
- **Related briefs:** 007 (check out, the loan and its dates), 017 (the patron's page and "Books on loan").

The Koha behavior in this brief comes from Koha's source at `v26.11.00`: `Koha/REST/V1/Checkouts.pm` (`renew`) and `C4/Circulation.pm` (`CanBookBeRenewed`, `AddRenewal`).

## 1. Goal

Staff renew a book that a patron has on loan with one press on the patron's page, and see its new due date. Staff never need Koha to renew a loan.

## 2. What staff do and see

1. Each row of "Books on loan" on the patron's page (brief 017, step 11) ends with a "Renew" button. The column has no heading.
2. When staff press "Renew", the page sends one renewal for that row's book. While the request is in progress, that button reads "Renewing…", and every "Renew" button ignores further presses (`FE-007`).
3. When the loan is renewed, a line above the table says "Renewed: {title} ({barcode}), due {due date}." The page reloads "Books on loan", so the row shows the new due date and State.
4. When the response is a 400, 404, or 409 error (part 3), the page shows its title and detail above the table, and reloads "Books on loan".
5. When Koha fails, times out, or cannot be reached, the page shows the failure as brief 003, part 2, step 9, defines it, then: "The book may have been renewed. Check its due date below before you renew it again." It then reloads "Books on loan".
6. A new renewal replaces the line or the failure of the previous one. "Check out" keeps its own messages.
7. When the sign-in has expired, `FE-004` applies.

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| POST | `/api/v1/patrons/{id}/loans/{itemId}/renewal` | 200 | `renewLoan` |

The request has no body. The response is the renewed loan, in the `Loan` schema of brief 007. `contracts/minioasis.openapi.json` defines it.

| Situation | Status | Code | Title / detail shown to staff |
| --- | --- | --- | --- |
| The patron id is not a valid Koha patron number. | 400 | `patrons.invalid_identifier` | As in brief 003. |
| The item id is not a valid Koha item number (brief 001, part 3). | 400 | `renewals.invalid_identifier` | "Invalid item identifier" / "The item identifier must be a valid positive identifier." |
| Koha has no patron with that number. | 404 | `patrons.not_found` | As in brief 003. |
| The patron has no current loan of that item. | 404 | `renewals.not_on_loan` | "Not on loan" / "This book is no longer on loan to this patron." |
| The membership has expired. | 409 | `renewals.patron_expired` | "Membership expired" / "This patron's membership has expired, so the patron cannot renew." |
| The loan has been renewed as often as Koha allows. | 409 | `renewals.limit_reached` | "Renewal limit reached" / "This book has been renewed as many times as the patron type allows." |
| Another patron has reserved the book. | 409 | `renewals.reserved` | "Reserved" / "Another patron is waiting for this book, so it cannot be renewed." |
| Koha refuses because of overdue books. | 409 | `renewals.overdue` | "Overdue books" / "Koha does not allow this renewal while the patron has overdue books." |
| Koha refuses because of a restriction on the patron. | 409 | `renewals.patron_blocked` | "Patron cannot renew" / "Koha does not allow this patron to renew now because of a restriction." |
| The patron owes more than Koha allows for renewing. | 409 | `renewals.patron_owes` | "Patron owes money" / "This patron owes more than Koha allows for renewing." |
| Koha does not allow a renewal this early. | 409 | `renewals.too_soon` | "Too soon to renew" / "Koha does not allow this book to be renewed yet." |
| Koha refuses for another reason. | 409 | `renewals.refused` | "Renewal refused" / "Koha does not allow this renewal ({reason}). Tell the maintainer." |
| Koha fails, times out, or cannot be reached. | As in brief 001 | | Masked, with the trace identifier. |

**Koha requests,** each with the 10-second time limit of brief 001:

- `GET /patrons/{patron_id}`, read.
- `GET /patrons/{patron_id}/checkouts` with `x-koha-embed: item.biblio` and `_per_page=-1`, read, as `listPatronLoans` does.
- `POST /checkouts/{checkout_id}/renewal`, the one write. The coder copies `renewCheckout` into `contracts/checkouts.openapi.json` (`EX-002`).

**Patron data.** The response holds only the renewed loan. The backend logs neither the patron's name nor Koha's response.

**Rules the backend enforces:**

1. The item id must be valid by the rule of brief 001, part 3; otherwise the response is `renewals.invalid_identifier`, and Koha is not called.
2. The backend reads the patron first. If Koha has none, the response is `patrons.not_found`. If Koha's `expired` value for the patron is true, the response is `renewals.patron_expired`, and nothing is written.
3. The backend renews only a current loan of this patron. It finds the loan among the patron's current checkouts by the item number, and otherwise responds with `renewals.not_on_loan`. If Koha's renewal responds with 404, because the book was returned in the meantime, the response is also `renewals.not_on_loan`.
4. When Koha refuses the renewal, it responds with 403 and an `error_code`. The response is the row below that names the code. A 403 without an `error_code` is handled as in brief 001.

   | Koha's `error_code` | Response |
   | --- | --- |
   | `too_many`, `too_unseen` | `renewals.limit_reached` |
   | `on_reserve`, `recalled`, `booked` | `renewals.reserved` |
   | `overdue` | `renewals.overdue` |
   | `restriction` | `renewals.patron_blocked` |
   | `too_much_owing` | `renewals.patron_owes` |
   | `too_soon` | `renewals.too_soon` |
   | Any other code | `renewals.refused`, with Koha's code as `{reason}` |

5. The backend sends no body, no `seen` parameter, and no `x-koha-override` header. Koha therefore calculates the new due date from its circulation rules, and Koha's settings decide which renewals it refuses (`koha-config.md`, section 8).
6. The response takes the title, barcode, and record number from the read of rule 3, and the due date from Koha's renewal response. Dates and `overdue` follow brief 007, rules 7 and 8.
7. If Koha fails, times out, or cannot be reached, the response is brief 001's masked error. The backend never repeats the renewal by itself (`EX-010`).

The test Koha check (`TS-013`) creates and deletes its own patron and item. It covers a renewal that moves the due date, rule 3 for a returned loan, and rule 4 for `too_many`.

## 4. Decisions

1. **A "Renew" button on each row of "Books on loan"** (tundx, 2026-12-11). Reason: the patron's books are already listed on the page, so staff need not scan a barcode. Consequence: renewing every book at once, and a "Renew" tab with a barcode field, are not built.
2. **An overdue book can be renewed** (tundx, 2026-12-11). Koha's preference `OverduesBlockRenewing` is set to "allow", which is Koha's default. Reason: Koha charges the overdue fine either way, at the renewal or at the return (`AddRenewal` calculates it when `CalculateFinesOnReturn` is on), so refusing would only make the patron return the book and borrow it again. Consequence: a renewal of an overdue book can add a fine to the patron's account, which Minioasis shows only once fines are built. With `ManualRenewalPeriodBase` at "date_due", Koha's default, a book that is long overdue can still be overdue after its renewal.
3. **A patron with an expired membership cannot renew** (tundx, 2026-12-11, rule 2). Reason: it matches check-out, which Koha refuses for an expired patron (brief 007). Koha itself refuses an expired patron only for automatic renewals (`CanBookBeRenewed`, `auto_account_expired`), so Minioasis enforces this rule.
4. **No column that counts renewals** (tundx, 2026-12-11). Reason: Koha refuses a renewal past the limit and says why (rule 4), so the count adds a column without changing what staff can do.
5. **The route names the item, not Koha's checkout number.** Reason: the `Loan` schema already holds the item number, and Koha's renewal checks the patron of the checkout only, not the patron on staff's screen. Rule 3 therefore makes sure that a page that is out of date never renews another patron's loan. Consequence: each renewal makes two reads before the write.
6. **The backend decides nothing about the renewal itself except rule 2.** Koha's circulation rules set the number of renewals and the renewal period, which staff set for each patron type (brief 004).

**Not included:** renewing every book at once, a due date chosen by staff, overrides, renewing by barcode, and the renewal history. No new package.

## 5. Failure and retry

`renewLoan` makes one write, `POST /checkouts/{checkout_id}/renewal`, which either renews the loan or changes nothing. A failure before it changes nothing.

- **Koha fails, times out, or the response is lost.** The loan may or may not be renewed. Unlike a check-out, a repeated renewal is not harmless: if the first one succeeded, a second press renews the loan again and uses another renewal. The page therefore tells staff to check the due date in the reloaded table before they press "Renew" again (part 2, step 5). A loan renewed twice by mistake has a later due date and one renewal fewer left; nothing else changes, and Minioasis cannot undo it.
- **Koha's state changes between the reads and the write.** Koha refuses, and rule 3 or rule 4 applies.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
