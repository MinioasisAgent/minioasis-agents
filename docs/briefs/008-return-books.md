- **Access:** Level 1
- **Last Updated:** 2026-12-09

# 008 — Return books

- **Status:** draft
- **Size:** normal. Each return is one write to Koha, and repeating it is safe. The feature also reads one list from Koha, and it handles no money.
- **Changes data in Koha:** yes
- **Related:** `docs/briefs/001-get-item.md` (the connection to Koha and the API error contract), `docs/briefs/002-staff-access-control.md` (who may call the API), `docs/briefs/003-add-member.md` (how a card number and a failure are shown), brief 007 (lending books, which is built before this brief), and `koha-config.md` (this brief adds section 5)

## 1. Goal

Staff can return a borrowed book by scanning its barcode in Minioasis, so that Koha records the return and nobody has to open Koha. When another reader has reserved the book, Koha sets the book aside for that reader, and staff see whom the book is for. A reservation is what Koha calls a "hold".

## 2. What staff do and see

1. Staff choose "Return books" in the sidebar. The entry is in a new sidebar group, "Circulation", which is placed between "Members" and "Settings". The page has the address `/returns`. It shows a text box labelled "Barcode", which has the keyboard focus, and a "Return" button. Below them is the list "Recent returns". Pressing Enter in the box has the same effect as choosing "Return". A barcode scanner sends Enter by itself after each barcode.
2. **The list "Recent returns"** shows the 20 most recent returns that Koha holds, with the newest first. Its columns are Returned (the date and time of the return), Title, Barcode, Member, and Due date. The Member column shows the member's name and card number, and the card number is shown as brief 003, part 2, step 8, describes. If Koha no longer holds the member, the Member column shows a dash. If Koha holds no return at all, the list shows "No returns yet." If the list cannot be loaded, the page shows the failure as brief 003, part 2, step 9, describes, together with a "Try again" button. Staff can still return books while the list is not shown.
3. **An empty box.** If the box is empty or holds only spaces when staff press Enter or choose "Return", the page sends nothing and shows "Scan or type a barcode." below the box. The "Return" button is never disabled (`FE-007`).
4. **Sending a barcode.** When staff press Enter, the page sends the barcode, empties the box, and keeps the keyboard focus in the box. Until the answer arrives, pressing Enter again sends nothing, and anything that staff type stays in the box. Staff therefore wait until the result is shown before they scan the next book.
5. **The book was returned.** A result panel above the list shows "Returned", the title, the barcode, the member's name and card number, and the due date. The page then loads the list again, so that this return appears as its first row.
6. **The book is reserved.** If Koha set the returned book aside for a reservation, the result panel of step 5 also shows, in bold type: "Reserved for {name} ({card number}). Put it on the reservation shelf." If Koha's answer does not name the reader, the panel shows "Reserved. Put it on the reservation shelf." instead. If Koha found a reservation but did not set the book aside, the panel shows instead: "This book is reserved, but Koha did not set it aside. Tell the maintainer."
7. **The book is not on loan, is not found, or Koha refuses the return.** The result panel shows the title and the detail that part 3 gives for the case. Nothing has changed in Koha, with the one exception that part 5 describes for a refused return.
8. **A server failure, or an answer that cannot be used.** The result panel shows the failure as brief 003, part 2, step 9, describes. Below the failure it shows: "The book may have been returned. Look for it in Recent returns. If it is not there, scan it again." The page then loads the list again.
9. Each new result replaces the previous one in the result panel. When the staff member's sign-in has ended, the rule of `FE-004` applies, as it does on every page.

## 3. The API and the rules

| Method | Route | Success status | Operation in `contracts/minioasis.openapi.json` |
| --- | --- | --- | --- |
| POST | `/api/v1/returns` | 200 | `returnBook` |
| GET | `/api/v1/returns` | 200 | `listRecentReturns` |

`returnBook` receives a barcode and answers with the return that Koha recorded. The answer holds the title, the title's Koha number, the barcode, the date and time of the return, the due date, the member, and the reservation, if there is one. `listRecentReturns` receives no input and answers with at most 20 returns. Each return in the list has the same fields as the answer of `returnBook`, except the reservation. The names and types of the fields are defined only in the contract.

