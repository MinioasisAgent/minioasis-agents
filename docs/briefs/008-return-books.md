- **Access:** Level 1
- **Last Updated:** 2026-12-26

# 008 — Return books

- **Status:** built
- **Size:** normal. The feature writes to Koha, so it is not small. It is not risky, because each return is one Koha write that staff can safely repeat, and the feature handles no money.
- **Changes data in Koha:** yes
- **Changed on 2026-12-26:** a book that is not on loan, but whose title has a reservation in the queue, is checked in and set aside for the reservation (part 2, step 10; part 3, rules 2, 3, and 8; the decision on books that are not on loan; part 5). Brief 023 allows such reservations since the same day.
- **Related:** Brief 001 defines the Koha connection and the error contract. Brief 002 defines staff sign-in. Brief 003 defines how card numbers and failures are shown. Brief 007 (lending) is built before this brief. This brief adds section 5 of `koha-config.md`.

## 1. Goal

Staff return a borrowed book by scanning its barcode, so that Koha records the return without anyone opening Koha. If another reader has reserved the book (Koha calls this a "hold"), Koha sets the book aside for that reader, and staff see whom it is for.

## 2. What staff do and see

1. Staff choose "Return books" in a new sidebar group, "Circulation", placed between "Members" and "Settings". The page, at `/returns`, has a "Barcode" text box with the keyboard focus and a "Return" button. Pressing Enter does the same as the button; a barcode scanner sends Enter after each barcode.
2. Below the box, the list "Recent returns" shows the 20 most recent returns, newest first, with the columns Returned (date and time), Title, Barcode, Member (name and card number), and Due date. A value that Koha no longer holds is shown as a dash. If there are no returns, the list shows "No returns yet." If the list cannot be loaded, it shows the failure with a "Try again" button, and staff can still return books.
3. If the box is empty or holds only spaces, the page sends nothing and shows "Scan or type a barcode." The button is never disabled (`FE-007`).
4. When staff press Enter, the page sends the barcode, empties the box, and keeps the focus there. Until the answer arrives, Enter sends nothing, so staff wait for the result before the next scan.
5. **The book was returned.** A result panel above the list shows "Returned", the title, the barcode, the member's name and card number, and the due date. The list then reloads, with this return at the top.
6. **The book is reserved.** If Koha set the book aside, the panel also shows in bold: "Reserved for {name} ({card number}). Put it on the reservation shelf." Without a reader's name, it shows "Reserved. Put it on the reservation shelf." If Koha found a reservation but did not set the book aside, the panel shows in bold red: "Internal Error: returns.reservation_not_set_aside. Trace ID {trace identifier}. Tell the maintainer."
7. **The book is not on loan, is not found, or Koha refuses the return.** The panel shows the title and the detail that part 3 gives.
8. **The server fails.** The panel shows the failure as brief 003 describes, followed by: "The book may have been returned. Look for it in Recent returns. If it is not there, scan it again." The list reloads.
9. Each result replaces the previous one. When the sign-in has ended, `FE-004` applies.
10. **A reserved book from the shelf.** When staff scan a copy that is not on loan, can be lent, and belongs to a title with a reservation in the queue, Koha sets the copy aside for a patron in the queue. The panel is green, or yellow with "The copy is marked damaged." for a copy that Koha holds as damaged (brief 044, step 4), and shows "Set aside", the title, the barcode, and the bold text of step 6. If Koha did not set the copy aside, the panel shows the internal error of step 6 instead of the bold text. The list does not change, because the copy was not on loan, and the copy appears in "Ready for pickup" (brief 023). A scan of a copy that is already set aside shows the same panel again, so staff see for whom it is. With "Damaged" ticked, the panel shows "Not on loan" and nothing is written, as brief 044, rule 4, says; staff then scan the copy again without ticking the box.

Card numbers and failures are shown as brief 003, part 2, steps 8 and 9, describe.

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| POST | `/api/v1/returns` | 200 | `returnBook` |
| GET | `/api/v1/returns` | 200 | `listRecentReturns` |

