- **Access:** Level 1
- **Last Updated:** 2026-12-26

# 007 — Lend a book

- **Status:** built
- **Size:** normal. The feature writes to Koha, but each loan is one Koha request, and staff can safely repeat it (part 5).
- **Changes data in Koha:** yes
- **Related briefs:** 001 (Koha connection, error contract), 002 (staff access), 003 (the member's page), 004 (book limit and loan period).

All test Koha results in this brief come from Koha 26.11 on 2026-12-08.

## 1. Goal

Staff lend a book by scanning its barcode on the member's page, and see there every book the member has on loan. Staff never need Koha to lend a book.

## 2. What staff do and see

1. Staff open a member's page (brief 003, part 2, step 8). Below the member's details are two sections: "Lend a book" and "Books on loan".
2. "Lend a book" has a text field labelled "Barcode", which has the keyboard focus, and a "Lend" button. Pressing Enter in the field is the same as selecting "Lend". A barcode scanner types the barcode and presses Enter. The button is never disabled (`FE-007`).
3. If the field is empty or holds only spaces, the page sends nothing and shows "Scan or type a barcode."
4. While a request is in progress, the page shows "Lending…", and further presses do nothing (`FE-007`).
5. When the book is lent, the page shows "Lent: {title} ({barcode}), due {due date}.", clears the field, keeps the focus in it, and reloads "Books on loan".
6. When the response is a 400, 404, or 409 error (part 3), the page shows its title and detail. The field keeps the barcode, selected, so that the next scan replaces it.
7. When Koha fails, times out, or cannot be reached, the page shows the failure as brief 003, part 2, step 9, defines, then: "The book may have been lent. Check Books on loan below, or scan it again: if it was lent, Minioasis says so." It then reloads "Books on loan".
8. "Books on loan" is a table of the member's current loans with the columns #, Title, Barcode, Checkout date, Due date, and State. # numbers the rows from 1. Dates use `YYYY-MM-DD`. A missing title or barcode is shown as a dash. State is "Overdue" if the due date has passed, and "On loan" otherwise. Rows are sorted by the time at which the book was lent, the most recent first. The heading reads "Books on loan (N)". With no loans, the page shows "No books on loan." The rest of the page is usable while the table loads.
9. If the table cannot be loaded, the page shows the failure as in step 7, without the added sentence, and a "Try again" button. "Lend a book" remains usable.
10. When the sign-in has expired, `FE-004` applies.

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| GET | `/api/v1/members/{id}/loans` | 200 | `listMemberLoans` |
| POST | `/api/v1/members/{id}/loans` | 201 | `lendBook` |

`lendBook` takes a `barcode` and returns the new loan. `listMemberLoans` returns the member's current loans. A loan holds the item number, the title's bibliographic record number (used by brief 012 for the cover), the barcode, the title, the checkout date, the due date, and whether it is overdue. `contracts/minioasis.openapi.json` defines the fields.

| Situation | Status | Code | Title / detail shown to staff |
| --- | --- | --- | --- |
| The member id is not a valid Koha patron number. | 400 | `members.invalid_identifier` | As in brief 003. |
| Koha has no patron with that number. | 404 | `members.not_found` | As in brief 003. |
| The body is not a JSON object with a string `barcode`, or the content type is not `application/json`. | 400 | `invalid_request` | "Invalid request" / "The request is not in the form that Minioasis expects." |
| The trimmed barcode is empty or longer than 32 characters. | 400 | `loans.invalid_barcode` | "Invalid barcode" / "Scan or type a barcode of 1 to 32 characters." |
| No item has the barcode. | 404 | `loans.item_not_found` | "Book not found" / "No book has the barcode {barcode}." |
| The book is already on loan to this member. | 409 | `loans.already_on_loan` | "Already on loan" / "This book is already on loan to this member." |
| The membership has expired. | 409 | `loans.member_expired` | "Membership expired" / "This member's membership has expired, so the member cannot borrow." |
| Koha blocks the member (a restriction, overdue books, a lost card, or an invalid address). | 409 | `loans.member_blocked` | "Member cannot borrow" / "Koha does not allow this member to borrow now, for example because of overdue books or a restriction." |
| The member owes more than Koha allows. | 409 | `loans.member_owes` | "Member owes money" / "This member owes more than Koha allows for borrowing." |
| The member has reached the book limit. | 409 | `loans.too_many` | "Book limit reached" / "This member already has as many books as the member type allows." |
| The book is on loan to another member. | 409 | `loans.on_loan_to_another` | "On loan to another member" / "This book is on loan to another member. Record its return first." |
| The book is reserved for another member. | 409 | `loans.reserved` | "Reserved" / "This book is reserved for another member." |
| Koha marks the book as not for loan, withdrawn, or lost. | 409 | `loans.not_for_loan` | "Not for loan" / "This book cannot be lent: Koha marks it as not for loan, withdrawn, or lost." |
| Koha refuses for another reason. | 409 | `loans.refused` | "Loan refused" / "Koha does not allow this loan ({reasons}). Tell the maintainer." |
| Koha fails, times out, or cannot be reached. | As in brief 001 | | Masked, with the trace identifier. |

**Koha requests,** each with a 10-second time limit (brief 001):

- `lendBook`: `GET /patrons/{patron_id}`, `GET /items?external_id={barcode}&_match=exact` with `x-koha-embed: biblio`, `GET /checkouts/availability`, and the one write, `POST /checkouts`.
- `listMemberLoans`: `GET /patrons/{patron_id}/checkouts` with `x-koha-embed: item.biblio` and `_per_page=-1`. Koha answers an unknown patron with 404 `not_found`, which becomes `members.not_found`.
- The coder copies these operations into a new focused contract, `contracts/checkouts.openapi.json`, and `listItems` into `contracts/items.openapi.json` (`EX-002`).

**Patron data.** Each route returns only its own member's loans. The backend never logs a member's name or Koha's availability response.

**Rules the backend enforces:**

1. The barcode is trimmed of white space as brief 003, part 3, defines it. It must then have 1 to 32 characters; otherwise the response is `loans.invalid_barcode`, and Koha is not called.
2. `lendBook` reads the member first, and stops with `members.not_found` if Koha has none. The availability request returns 500 for a patron that does not exist.
3. The item is found by its exact barcode (`_match=exact`). Without it, Koha matches any part, so `12` would also find `112`. Letter case is left to Koha: on the test Koha, `minioasis-test-0001` found `MINIOASIS-TEST-0001`, and `MINIOASIS-TEST` found nothing.
4. Before lending, the backend calls `GET /checkouts/availability`. If the response has any blocker or any confirmation, nothing is lent, and the response is the first row below that matches one of Koha's codes. A code is a key of `blockers` or `confirms` made only of `A`–`Z` and `_`, as in Koha's own `add`. Other keys hold data, such as another member's name, and are ignored and never logged. Koha's warnings are ignored too, so Koha's settings decide, for example, whether a lost book is lent (`koha-config.md`, section 4).

   | Koha's codes | Response |
   | --- | --- |
   | `RENEW_ISSUE`, `NO_MORE_RENEWALS` | `loans.already_on_loan` |
   | `EXPIRED` | `loans.member_expired` |
   | `DEBARRED`, `USERBLOCKEDOVERDUE`, `USERBLOCKEDNOENDDATE`, `USERBLOCKEDWITHENDDATE`, `CARD_LOST`, `GNA` | `loans.member_blocked` |
   | `DEBT`, `DEBT_GUARANTEES`, `DEBT_GUARANTORS`, `DEBT_LINKED_ACCOUNTS` | `loans.member_owes` |
   | `TOO_MANY` | `loans.too_many` |
   | `ISSUED_TO_ANOTHER`, `RETURN_IMPOSSIBLE` | `loans.on_loan_to_another` |
   | `RESERVED`, `RESERVE_WAITING`, `TRANSFERRED`, `PROCESSING`, `RECALLED` | `loans.reserved` |
   | `NOT_FOR_LOAN`, `NOT_FOR_LOAN_FORCING`, `WTHDRAWN`, `ITEM_LOST`, `RESTRICTED` | `loans.not_for_loan` |
   | Any other code | `loans.refused`, with all of Koha's codes, sorted and joined by ", ", as `{reasons}` |

5. The backend never sends a confirmation token or an override, so every loan that needs confirmation is refused. Brief 045 makes two exceptions: "Check out anyway", and a reserved title with a spare copy on the shelf (brief 045, rule 6).
6. If `POST /checkouts` still refuses (Koha's state changed after rule 4), the response is `loans.refused`. This covers 412, 409, and a 403 whose error text is "Checkout not authorized (…)"; for that 403, `{reasons}` is the codes in the parentheses, and otherwise it is "no reason given", a text kept in `errors.en.json` (`ER-011`). Any other 403 is handled as in brief 001.
7. Checkout and due dates are the calendar dates of Koha's date-times in Koha's time zone, not converted. On the test Koha, a loan made at `2026-12-09T00:21:46+08:00` was due `2026-12-23T23:59:00+08:00`; in UTC the checkout date would be a day early.
8. A loan is overdue when its due date-time is earlier than now.
9. `listMemberLoans` returns all current loans and no returned ones, sorted by the exact checkout date-time, the latest first, and loans with the same checkout date-time by item number, lowest first. Koha records each checkout to the second, so the book lent last is at the top, also among books lent on the same day. The maintainer decided this on 2026-12-09. The first build sorted by due date, then by the calendar date of the checkout, then by item number, which put books lent on the same day in item-number order. `_per_page=-1` means no paging in Koha 26.11 (`Koha/REST/Plugin/Objects.pm`).
10. If Koha fails, times out, or cannot be reached, the response is brief 001's masked error, with no partial result.

The test Koha check (`TS-013`) creates and deletes its own member and items, and covers rule 3 (including a barcode that is part of another), rule 4 (`already_on_loan`, `member_expired`, `on_loan_to_another`), rule 7, and rule 9.

## 4. Decisions

| Decision | Instead of | Reason |
| --- | --- | --- |
| Lending is on the member's page. | A separate Lend page. | tundx, 2026-12-08. Find member already opens a member by card number. |
| The page lists current loans in six columns: #, Title, Barcode, Checkout date, Due date, State. | Only this visit's loans; the old system's Patron Type, Done, Renew, L/D Fine, L/D, and Fine columns. | tundx, 2026-12-08. A later brief adds a column when it needs one. |
| Ask Koha first (`GET /checkouts/availability`), then lend (`POST /checkouts`). | Only `POST /checkouts`. | Staff need the reason for a refusal. `POST /checkouts` gives the reasons of a blocked loan only inside its error text, and none for a loan that needs confirmation (Koha 26.11, `Koha/REST/V1/Checkouts.pm`, `add`). On the test Koha it returned only 403 "Checkout not authorized (EXPIRED)" and 412 "Confirmation error", while the availability request named `EXPIRED`, `RENEW_ISSUE`, and `ISSUED_TO_ANOTHER`. |
| No overrides (rule 5). | Letting staff confirm, as Koha's staff interface does. | tundx, 2026-12-08: build the basic version first. Koha's settings therefore decide what is refused (`koha-config.md`, section 4, added by this pull request). |
| Staff may repeat a loan freely. | A lock or a request identifier. | A repeated loan of the same book to the same member gives `RENEW_ISSUE`, which rule 4 reports as "already on loan". On the test Koha, the repeat created no loan. |
| The backend decides "overdue". | The frontend compares dates. | The frontend holds no library rule (`CLAUDE.md`, section 1). |

**Not included:** overrides, a due date chosen by staff, on-site loans, a loan slip, renewing, and returned books, renewals, fines, or lost and damaged books in the table. Returning is brief 008. No new package.

**Expired members cannot borrow.** Koha always refuses them (`C4/Circulation.pm`, `CanBookBeIssued`), and no built feature renews a membership. Until one does, the maintainer changes the expiry date in Koha.

## 5. Failure and retry

`lendBook` makes one write, `POST /checkouts`, which either lends the book or does not. A failure before it lends nothing.

- **Koha fails, times out, or the response is lost.** The book may or may not be lent. Staff scan it again: if it was lent, the response is "Already on loan"; if not, it is lent now. The reloaded "Books on loan" table also shows the outcome.
- **Koha's state changes between the check and the write.** Koha refuses, and rule 6 applies.
- **The backend never repeats `POST /checkouts` by itself** (`EX-010`).

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