| Situation | HTTP status | Public error code | Title and detail shown to staff |
| --- | --- | --- | --- |
| The content type is not `application/json`, the body is not a JSON object, or `barcode` is missing or is not a string. | 400 | `returns.invalid_request` | "Invalid request" / "The request must be a JSON object." |
| After the white space around it is removed, the barcode is empty or longer than 32 characters. | 400 | `returns.invalid_barcode` | "Invalid barcode" / "The barcode must have from 1 to 32 characters." |
| Koha has no item with this barcode. | 404 | `returns.book_not_found` | "Book not found" / "No book has the barcode {barcode}." |
| The book is not on loan. | 409 | `returns.not_on_loan` | "Not on loan" / "The book with barcode {barcode} is not on loan." |
| Koha refuses the return, or Koha asks for a confirmation other than the confirmation that the book is not on loan. | 409 | `returns.refused` | "Return refused" / "Koha did not return the book with barcode {barcode}. Tell the maintainer." |
| Koha fails, does not answer within the deadline, or cannot be reached. | As in brief 001 | As in brief 001 | As in brief 001: a masked failure with the trace identifier |

Status 409 belongs to the existing error category "Conflict" (`ER-004`).

**Koha operations.** The return is one write: `POST /checkins`, with the body `{"external_id": <barcode>}` and the header `x-koha-embed: checkout.patron,item.biblio,hold.patron`. The list is one read: `GET /checkouts`, with the query parameters `checked_in=true`, `_order_by=-checkin_date`, and `_per_page=20`, and the header `x-koha-embed: item.biblio,patron`. Each call has the deadline that brief 001 defines.

**Patron data.** The answers contain the member's Koha number, name, and card number, and the reader's Koha number, name, and card number. Only signed-in staff receive them (brief 002). No log entry contains any of these values. A log entry may contain the barcode.

**Rules that the backend enforces:**

1. The backend first removes the white space around the barcode, using the definitions of white space and of a character in brief 003, part 3. The remaining barcode must have from 1 to 32 characters. Otherwise the answer is 400 `returns.invalid_barcode`, and Koha is not called. The backend does not change the letter case of the barcode; Koha compares barcodes without regard to letter case.
2. Each call of `returnBook` sends `POST /checkins` to Koha exactly once (`EX-010`), with the barcode of rule 1. The request never contains `confirmation`, `x-koha-override`, `library_id`, `exempt_fine`, `return_date`, or `dropbox_mode`.
3. The backend translates Koha's answer to `POST /checkins` as follows (`ER-010`):
   - A 200 answer with a positive `checkout_id` and with the embedded objects `checkout` and `item` means that the book was returned. The backend answers 200.
   - A 412 answer with the `error_code` `confirmation_required`, whose `confirms` contains only the key `not_issued`, means that the book is not on loan. The backend answers 409 `returns.not_on_loan`.
   - A 412 answer with the `error_code` `confirmation_required`, whose `confirms` contains any other key, means that Koha asks for a confirmation that Minioasis does not give. A 403 answer with the `error_code` `checkin_blocked` means that Koha refuses the return. In both cases the backend answers 409 `returns.refused`.
   - A 404 answer with the `error_code` `not_found` means that Koha has no item with this barcode. The backend answers 404 `returns.book_not_found`.
   - Every other answer is translated as brief 001 defines: as an authentication failure (500), as an unavailable dependency (503), or as an invalid response (502). A 200 answer without a positive `checkout_id`, without `checkout`, or without `item` is an invalid response.
4. The backend reads the reservation from the `messages` list in Koha's answer:
   - If the list contains `hold_auto_filled`, or contains `hold_found` with the payload `status` equal to `waiting`, Koha has set the book aside. The reader is taken from the embedded object `hold.patron`.
   - Otherwise, if the list contains `hold_found` or `hold_auto_fill_failed`, Koha found a reservation but did not set the book aside. The answer then names no reader.
   - If the list contains none of these three messages, the book has no reservation.
   - The backend ignores every other message.
