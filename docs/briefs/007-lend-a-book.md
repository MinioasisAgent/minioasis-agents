- **Access:** Level 1
- **Last Updated:** 2026-12-09

# 007 — Lend a book

- **Status:** draft
- **Size:** normal. The feature writes to Koha, which rules out the size "small". It is not "risky", because each loan is created by a single Koha request that either succeeds or fails as a whole, and staff can safely repeat a loan whose outcome is unknown (part 5).
- **Changes data in Koha:** yes
- **Related briefs:** 001 (the connection to Koha and the error contract), 002 (staff access control), 003 (the member's page, which this brief extends), 004 (the book limit and the loan period that Koha applies to each member type).

## 1. Goal

Staff can lend a book to a member by scanning the book's barcode on the member's page, and can see on the same page every book that the member currently has on loan, with its due date. Staff therefore never need to open Koha to lend a book.

## 2. What staff do and see

1. Staff open a member's page (brief 003, part 2, step 8), usually from the Find member page (brief 006). Below the member's details, the page shows two sections: "Lend a book" and "Books on loan".
2. The "Lend a book" section contains one text field labelled "Barcode" and a button labelled "Lend". The text field has the keyboard focus when the page opens. A barcode scanner enters the barcode and then presses Enter. Pressing Enter in the text field has the same effect as selecting "Lend". The button is never disabled (`FE-007`).
3. **The text field is empty or contains only spaces.** The page sends no request and shows the message "Scan or type a barcode." below the text field.
4. **Waiting for the response.** While the request is in progress, the page shows "Lending…" below the text field. Pressing Enter or selecting "Lend" again during this time has no effect (`FE-007`). Staff therefore scan the next book only after the response has arrived.
5. **The book is lent.** The page shows "Lent: {title} ({barcode}), due {due date}." below the text field. The text field is cleared and keeps the keyboard focus, so that staff can scan the next book immediately. The page reloads the "Books on loan" table, which now includes the new loan.
6. **The response is an error with the status 400, 404, or 409** (part 3), for example because Koha refuses the loan or because no book has the barcode. The page shows the error's title and detail below the text field. The text field keeps the barcode, with the text selected, so that the next scan replaces it. No book is lent.
7. **The request fails** because Koha returns an error, does not respond in time, or cannot be reached. The page shows the failure below the text field, in the form that brief 003, part 2, step 9, defines, followed by this sentence: "The book may have been lent. Check Books on loan below, or scan it again: if it was lent, Minioasis says so." The page then reloads the "Books on loan" table.
8. **The "Books on loan" table** lists the member's current loans in these columns: #, Title, Barcode, Checkout date, Due date, and State.
   - The # column numbers the rows, starting at 1.
   - Dates are shown in the format `YYYY-MM-DD`.
   - If Koha holds no title or no barcode for a loan, the cell shows a dash.
   - The State column shows "On loan", or "Overdue" if the due date has passed.
   - The rows are sorted by due date, earliest first.
   - The heading above the table reads "Books on loan (N)", where N is the number of loans.
   - If the member has no current loans, the page shows "No books on loan." instead of the table.
   - While the table is loading, the rest of the page can already be used.
9. **The table cannot be loaded.** In place of the table, the page shows the failure in the form that step 7 describes, without the additional sentence, and a "Try again" button that reloads the table. The "Lend a book" section remains usable.
10. **The staff member's sign-in has expired.** The page behaves as `FE-004` defines for every page.

## 3. The API and the rules

| Method | Route | Success status | Operation in `contracts/minioasis.openapi.json` |
| --- | --- | --- | --- |
| GET | `/api/v1/members/{id}/loans` | 200 | `listMemberLoans` |
| POST | `/api/v1/members/{id}/loans` | 201 | `lendBook` |

The request body of `lendBook` has one field, `barcode`. The response of `lendBook` is the new loan, and the response of `listMemberLoans` is the list of the member's current loans. Each loan contains the Koha item number, the Koha bibliographic record number of the title (which brief 012 uses for the cover thumbnail), the barcode, the title, the checkout date, the due date, and whether the loan is overdue. The field names and types are defined only in the contract.

| Situation | HTTP status | Public code | Title / detail shown to staff |
| --- | --- | --- | --- |
| The member id is not a valid Koha patron number. | 400 | `members.invalid_identifier` | As in brief 003. |
| Koha has no patron with that number. | 404 | `members.not_found` | As in brief 003. |
| The content type is not `application/json`, the body is not a JSON object, or `barcode` is missing or is not a string. | 400 | `loans.invalid_request` | "Invalid request" / "The request must be a JSON object." |
| After leading and trailing white space is removed, the barcode is empty or longer than 32 characters. | 400 | `loans.invalid_barcode` | "Invalid barcode" / "Scan or type a barcode of 1 to 32 characters." |
| No item has this barcode. | 404 | `loans.item_not_found` | "Book not found" / "No book has the barcode {barcode}." |
| The book is already on loan to this member. | 409 | `loans.already_on_loan` | "Already on loan" / "This book is already on loan to this member." |
| The member's membership has expired. | 409 | `loans.member_expired` | "Membership expired" / "This member's membership has expired, so the member cannot borrow." |
| Koha blocks the member because of a restriction, overdue books, a lost card, or an invalid address. | 409 | `loans.member_blocked` | "Member cannot borrow" / "Koha does not allow this member to borrow now, for example because of overdue books or a restriction." |
| The member owes more money than Koha allows for borrowing. | 409 | `loans.member_owes` | "Member owes money" / "This member owes more than Koha allows for borrowing." |
| The member already has the maximum number of books that the member type allows. | 409 | `loans.too_many` | "Book limit reached" / "This member already has as many books as the member type allows." |
| The book is on loan to another member. | 409 | `loans.on_loan_to_another` | "On loan to another member" / "This book is on loan to another member. Record its return first." |
| The book is reserved for another member. | 409 | `loans.reserved` | "Reserved" / "This book is reserved for another member." |
| Koha marks the book as not for loan, withdrawn, or lost. | 409 | `loans.not_for_loan` | "Not for loan" / "This book cannot be lent: Koha marks it as not for loan, withdrawn, or lost." |
| Koha refuses the loan for any other reason. | 409 | `loans.refused` | "Loan refused" / "Koha does not allow this loan ({reasons}). Tell the maintainer." If Koha gives no reason, `{reasons}` is replaced by "no reason given". This text is stored in `errors.en.json` with the other texts (`ER-011`). |
| Koha returns an error, does not respond in time, or cannot be reached. | As in brief 001 | As in brief 001 | As in brief 001: a masked error with the trace identifier. |

**Koha requests.** Each Koha request has its own time limit of 10 seconds (brief 001).

- `lendBook` sends four requests, in this order: `GET /patrons/{patron_id}` (read), `GET /items?external_id={barcode}&_match=exact` with the header `x-koha-embed: biblio` (read), `GET /checkouts/availability` (read), and `POST /checkouts` (write).
- `listMemberLoans` sends one request: `GET /patrons/{patron_id}/checkouts` with the header `x-koha-embed: item.biblio` and the parameter `_per_page=-1` (read). If Koha responds with 404 and the `error_code` `not_found`, the backend responds with `members.not_found` (test Koha, Koha 26.11, 2026-12-08).
- The coder copies these operations from Koha's official contract into a new focused contract, `contracts/checkouts.openapi.json`, and copies `listItems` into `contracts/items.openapi.json` (`EX-002`).

**Patron data.** Both routes return only the loans of the member in the route. The backend never writes a member's name or Koha's availability response to the log.

**Rules that the backend enforces:**

1. The backend removes leading and trailing white space from the barcode, using the definitions of white space and of a character in brief 003, part 3. If the result has fewer than 1 or more than 32 characters, the backend responds with 400 `loans.invalid_barcode` and sends no request to Koha.
2. `lendBook` reads the member first. If Koha holds no patron with this number, the backend responds with 404 `members.not_found` and sends no further request. The reason is that Koha's availability request fails with status 500 for a patron that does not exist (test Koha, Koha 26.11, 2026-12-08).
3. The backend finds the item by its complete barcode, using `_match=exact`. Without this parameter, Koha returns every item whose barcode contains the text, so that the barcode `12` would also find the barcode `112`. Koha decides whether upper and lower case are treated as equal. On the test Koha (Koha 26.11, 2026-12-08), with `_match=exact`, the text `minioasis-test-0001` found the item `MINIOASIS-TEST-0001`, and the text `MINIOASIS-TEST` found no item. If no item is found, the backend responds with 404 `loans.item_not_found`, and no book is lent.
4. Before lending, the backend asks Koha whether the loan is allowed (`GET /checkouts/availability`). If Koha's response contains any blocker or any item that requires confirmation, no book is lent. The backend then responds with the code from the first row of the table below that contains one of Koha's codes. A Koha code is a key of the `blockers` or `confirms` object that consists only of the characters `A` to `Z` and `_`; Koha's own `add` operation uses the same test. All other keys contain data, for example another member's name; the backend ignores them and never logs them. The backend also ignores Koha's warnings. As a result, Koha's settings decide some outcomes, for example whether a lost book can be lent (`koha-config.md`, section 4).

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
   | Any other code | `loans.refused`. `{reasons}` is the list of all of Koha's codes, sorted alphabetically and separated by ", ". |

5. The backend never sends Koha a confirmation token or an override. Every loan that Koha would allow only after a confirmation is therefore refused.
6. Koha's state can change between the availability request of rule 4 and the loan itself. If `POST /checkouts` then responds with 412, with 409, or with 403 and the error text "Checkout not authorized (…)", the backend responds with 409 `loans.refused`. For a 403 response, `{reasons}` is the list of codes inside the parentheses; otherwise, `{reasons}` is "no reason given". Any other 403 response is handled as brief 001 defines.
7. The checkout date and the due date are the calendar dates of Koha's date-time values, taken in Koha's time zone without conversion. On the test Koha (Koha 26.11, 2026-12-08), a loan created at `2026-12-09T00:21:46+08:00` was due at `2026-12-23T23:59:00+08:00`. Converted to UTC, the checkout date would have been one day too early.
8. A loan is overdue when Koha's due date-time is earlier than the current time.
9. `listMemberLoans` returns every current loan of the member and no returned loan. The loans are sorted by due date, then by checkout date, then by item number. The backend reads all of them in one request with `_per_page=-1`, which Koha 26.11 treats as "no paging" (`Koha/REST/Plugin/Objects.pm`).
10. If Koha returns an error, does not respond in time, or cannot be reached, the backend responds with brief 001's masked error and returns no partial result.

The test Koha check (`TS-013`) creates a member and items, deletes them afterwards, and demonstrates these rules against the test Koha: rule 3, including a barcode that is part of another barcode; rule 4, for `loans.already_on_loan`, `loans.member_expired`, and `loans.on_loan_to_another`; rule 7; and rule 9.

## 4. Decisions

| Decision | Alternative not chosen | Reason |
| --- | --- | --- |
| Staff lend books on the member's page. | A separate Lend page on which staff first scan the member's card. | tundx decided this on 2026-12-08 on a question card. The Find member page already opens a member by card number. |
| The member's page lists the member's current loans in the columns #, Title, Barcode, Checkout date, Due date, and State. | Showing only the books lent during the current visit. Including the old system's columns Patron Type, Done, Renew, L/D Fine, L/D, and Fine. | tundx decided on 2026-12-08, on a question card, that the page lists loans with their due dates, and chose these six columns in the thread. A later brief that needs another column, for example for renewals or fines, adds it. |
| The backend first asks Koha whether the loan is allowed (`GET /checkouts/availability`), and only then creates the loan (`POST /checkouts`). | Sending only `POST /checkouts` and reading the reason from its error response. | In Koha 26.11 (`Koha/REST/V1/Checkouts.pm`, operation `add`), a blocked loan returns 403 with the reasons only inside the error text, and a loan that requires confirmation returns 412 "Confirmation error" with no reason. Staff need to know the reason. On the test Koha (Koha 26.11, 2026-12-08), the availability request returned `EXPIRED`, `RENEW_ISSUE`, and `ISSUED_TO_ANOTHER` for the three tested cases, while `POST /checkouts` returned only 403 "Checkout not authorized (EXPIRED)" and 412 "Confirmation error". |
| No overrides. Every loan that Koha would allow only after a confirmation is refused (rule 5). | Letting staff confirm the loan, as Koha's own staff interface does. | tundx decided on 2026-12-08 to build the basic version first and to postpone overrides and special cases. As a consequence, Koha's settings decide which loans are refused (`koha-config.md`, section 4, which this pull request adds). |
| Staff may repeat a loan request without restriction. | A lock, or an identifier that marks a repeated request. | The loan is a single write. If the same book is lent to the same member a second time, Koha reports `RENEW_ISSUE`, which rule 4 turns into "already on loan". On the test Koha (Koha 26.11, 2026-12-08), after a loan was created, the availability request returned `RENEW_ISSUE`, and a second `POST /checkouts` returned 412 and created no loan. |
| The backend decides whether a loan is overdue. | The frontend compares the dates. | The frontend holds no library rule (`CLAUDE.md`, section 1). |

**Not included in this brief:** overrides; lending to a member other than the one whose page is open; a due date chosen by staff; on-site loans; a loan slip or receipt; returned books, renewals, fines, and lost or damaged books in the table; and renewing a loan. Returning a book is brief 008. This brief adds no new package.

**Consequence for expired members.** Koha refuses every loan to a member whose membership has expired (`C4/Circulation.pm`, `CanBookBeIssued`, code `EXPIRED`), and no feature built so far renews a membership. Until such a feature exists, the maintainer changes the expiry date in Koha.

## 5. Failure and retry

`lendBook` sends exactly one write request to Koha, `POST /checkouts`, which either creates the loan or does not. Every earlier request only reads data, so a failure before the write lends no book.

- **Koha returns an error, does not respond in time, or the response is lost.** Staff see the message of part 2, step 7. The book may or may not have been lent. Staff scan the book again. If the first request lent the book, the response is "Already on loan" and nothing changes. If it did not, the book is lent now. The "Books on loan" table, which the page reloads after the failure, also shows whether the book was lent.
- **Koha's state changes between the availability request and the loan**, for example because the book was lent in another session. Koha refuses the loan, the backend responds as rule 6 defines, and no book is lent.
- **The backend never repeats `POST /checkouts` automatically** (`EX-010`).

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