`returnBook` receives a barcode and returns the title, the title's Koha number, the barcode, the time of the return, the due date, the member, and the reservation, if there is one. `BookReturn` gains the required boolean `wasOnLoan`, and `returnedAt` and `dueDate` become `["string", "null"]`; they are `null` only when `wasOnLoan` is `false` (rule 8). The build commits this to the contract first. `listRecentReturns` returns up to 20 returns in the same shape, without the reservation. The contract `contracts/minioasis.openapi.json` defines the fields and their types.

| Situation | Status | Code | Title / detail |
| --- | --- | --- | --- |
| The body is not a JSON object, or `barcode` is missing or is not a string. | 400 | `invalid_request` | "Invalid request" / "The request is not in the form that Minioasis expects." |
| After trimming, the barcode is empty or longer than 32 characters. | 400 | `returns.invalid_barcode` | "Invalid barcode" / "The barcode must have from 1 to 32 characters." |
| No item has this barcode. | 404 | `returns.book_not_found` | "Book not found" / "No book has the barcode {barcode}." |
| The book is not on loan. | 409 | `returns.not_on_loan` | "Not on loan" / "The book with barcode {barcode} is not on loan." |
| Koha refuses the return, or Koha asks for a confirmation other than "not on loan". | 409 | `returns.refused` | "Return refused" / "Koha did not return the book with barcode {barcode}. Tell the maintainer." |
| Koha fails, times out, or cannot be reached. | As brief 001 defines | As brief 001 defines | A masked failure with the trace identifier |

Status 409 belongs to the existing error category "Conflict" (`ER-004`).

**Koha calls.** To return a book, the backend writes `POST /checkins` with the body `{"external_id": <barcode>}` and the header `x-koha-embed: checkout.patron,item.biblio,hold.patron`. To list recent returns, it reads `GET /checkouts?checked_in=true&_order_by=-checkin_date&_per_page=20` with the header `x-koha-embed: item.biblio,patron`. Each call has the deadline of brief 001.

**Patron data.** The answers contain the Koha number, name, and card number of the member and of the reader. Only signed-in staff receive them. No log entry contains them. A log entry may contain the barcode.

**Rules that the backend enforces:**

1. The backend removes the white space around the barcode, as brief 003, part 3, defines white space. The remaining barcode must have 1 to 32 characters. Otherwise the backend returns 400 `returns.invalid_barcode` and does not call Koha. The backend leaves letter case to Koha.
2. The backend sends `POST /checkins` exactly once for each `returnBook` request (`EX-010`), except for the second request of rule 8. It never sends `confirmation`, `library_id`, `exempt_fine`, `return_date`, or `dropbox_mode`, and it sends `x-koha-override` only as rule 8 says.
3. The backend translates Koha's answer as follows (`ER-010`):
   - If Koha returns 200 with a positive `checkout_id` and the embedded `checkout` and `item`, the book was returned, and the backend returns 200.
   - If Koha returns 412 `confirmation_required` and `confirms` contains only `not_issued`, rule 8 applies.
   - If Koha returns 412 `confirmation_required` and `confirms` contains any other key, or if Koha returns 403 `checkin_blocked`, the backend returns 409 `returns.refused`.
   - If Koha returns 404 with the `error_code` `not_found`, the backend returns 404 `returns.book_not_found`.
   - The backend translates every other answer as brief 001 defines, as 500, 502, or 503. A 200 without `checkout_id`, `checkout`, or `item` is an invalid response (502).
4. The backend reads the reservation from Koha's `messages`:
   - If `messages` contains `hold_auto_filled`, or `hold_found` with the payload `status` `waiting`, Koha set the book aside. The backend takes the reader from `hold.patron`.
   - Otherwise, if `messages` contains `hold_found` or `hold_auto_fill_failed`, Koha did not set the book aside. The backend returns no reader, the code `returns.reservation_not_set_aside`, and the request's trace identifier, and it logs Koha's message and `error_code` under that trace identifier.
   - If `messages` contains none of these, the book has no reservation. The backend ignores all other messages.
