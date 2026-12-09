- **Access:** Level 1
- **Last Updated:** 2026-12-09

# 008 — Return books

- **Status:** draft
- **Size:** normal. Each return is one write to Koha, and repeating it is safe. No money is handled.
- **Changes data in Koha:** yes
- **Related:** brief 001 (Koha connection and error contract), brief 002 (staff sign-in), brief 003 (how card numbers and failures are shown), brief 007 (lending, built before this brief), `koha-config.md` section 5 (added by this brief)

## 1. Goal

Staff return a borrowed book by scanning its barcode, so that Koha records the return without anyone opening Koha. If another reader has reserved the book (Koha calls this a "hold"), Koha sets the book aside for that reader, and staff see whom it is for.

## 2. What staff do and see

1. Staff choose "Return books" in a new sidebar group, "Circulation", placed between "Members" and "Settings". The page, at `/returns`, has a "Barcode" text box with the keyboard focus and a "Return" button. Pressing Enter does the same as the button; a barcode scanner sends Enter after each barcode.
2. Below the box, the list "Recent returns" shows the 20 most recent returns, newest first, with the columns Returned (date and time), Title, Barcode, Member (name and card number), and Due date. A value that Koha no longer holds is shown as a dash. If there are no returns, the list shows "No returns yet." If the list cannot be loaded, it shows the failure with a "Try again" button, and staff can still return books.
3. If the box is empty or holds only spaces, the page sends nothing and shows "Scan or type a barcode." The button is never disabled (`FE-007`).
4. When staff press Enter, the page sends the barcode, empties the box, and keeps the focus there. Until the answer arrives, Enter sends nothing, so staff wait for the result before the next scan.
5. **Returned.** A result panel above the list shows "Returned", the title, the barcode, the member's name and card number, and the due date. The list then reloads, with this return at the top.
6. **Reserved.** If Koha set the book aside, the panel also shows in bold: "Reserved for {name} ({card number}). Put it on the reservation shelf." Without a reader's name, it shows "Reserved. Put it on the reservation shelf." If Koha found a reservation but did not set the book aside, the panel shows in bold red: "Internal Error: returns.reservation_not_set_aside. Trace ID {trace identifier}. Tell the maintainer."
7. **Not on loan, not found, or refused.** The panel shows the title and detail from part 3.
8. **Server failure.** The panel shows the failure as brief 003 describes, followed by: "The book may have been returned. Look for it in Recent returns. If it is not there, scan it again." The list reloads.
9. Each result replaces the previous one. When the sign-in has ended, `FE-004` applies.

Card numbers and failures are shown as brief 003, part 2, steps 8 and 9, describe.

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| POST | `/api/v1/returns` | 200 | `returnBook` |
| GET | `/api/v1/returns` | 200 | `listRecentReturns` |

`returnBook` receives a barcode and answers with the title, the title's Koha number, the barcode, the time of the return, the due date, the member, and the reservation, if any. `listRecentReturns` answers with up to 20 returns in the same shape, without the reservation. Fields and types are defined only in `contracts/minioasis.openapi.json`.

| Situation | Status | Code | Title / detail |
| --- | --- | --- | --- |
| Not JSON, not an object, or `barcode` missing or not a string | 400 | `returns.invalid_request` | "Invalid request" / "The request must be a JSON object." |
| Barcode empty or over 32 characters after trimming | 400 | `returns.invalid_barcode` | "Invalid barcode" / "The barcode must have from 1 to 32 characters." |
| No item has this barcode | 404 | `returns.book_not_found` | "Book not found" / "No book has the barcode {barcode}." |
| The book is not on loan | 409 | `returns.not_on_loan` | "Not on loan" / "The book with barcode {barcode} is not on loan." |
| Koha refuses the return or asks for another confirmation | 409 | `returns.refused` | "Return refused" / "Koha did not return the book with barcode {barcode}. Tell the maintainer." |
| Koha fails, times out, or cannot be reached | as brief 001 | as brief 001 | masked, with the trace identifier |

409 is the existing category "Conflict" (`ER-004`).

**Koha calls.** Return (write): `POST /checkins` with `{"external_id": <barcode>}` and `x-koha-embed: checkout.patron,item.biblio,hold.patron`. List (read): `GET /checkouts?checked_in=true&_order_by=-checkin_date&_per_page=20` with `x-koha-embed: item.biblio,patron`. Each call has brief 001's deadline.

**Patron data.** The answers contain the Koha number, name, and card number of the member and of the reader, and go only to signed-in staff. No log entry contains them; a log entry may contain the barcode.

**Rules the backend enforces:**

1. White space around the barcode is removed (as brief 003, part 3, defines it). The rest must have 1 to 32 characters; otherwise the answer is 400 `returns.invalid_barcode` and Koha is not called. Letter case is left to Koha.
2. Each `returnBook` sends `POST /checkins` exactly once (`EX-010`). It never sends `confirmation`, `x-koha-override`, `library_id`, `exempt_fine`, `return_date`, or `dropbox_mode`.
3. Koha's answer is translated as follows (`ER-010`):
   - 200 with a positive `checkout_id` and embedded `checkout` and `item`: returned (200).
   - 412 `confirmation_required` whose `confirms` has only `not_issued`: 409 `returns.not_on_loan`.
   - 412 `confirmation_required` with any other key, or 403 `checkin_blocked`: 409 `returns.refused`.
   - 404 with `error_code` `not_found`: 404 `returns.book_not_found`.
   - Anything else as brief 001 defines (500, 502, or 503). A 200 missing `checkout_id`, `checkout`, or `item` is an invalid response (502).