5. The name of a member or of a reader is the first name, followed by a space and the last name, as Koha holds them. If Koha holds only one of the two parts, the name is that part alone. If Koha's answer contains no patron, the member is `null`.
6. `listRecentReturns` returns Koha's returned loans in the order in which Koha sends them, and at most 20 of them. A loan whose patron Koha no longer holds is included, and its member is `null`. A loan whose book Koha no longer holds is also included. Koha then has no item for the loan, so the barcode, the title, and the title's Koha number are `null`, and the page shows a dash for each of them.
7. The backend passes dates and times on exactly as Koha sends them, including their offset from UTC. The frontend shows the time of the return as a date and a time, and the due date as a date only, both in the browser's time zone.
8. If Koha fails, does not answer within the deadline, or cannot be reached, the answer is the masked failure of brief 001.

The test Koha checks (`TS-013`) show rules 2 to 6 against the test Koha. They cover the return of a book that is on loan, a book that is not on loan (whose `last_seen_date` must not change), an unknown barcode, a reserved book that Koha sets aside, and the list, including a loan whose patron has been deleted. Each check creates the patron, the book, the loan, and the reservation that it needs, and afterwards deletes whatever Koha allows it to delete.

## 4. Decisions

| Decision | Alternative that was rejected | Reason and evidence | Consequence |
| --- | --- | --- | --- |
| Staff identify a book by its barcode only. Nothing is recorded for a book that is not on loan. The library has one branch, so there are no transfers between branches. Damaged books, accompanying materials, backdated returns, and book-drop mode are left out. The page has one text box and the list of the 20 most recent returns. After a return, staff see the member's name and card number. | Identifying books by item number, recording a scan of a book that is on the shelf, and offering the options of Koha's own check-in page. | tundx decided these points on 2026-12-04. | The page stays simple. Unusual returns need the maintainer. |
| Returning books has its own page, in a new sidebar group "Circulation". | Returning books on the member's page. | Staff scan a returned book without knowing who borrowed it. | Staff can return books without first finding the member. |
| Koha sets a reserved book aside for its reader during the same call that records the return. Koha does this when its system preference `HoldsAutoFill` is on (`koha-config.md`, section 5). | Minioasis confirms the reservation with a second call, `POST /checkins/{checkin_id}/hold_confirmation`, either automatically or when staff press a Confirm button. | On 2026-12-08 tundx chose that the book is set aside without a button. Koha's source, `Koha/REST/V1/Checkins.pm` at `v26.11.00`, shows that with `HoldsAutoFill` on, `POST /checkins` fills the reservation itself and adds the message `hold_auto_filled`, or the message `hold_auto_fill_failed` if it cannot. On the test Koha (26.11, 2026-12-04), with the preference off, the return answered 200 with the message `hold_found` and the embedded `hold.patron`, and the reservation stayed pending. | A single write cannot stop half-way between the return and the reservation. A second call could stop half-way, and it could not be repeated, because a second scan of the book answers "Not on loan". The maintainer must turn on `HoldsAutoFill` in the test Koha and in production. |
| Fines are left to a later brief. | Showing the fine after the return and letting staff waive it. | On 2026-12-08 tundx chose to keep this brief small. Showing, collecting, and waiving fines belong together on the member's page. | Koha still charges an overdue fine when a late book is returned, but Minioasis does not show it until the later brief is built. |
| Each return is one call to Koha, and the header `x-koha-embed` makes the answer contain the loan, the member, the book, the title, and the reservation. | Looking up the item first, then returning it, and then reading the member. | On the test Koha (26.11, 2026-12-04), the call answered 200 with `checkout_id`, the message `was_returned`, and the embedded objects `checkout.patron` and `item.biblio`. | Each return has one deadline and one point of failure. |
| Minioasis never confirms that a book that is not on loan should be checked in. | Confirming it, as Koha's own check-in page does. | On the test Koha (26.11, 2026-12-04), Koha answered 412 with `confirms` `{"not_issued": …}` when no confirmation was sent, and the item's `last_seen_date` did not change. | A scan of a book that is not on loan changes nothing in Koha, as tundx decided. |
| A refused return and a confirmation that Minioasis does not give share one public error code, `returns.refused`, which tells staff to contact the maintainer. | Two separate codes, or telling staff to use Koha. | Staff never open Koha (`CLAUDE.md`, section 1), and both cases need the maintainer. | The log still records Koha's own `error_code`, so the maintainer can tell the two cases apart. |
| The list "Recent returns" is made of Koha's returned loans, read with `GET /checkouts`. | Keeping the list in the browser, or reading Koha's check-in records. | The list must survive a page reload, and it must show a return whose answer was lost (part 5). Koha 26.11 has no route that lists check-in records. On the test Koha (26.11, 2026-12-04), the call returned the returned loans with the embedded book, title, and patron, and `patron` was `null` after the patron had been deleted. | Only real returns appear in the list. A scan of a book that is not on loan never appears. |
| The backend removes the white space around a barcode and accepts from 1 to 32 characters. It leaves letter case to Koha. Brief 007 uses the same rule. | Refusing a barcode that has spaces around it. | A scanner or a paste can add a space. Koha 26.11 allows at most 32 characters in an item's `external_id`. On the test Koha (26.11, 2026-12-04), Koha removed the spaces itself and matched the barcode without regard to letter case. | Staff never see an error caused by an invisible space. |
| Minioasis sends no `library_id`. | A setting that names the library. | The library has one branch. Without `library_id`, Koha uses the library of the service account. | There is no setting that could be wrong. |