5. A name is the first name, a space, and the last name. If Koha holds only one part, the name is that part. If Koha's answer contains no patron, the member is `null`.
6. `listRecentReturns` keeps Koha's order and returns at most 20 loans. If Koha no longer holds the patron, the member is `null`. If Koha no longer holds the book, the barcode, the title, and the title's Koha number are `null`.
7. The backend passes dates and times on as Koha sends them, with their UTC offset. The frontend shows the time of the return as a date and a time, and the due date as a date, in the browser's time zone.
8. **A book that is not on loan.** When Koha's 412 response holds only `not_issued`, the backend acts on the item in that response:
   - Koha's 412 response holds the whole item with its title, including `lost_status`, `withdrawn`, `not_for_loan_status`, and `damaged_status` (test Koha, 2026-12-26). If the item cannot be lent (brief 023, rule 3), the backend returns 409 `returns.not_on_loan` and writes nothing. This keeps a lost copy lost and its charge unchanged (briefs 031 and 039).
   - Otherwise it reads `GET /holds?biblio_id={biblio_id}&_per_page=-1` with `x-koha-embed: patron`. If a hold whose `status` is `W` has this item's `item_id`, the copy is already set aside: the backend returns 200 with that hold's patron as the reader and the reservation as set aside, without an error code or trace identifier, and writes nothing. The title, the title's number, the barcode, and the damaged state come from the item of the 412 response, which embeds its title (test Koha, 2026-12-26).
   - Otherwise, if no hold has a null `status` and a false `suspended`, the backend returns 409 `returns.not_on_loan` and writes nothing.
   - Otherwise it sends `POST /checkins` a second time, with the same body and `x-koha-embed`, and with `x-koha-override: not_issued`. A 200 response with a null `checkout_id` and `checkout` is valid here. If its `messages` hold none of the messages of rule 4, because the reservation ended between the read and the write, the backend returns 409 `returns.not_on_loan`. Otherwise rule 4 reads the reservation. A second 412 is `returns.refused`, and every other response is translated as rule 3 says.

   A response of this rule has `wasOnLoan` `false`, `returnedAt`, `dueDate`, and `patron` `null`, and `daysLate` 0. A response for a book on loan has `wasOnLoan` `true`. On the test Koha (2026-12-26), a hold placed while its copy was on the shelf gave, on the second request, the messages `hold_found`, `not_issued`, and `hold_auto_filled`, and the hold became `W` with the item, a waiting date, and a last day. Without a hold in the queue, the same request records a check-in of a book that was not on loan, which is why the backend reads the holds first.

The test Koha checks (`TS-013`) cover rules 2 to 6 and 8. They return a book that is on loan, scan a book that is not on loan and confirm that its `last_seen_date` does not change, scan a copy on the shelf whose title has a reservation in the queue and confirm that the hold is set aside with that copy, scan it again and receive the same reader without a write, scan a lost copy whose title has a reservation in the queue and receive `returns.not_on_loan` with `lost_status` still 1, scan an unknown barcode, return a reserved book that Koha sets aside, and read the list, including a loan whose patron was deleted. Each check creates what it needs and deletes what Koha allows.

## 4. Decisions

