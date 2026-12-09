- **Access:** Level 1
- **Last Updated:** 2026-12-08

# 007 — Lend a book

- **Status:** draft
- **Size:** normal — it writes to Koha, but with one call that either lends the book or does not, and staff may simply scan again.
- **Changes data in Koha:** yes
- **Related:** brief 003 (the member's page, which this brief extends), brief 001 (the Koha connection and the error contract), brief 002 (who may call the API), brief 004 (the book limit and loan days that Koha applies).

## 1. Goal

Staff can lend a book to a member on the member's page by scanning the book's barcode, and see the books the member has on loan with their due dates, so that staff never open Koha to lend a book.

## 2. What staff do and see

1. Staff open a member's page (brief 003, part 2, step 8), usually from Find member (brief 006). Below the member's record the page shows two parts: "Lend a book" and "Books on loan".
2. **Lend a book** has one text box labelled "Barcode" with the keyboard focus, and a "Lend" button. A barcode scanner types the barcode and presses Enter; pressing Enter in the box is the same as choosing "Lend". The button is never disabled (`FE-007`).
3. **The box is empty,** or holds only spaces. The page sends nothing and shows below the box: "Scan or type a barcode."
4. **The book is lent.** Below the box the page shows "Lent: {title} ({barcode}), due {due date}." The box is emptied and keeps the focus, so staff scan the next book. While the answer is awaited, the page shows "Lending…" below the box, and a further press of Enter or "Lend" does nothing (`FE-007`), so staff scan the next book after the answer. The list "Books on loan" is loaded again and holds the new book.
5. **Any 400, 404, or 409 answer** (part 3), such as a refusal by Koha or an unknown barcode. The page shows the title and the detail of the answer below the box. The box keeps the barcode, selected, so that the next scan replaces it. Nothing is lent.
6. **A failure** (Koha fails, times out, or cannot be reached). The page shows it below the box as brief 003, part 2, step 9, describes it, followed by: "The book may have been lent. Check Books on loan below, or scan it again: if it was lent, Minioasis says so." The list "Books on loan" is loaded again.
7. **Books on loan** is a table of the member's current loans, with these columns: #, Title, Barcode, Checkout date, Due date, State. # counts the rows from 1. Dates are shown as `YYYY-MM-DD`; a title or barcode that Koha does not hold is shown as a dash. State is "On loan", or "Overdue" when the due date has passed. The rows are ordered by due date, earliest first. Above the table: "Books on loan (N)". With no loan: "No books on loan." While the list loads, the rest of the page is already usable.
8. **The list cannot be loaded.** In place of the table the page shows the failure as in step 6, without the sentence that follows it there, and a "Try again" button that loads the list again. "Lend a book" stays usable.
9. When the sign-in has ended, the rule of `FE-004` applies, as on every page.

## 3. The API and the rules

| Method | Route | Success | Operation in `contracts/minioasis.openapi.json` |
| --- | --- | --- | --- |
| GET | `/api/v1/members/{id}/loans` | 200 | `listMemberLoans` |
| POST | `/api/v1/members/{id}/loans` | 201 | `lendBook` |

`lendBook` takes one field, `barcode`, and answers with the new loan; `listMemberLoans` answers with the current loans. A loan holds the Koha item number, the Koha number of the title (for brief 012's cover thumbnail), the barcode, the title, the checkout date, the due date, and whether it is overdue. The fields and their types are written only in the contract.

| Situation | HTTP status | Public code | Title / detail shown to staff |
| --- | --- | --- | --- |
| The member id is not a valid Koha number | 400 | `members.invalid_identifier` | as brief 003 |
| Koha has no patron with that number | 404 | `members.not_found` | as brief 003 |
| The content type is not `application/json`, the body is not a JSON object, or `barcode` is missing or not a string | 400 | `loans.invalid_request` | "Invalid request" / "The request must be a JSON object." |
| The barcode, without the white space around it, is empty or longer than 32 characters | 400 | `loans.invalid_barcode` | "Invalid barcode" / "Scan or type a barcode of 1 to 32 characters." |
| No item has the barcode | 404 | `loans.item_not_found` | "Book not found" / "No book has the barcode {barcode}." |
| The book is already on loan to this member | 409 | `loans.already_on_loan` | "Already on loan" / "This book is already on loan to this member." |
| The membership has expired | 409 | `loans.member_expired` | "Membership expired" / "This member's membership has expired, so the member cannot borrow." |
| Koha blocks the member: a restriction, overdue books, a lost card, or no valid address | 409 | `loans.member_blocked` | "Member cannot borrow" / "Koha does not allow this member to borrow now, for example because of overdue books or a restriction." |
| The member owes more than Koha allows | 409 | `loans.member_owes` | "Member owes money" / "This member owes more than Koha allows for borrowing." |
| The member has as many books as the member type allows | 409 | `loans.too_many` | "Book limit reached" / "This member already has as many books as the member type allows." |
| The book is on loan to another member | 409 | `loans.on_loan_to_another` | "On loan to another member" / "This book is on loan to another member. Record its return first." |
| The book is reserved for another member | 409 | `loans.reserved` | "Reserved" / "This book is reserved for another member." |
| The book is not for loan, withdrawn, or lost | 409 | `loans.not_for_loan` | "Not for loan" / "This book cannot be lent: Koha marks it as not for loan, withdrawn, or lost." |
| Koha refuses for any other reason | 409 | `loans.refused` | "Loan refused" / "Koha does not allow this loan ({reasons}). Tell the maintainer." When Koha names no reason, `{reasons}` is "no reason given", a text kept with the others in `errors.en.json` (`ER-011`). |
| Koha fails, times out, or cannot be reached | as brief 001 | as brief 001 | as brief 001 (masked, with the trace identifier) |

**Koha operations.** `lendBook`: `GET /patrons/{patron_id}` (read), `GET /items?external_id=&_match=exact` with `x-koha-embed: biblio` (read), `GET /checkouts/availability` (read), `POST /checkouts` (write). `listMemberLoans`: `GET /patrons/{patron_id}/checkouts` with `x-koha-embed: item.biblio` and `_per_page=-1` (read); its 404 with `error_code` `not_found` is `members.not_found` (test Koha, 26.11, 2026-12-08). Each call has its own deadline of 10 seconds (brief 001). The operations are copied into a new focused contract `contracts/checkouts.openapi.json` and, for `listItems`, into `contracts/items.openapi.json` (`EX-002`).

**Patron data.** Both routes return only the member's own loans. No log line holds a member's name or Koha's availability answer.

**Rules the backend enforces:**

1. White space around the barcode is removed first, as brief 003, part 3, defines white space and a character. The result must have 1 to 32 characters, or the answer is 400 `loans.invalid_barcode`, without a call to Koha.
2. `lendBook` reads the member first; a member that Koha does not hold is 404 `members.not_found`, and nothing else is called. Test Koha, 26.11, 2026-12-08: the availability call for a patron that does not exist answered 500.
3. The item is found by its whole barcode, with `_match=exact`; without it Koha matches any part, so `12` would also find `112`. Letter case is left to Koha. Test Koha, 26.11, 2026-12-08, with `_match=exact`: `minioasis-test-0001` found `MINIOASIS-TEST-0001`, and `MINIOASIS-TEST` found nothing. No item is 404 `loans.item_not_found`, and nothing is lent.
4. Before it lends, the backend asks Koha whether the loan is allowed (`GET /checkouts/availability`). If Koha names any blocker or any point that needs confirmation, nothing is lent, and the answer is the first row of this table that matches one of Koha's codes. A code is a key of `blockers` or `confirms` that consists only of `A` to `Z` and `_`, as in Koha's own `add`; the other keys carry data, such as another member's name, and are ignored and never logged. Koha's warnings are ignored, so Koha's settings decide, for example, whether a lost book is lent (`koha-config.md`, section 4).

   | Koha's codes | Answer |
   | --- | --- |
   | `RENEW_ISSUE`, `NO_MORE_RENEWALS` | `loans.already_on_loan` |
   | `EXPIRED` | `loans.member_expired` |
   | `DEBARRED`, `USERBLOCKEDOVERDUE`, `USERBLOCKEDNOENDDATE`, `USERBLOCKEDWITHENDDATE`, `CARD_LOST`, `GNA` | `loans.member_blocked` |
   | `DEBT`, `DEBT_GUARANTEES`, `DEBT_GUARANTORS`, `DEBT_LINKED_ACCOUNTS` | `loans.member_owes` |
   | `TOO_MANY` | `loans.too_many` |
   | `ISSUED_TO_ANOTHER`, `RETURN_IMPOSSIBLE` | `loans.on_loan_to_another` |
   | `RESERVED`, `RESERVE_WAITING`, `TRANSFERRED`, `PROCESSING`, `RECALLED` | `loans.reserved` |
   | `NOT_FOR_LOAN`, `NOT_FOR_LOAN_FORCING`, `WTHDRAWN`, `ITEM_LOST`, `RESTRICTED` | `loans.not_for_loan` |
   | any other code | `loans.refused`, with Koha's upper-case codes, sorted and joined with ", ", as `{reasons}` |

5. The backend never sends Koha a confirmation token or an override. A loan that Koha wants confirmed is refused.
6. If `POST /checkouts` answers 412, 409, or 403 with the error text "Checkout not authorized (…)" (Koha's state changed after the check of rule 4), the answer is 409 `loans.refused`, with the codes inside the parentheses of a 403 as `{reasons}`, or "no reason given". Any other 403 is translated as brief 001 translates it.
7. The due date and the checkout date are the calendar dates of Koha's own date-times, in Koha's time zone, without conversion. Test Koha, 26.11, 2026-12-08: a loan made at `2026-12-09T00:21:46+08:00` was due `2026-12-23T23:59:00+08:00`; in UTC the checkout date would be a day early.
8. `overdue` is true when Koha's due date-time is earlier than the current time.
9. `listMemberLoans` returns every current loan of the member (not returned ones), ordered by due date, then by checkout date, then by item number. It reads them in one call with `_per_page=-1`, which Koha 26.11 treats as "no paging" (`Koha/REST/Plugin/Objects.pm`).
10. When Koha fails, times out, or cannot be reached, the answer is brief 001's masked failure, and nothing is returned in part.

The test Koha check (`TS-013`) shows rule 3 (with a barcode that is part of another), rules 4 (`already_on_loan`, `member_expired`, `on_loan_to_another`), 7, and 9 against the test Koha, with a member and items that it creates and deletes.

## 4. Decisions

| Decision | Instead of | Why |
| --- | --- | --- |
| Lending is a part of the member's page. | A separate Lend page where staff scan the member's card first. | tundx, 2026-12-08, on a question card. Find member already opens a member by card number. |
| The member's page lists the member's current loans. Columns: #, Title, Barcode, Checkout date, Due date, State. | Only the books lent in this visit. The old system's columns Patron Type, Done, Renew, L/D Fine, L/D, and Fine. | tundx, 2026-12-08: on a question card, a list with due dates; in the thread, these six columns. A later brief that needs another column, such as renew or fines, adds it. |
| Ask Koha first (`GET /checkouts/availability`), then lend with `POST /checkouts`. | Only `POST /checkouts`, and read its error. | Koha 26.11 source, `Koha/REST/V1/Checkouts.pm`, `add`: a blocked loan answers 403 with the reasons only inside the error text, and a loan that needs confirmation answers 412 "Confirmation error" with no reason at all. Staff need the reason. Test Koha, 26.11, 2026-12-08: the availability call named `EXPIRED`, `RENEW_ISSUE`, and `ISSUED_TO_ANOTHER` for the three cases; `POST /checkouts` answered them with 403 "Checkout not authorized (EXPIRED)" and 412 "Confirmation error". |
| No overrides: whatever Koha wants confirmed is refused (rule 5). | Let staff confirm, as Koha's own screen does. | tundx, 2026-12-08: the plain version first; overrides and special cases wait. The consequence is that Koha's settings decide what is refused (`koha-config.md`, section 4, which this pull request adds). |
| Lending may be repeated freely. | A lock or a request identifier. | One write, and Koha answers a second loan of the same book to the same member with `RENEW_ISSUE`, which rule 4 turns into "already on loan". Test Koha, 26.11, 2026-12-08: after the loan, the availability call answered `RENEW_ISSUE`, and a second `POST /checkouts` answered 412 and lent nothing. |
| The backend decides "overdue". | The frontend compares dates. | The frontend holds no library rule (`CLAUDE.md`, section 1). |

**Left out:** overrides; lending to a member who is not on the page; a due date chosen by staff; on-site loans; a loan slip or receipt; returned books, renewals, fines, and lost or damaged in the list; renewing. Return is brief 008. No new package.

**Consequence for expired members.** Koha refuses every loan to an expired member (`C4/Circulation.pm`, `CanBookBeIssued`, `EXPIRED`), and no built feature renews a membership. Until one does, the maintainer changes the expiry date in Koha.

## 5. Failure and retry

`lendBook` makes one write, `POST /checkouts`, which lends the book or does not. Everything before it only reads, so a failure there lends nothing.

- **Koha fails, times out, or the answer is lost on the way.** Staff see step 6. The book may or may not be lent. Staff scan it again: if it was lent, the answer is "already on loan" and nothing changes; if not, it is lent now. The list "Books on loan", loaded again after the failure, also shows it.
- **Koha's state changes between the check and the loan** (for example another session lends the book): Koha refuses, rule 6, and nothing is lent.
- **No retry is automatic.** The backend never repeats `POST /checkouts` by itself (`EX-010`).

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