4. The reservation comes from Koha's `messages`. `hold_auto_filled`, or `hold_found` with payload `status` `waiting`, means set aside, with the reader from `hold.patron`. Otherwise, `hold_found` or `hold_auto_fill_failed` means not set aside, with no reader; the answer then carries the code `returns.reservation_not_set_aside` and the request's trace identifier, and the backend logs Koha's message and `error_code` under that trace identifier. None of these means no reservation. Other messages are ignored.
5. A name is the first name, a space, and the last name; a missing part is left out. With no patron in Koha's answer, the member is `null`.
6. `listRecentReturns` keeps Koha's order and returns at most 20 loans. If Koha no longer holds the patron, the member is `null`. If Koha no longer holds the book, the barcode, title, and title's Koha number are `null`.
7. Dates and times are passed on as Koha sends them, with their UTC offset. The frontend shows the return time as date and time and the due date as a date, in the browser's time zone.

The test Koha checks (`TS-013`) cover rules 2 to 6: a book on loan, a book not on loan (its `last_seen_date` must not change), an unknown barcode, a reserved book that Koha sets aside, and the list, including a loan whose patron was deleted. Each check creates what it needs and deletes what Koha allows.

## 4. Decisions

| Decision | Rejected alternative | Reason and evidence |
| --- | --- | --- |
| Barcode only. Nothing is recorded for a book that is not on loan. No transfers (one branch). Damaged books, accompanying materials, backdated returns, and book-drop mode are left out. One box and 20 recent returns. Staff see the member after a return. | Item numbers; recording a scan of a shelved book; Koha's check-in options. | tundx, 2026-12-04. Unusual returns go to the maintainer. |
| A page of its own. | Returning on the member's page. | Staff scan a returned book without knowing who borrowed it. |
| Koha sets a reserved book aside in the same call as the return, through its system preference `HoldsAutoFill`. | A second call to `POST /checkins/{checkin_id}/hold_confirmation`, automatic or by a button. | tundx chose no button (2026-12-08). Koha's source (`Koha/REST/V1/Checkins.pm`, `v26.11.00`): with `HoldsAutoFill` on, `POST /checkins` fills the reservation and adds `hold_auto_filled`, or `hold_auto_fill_failed`. One call cannot stop half-way; a lost second call could not be repeated, because a rescan answers "Not on loan". Test Koha (2026-12-04, preference off): `hold_found` and `hold.patron` were returned and the reservation stayed pending. The maintainer must turn the preference on in both Kohas. |
| Fines wait for a later brief. | Show and waive the fine after the return. | tundx, 2026-12-08. Koha still charges fines on return; Minioasis shows them later. |
| One call per return, with `x-koha-embed`. | Look up the item, return it, then read the member. | Test Koha (2026-12-04): 200 with `checkout_id`, `was_returned`, `checkout.patron`, and `item.biblio`. One call means one point of failure. |
| Minioasis never confirms a book that is not on loan. | Confirm it, as Koha's own page does. | Test Koha (2026-12-04): Koha answered 412 `{"not_issued": …}` and `last_seen_date` did not change. |
| A refusal and an unsupported confirmation share `returns.refused`. | Two codes; telling staff to use Koha. | Staff never open Koha, and both cases need the maintainer. The log keeps Koha's `error_code`. |
| The list is Koha's returned loans (`GET /checkouts`). | Keep it in the browser; read check-in records. | It must survive a reload and show a return whose answer was lost. Koha 26.11 cannot list check-in records. Test Koha (2026-12-04): returned loans came with book, title, and patron, and `patron` was `null` after deletion. |
| Trim the barcode; 1 to 32 characters; case left to Koha. Brief 007 uses the same rule. | Refuse surrounding spaces. | Scanners and pastes can add spaces. Koha 26.11 allows 32 characters in `external_id`. Test Koha (2026-12-04): Koha trimmed spaces and ignored case. |
| No `library_id`. | A library setting. | One branch; Koha uses the service account's library. |

**Risk.** Koha marks `/checkins` as experimental. `limitation.md` records this risk.

**Left out.** Fines; Koha's other return messages (for example, a lifted restriction or a refunded lost-item fee), whose effects Koha applies anyway; paging or filtering the list; returning by item number. No new package. Brief 007's `contracts/checkouts.openapi.json` gains `listCheckouts`, and a new `contracts/checkins.openapi.json` holds `addCheckin` (`EX-002`).

## 5. Failure and retry

- **Sent once.** Minioasis never repeats the return request.
- **Refused before any work** (401, a 403 other than `checkin_blocked`, 429): staff see the masked failure, and nothing changed.
- **Failure after the request** (5xx, a lost or cut-off answer, the deadline, or a 502): the return may or may not be recorded; Koha's source shows a 500 can follow a recorded return. The list reloads. If the book is listed, it was returned; if not, staff scan again. A reservation set aside in a lost answer is not shown, so the book may go back to the shelf while Koha shows it waiting. This is accepted because lost answers are rare; a later reservations brief will list waiting books.
- **Repeating is safe.** A second scan answers "Not on loan" and changes nothing.
- **Reservation.** It is filled in the same call, so nothing stops between return and reservation. If Koha cannot fill it, the return stands and staff see step 6's last message.
- **Refused return** (`checkin_blocked`): the book stays on loan, but Koha still records a check-in record, last-seen date, and local use (Koha's source). Staff tell the maintainer.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