| Decision | Rejected alternative | Reason and consequence |
| --- | --- | --- |
| Staff identify a book by its barcode only. Minioasis records nothing for a book that is not on loan, except as rule 8 says. Minioasis leaves out transfers, damaged books, accompanying materials, backdated returns, and book-drop mode. | Identifying books by item number, and offering the options of Koha's own check-in page. | tundx decided this on 2026-12-04. The library has one branch. Staff send unusual returns to the maintainer. |
| Returning books has its own page. | Returning books on the member's page. | Staff scan a returned book without knowing who borrowed it. |
| Koha sets a reserved book aside in the same call as the return, because its system preference `HoldsAutoFill` is on. | A second call to `POST /checkins/{checkin_id}/hold_confirmation`, made automatically or by a button. | tundx chose no button on 2026-12-08. Koha's source (`Koha/REST/V1/Checkins.pm`, `v26.11.00`) shows that with `HoldsAutoFill` on, `POST /checkins` fills the reservation and adds `hold_auto_filled`, or adds `hold_auto_fill_failed`. One call cannot stop half-way. A second call could stop half-way, and staff could not repeat it, because a second scan returns "Not on loan". On the test Koha (2026-12-04), with the preference off, Koha returned `hold_found` and `hold.patron` and left the reservation pending. The maintainer must therefore turn the preference on in both Koha installations. |
| Fines wait for a later brief. | Showing and waiving the fine after the return. | tundx decided this on 2026-12-08. Koha still charges fines on return, and Minioasis shows them later. |
| The backend makes one call per return, with `x-koha-embed`. | Looking up the item, returning it, and then reading the member. | On the test Koha (2026-12-04), one call returned 200 with `checkout_id`, `was_returned`, `checkout.patron`, and `item.biblio`. One call has one point of failure. |
| Minioasis confirms the check-in of a book that is not on loan only when the copy can be lent, its title has a reservation in the queue, and no hold names the copy (rule 8, 2026-12-26). | Confirming every such check-in, as Koha's own page does; or a "Set aside" button on the list "To fetch from the shelf". | On the test Koha (2026-12-04), Koha returned 412 with `{"not_issued": …}`, and `last_seen_date` did not change. Brief 023 now allows a reservation while a copy is on the shelf, and Koha sets a copy aside only at a check-in. tundx chose the scan on 2026-12-26 (brief 023, decision 10). |
| A refused return and an unsupported confirmation share the code `returns.refused`. | Two codes, or telling staff to use Koha. | Staff never open Koha, and both cases need the maintainer. The log keeps Koha's `error_code`. |
| The list consists of Koha's returned loans from `GET /checkouts`. | Keeping the list in the browser, or reading Koha's check-in records. | The list must survive a reload and must show a return whose answer was lost. Koha 26.11 has no route that lists check-in records. On the test Koha (2026-12-04), Koha returned the loans with book, title, and patron, and returned `patron` as `null` after the patron was deleted. |
| The backend trims the barcode, accepts 1 to 32 characters, and leaves letter case to Koha. Brief 007 uses the same rule. | Refusing a barcode with spaces around it. | Scanners and pastes can add spaces. Koha 26.11 allows 32 characters in `external_id`. On the test Koha (2026-12-04), Koha trimmed spaces and ignored letter case. |
| The backend sends no `library_id`. | A setting for the library. | The library has one branch, so Koha uses the service account's library. |

**Risk.** Koha marks `/checkins` as experimental. `limitation.md` records this risk.

**Left out.** This brief leaves out fines, Koha's other messages about a return (for example, a lifted restriction), paging or filtering the list, and returning by item number. Koha applies the effects of its other messages anyway. The brief needs no new package. The backend adds `listCheckouts` to brief 007's `contracts/checkouts.openapi.json`, and adds `addCheckin` in a new `contracts/checkins.openapi.json` (`EX-002`).

## 5. Failure and retry

- The backend sends each return to Koha only once. The second request of rule 8 is not a repeat, because Koha's first response, a 412, wrote nothing.
- If Koha refuses the request before doing any work (401, a 403 other than `checkin_blocked`, or 429), staff see the masked failure, and nothing changed in Koha.
- If Koha fails (5xx), the answer is lost, the deadline passes, or the backend returns 502, Koha may or may not have recorded the return. Koha's source shows that a 500 can follow a recorded return. Staff see the masked failure, and the list reloads. If the book is in the list, it was returned. If it is not, staff scan it again.
- After a lost answer, staff do not see a reservation that Koha set aside, so the book may go back to the shelf while Koha shows it as waiting. This brief accepts the risk, because lost answers are rare. A later reservations brief will list the waiting books.
- Repeating a return is safe. A second scan of a book that Koha did not set aside returns "Not on loan" and changes nothing. A second scan of a copy that Koha set aside, at a return or by rule 8, shows the "Set aside" panel and changes nothing.
- If the second request of rule 8 fails or its response is lost, the copy may have been set aside. Staff scan it again: the scan shows "Set aside" whether Koha set it aside the first time or now.
- Koha fills a reservation in the same call as the return, so the work cannot stop between them. If Koha cannot fill the reservation, the return stands, and staff see the internal error of part 2, step 6.
- If Koha refuses a return with `checkin_blocked`, the book stays on loan. Koha's source shows that Koha still records a check-in record, the last-seen date, and a local use. Staff tell the maintainer.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