**What we are least sure of.** Koha marks every `/checkins` route as "EXPERIMENTAL". A later version of Koha may change these routes, and the test Koha checks would then fail, which is their purpose. A refused return and the message `hold_auto_filled` have been read in Koha's source code but not yet seen on the test Koha. The check of a reserved book will show `hold_auto_filled` once tundx has turned on `HoldsAutoFill` in the test Koha.

**Left out.** This brief leaves out fines and waiving fines, the other messages that Koha may send about a return (for example, a lifted restriction, a refunded fee for a lost item, or a changed location), paging or filtering the list, and returning a book by its item number. Koha applies the effects of its other messages whether or not Minioasis shows them. No new package is needed. The focused contract `contracts/checkouts.openapi.json`, which brief 007 adds, gains the operation `listCheckouts`, and a new focused contract, `contracts/checkins.openapi.json`, holds the operation `addCheckin` (`EX-002`).

## 5. Failure and retry

- **The return is sent to Koha only once.** Minioasis never repeats the request.
- **Koha refuses the request before it does anything** (401, a 403 other than `checkin_blocked`, or 429). Staff see the masked failure. Nothing has changed in Koha.
- **Koha fails, the answer is lost, or the answer cannot be used.** Koha fails when it answers with a 5xx status; Koha's source shows that a 500 can follow a return that Koha has already recorded. The answer is lost when the connection fails, the answer is cut off, or the deadline passes. The answer cannot be used when the backend answers 502. In all these cases staff see the masked failure, and Koha may or may not have recorded the return. The page loads the list "Recent returns" again. If the book is in the list, it was returned. If it is not, staff scan it again. If the book was reserved, Koha may have set it aside without staff being told, and the book may then go back to the normal shelf while Koha shows it as waiting for the reader. We accept this, because a lost answer is rare. A later brief about reservations will list the books that are waiting.
- **Repeating a return is safe.** A second scan of a book that has already been returned answers "Not on loan" and changes nothing in Koha.
- **The reservation** is filled within the same call to Koha as the return, so the work cannot stop between the return and the reservation. If Koha cannot fill the reservation, the return still stands, and staff see the second message of part 2, step 6.
- **A refused return** (`checkin_blocked`). The book stays on loan. Koha's source (`Koha/REST/V1/Checkins.pm` at `v26.11.00`) shows that Koha still records a check-in record, the date on which the book was last seen, and a local use. Staff tell the maintainer.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
