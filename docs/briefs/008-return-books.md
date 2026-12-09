- **Access:** Level 1
- **Last Updated:** 2026-12-09

# 008 — Return books

- **Status:** draft
- **Size:** normal — one write to Koha per scan, which is safe to repeat, and one read; Minioasis handles no money (Koha's fine on a late return is left to a later brief).
- **Changes data in Koha:** yes
- **Related:** `docs/briefs/001-get-item.md` (the Koha connection and the API error contract), `docs/briefs/002-staff-access-control.md` (who may call the API), `docs/briefs/003-add-member.md` (how a card number and a failure are shown), brief 007 (lending, built before this brief), `koha-config.md` (this brief adds section 5)

## 1. Goal

Staff can return a borrowed book by scanning its barcode in Minioasis, so that Koha records the return without anyone opening Koha. When another reader has reserved the book, staff see whom it is for and put it aside.

## 2. What staff do and see

1. Staff choose "Return books" in the sidebar, in a new group "Circulation" between "Members" and "Settings". The page, at the address `/returns`, shows one text box labelled "Barcode" with the keyboard focus, a "Return" button, and below them the list "Recent returns". Pressing Enter in the box is the same as choosing "Return"; a barcode scanner sends Enter itself.
2. **Recent returns** shows the 20 most recent returns that Koha holds, newest first, with the columns Returned (date and time), Title, Barcode, Member, and Due date. Member is the name and the card number, the card number shown as brief 003, part 2, step 8, says. A return whose member Koha no longer holds shows a dash. When Koha holds no return, the list says "No returns yet." If the list cannot be loaded, it shows the failure as brief 003, part 2, step 9, describes it, with a "Try again" button; the box still works.
3. **The box is empty,** or holds only spaces. The page sends nothing and shows below the box: "Scan or type a barcode." The "Return" button is never disabled (`FE-007`).
4. **Sending.** When staff press Enter, the page sends the barcode, empties the box, and keeps the focus in it. While the answer is awaited, a further Enter sends nothing, and what staff type stays in the box; staff wait for the panel before the next scan.
5. **Returned.** A panel above the list shows "Returned", the title, the barcode, the member's name and card number, and the due date. The list is loaded again, and the return is its first row.
6. **Reserved.** When the book is reserved, the panel of step 5 also shows, in bold: "Reserved for {name} ({card number}). Put it on the reservation shelf." ("Reserved. Put it on the reservation shelf." when Koha's answer names no reader.) If Koha found a reservation but did not set the book aside for it, the panel says instead: "This book is reserved, but Koha did not set it aside. Tell the maintainer."
7. **Not on loan, not found, or refused.** The panel shows the title and the detail of part 3. Nothing changed in Koha, except as part 5 says for a refused return.
8. **A server failure, or no usable answer.** The panel shows the failure as brief 003, part 2, step 9, describes it, and below it: "The book may have been returned. Look for it in Recent returns. If it is not there, scan it again." The list is loaded again.
9. The next answer replaces the panel. When the sign-in has ended, the rule of `FE-004` applies, as on every page.

## 3. The API and the rules

| Method | Route | Success | Operation in `contracts/minioasis.openapi.json` |
| --- | --- | --- | --- |
| POST | `/api/v1/returns` | 200 | `returnBook` |
| GET | `/api/v1/returns` | 200 | `listRecentReturns` |

`returnBook` takes the barcode and answers with the return: the title and its Koha number, the barcode, when it was returned, the due date, the member, and the reservation, if any. `listRecentReturns` takes nothing and answers with at most 20 returns in the same shape, without the reservation. The fields are written only in the contract.

| Situation | Status | Public code | Title / detail shown to staff |
| --- | --- | --- | --- |
| The content type is not `application/json`, the body is not a JSON object, or `barcode` is missing or not a string | 400 | `returns.invalid_request` | "Invalid request" / "The request must be a JSON object." |
| The barcode, without the white space around it, is empty or longer than 32 characters | 400 | `returns.invalid_barcode` | "Invalid barcode" / "The barcode must have from 1 to 32 characters." |
| Koha has no item with that barcode | 404 | `returns.book_not_found` | "Book not found" / "No book has the barcode {barcode}." |
| The book is not on loan | 409 | `returns.not_on_loan` | "Not on loan" / "The book with barcode {barcode} is not on loan." |
| Koha refuses the return, or asks for a confirmation other than "not on loan" | 409 | `returns.refused` | "Return refused" / "Koha did not return the book with barcode {barcode}. Tell the maintainer." |
| Koha fails, times out, or cannot be reached | as brief 001 | as brief 001 | as brief 001 (masked, with the trace identifier) |

The 409 uses the existing category "Conflict" (`ER-004`).

**Koha operations.** Write: `POST /checkins` with the body `{"external_id": <barcode>}` and the header `x-koha-embed: checkout.patron,item.biblio,hold.patron`. Read: `GET /checkouts` with `checked_in=true`, `_order_by=-checkin_date`, `_per_page=20`, and the header `x-koha-embed: item.biblio,patron`. Each call has the deadline of brief 001.

**Patron data.** The answers return a member's Koha number, name, and card number, and a reader's name and card number, only to signed-in staff (brief 002). No log line holds any of them. A log line may hold the barcode.

**Rules the backend enforces:**

1. White space around the barcode is removed first, as brief 003, part 3, defines white space and a character. The result must have 1 to 32 characters, or the answer is 400 `returns.invalid_barcode`, without a call to Koha. Letter case is left to Koha.
2. One `returnBook` sends `POST /checkins` exactly once (`EX-010`), with the barcode of rule 1. It never sends `confirmation`, `x-koha-override`, `library_id`, `exempt_fine`, `return_date`, or `dropbox_mode`.
3. Koha's answer to `POST /checkins` is translated (`ER-010`):
   - 200 with a positive `checkout_id` and an embedded `checkout` and `item`: returned, 200.
   - 412 `confirmation_required` whose `confirms` holds only `not_issued`: 409 `returns.not_on_loan`.
   - 412 `confirmation_required` with any other key in `confirms`, or 403 `checkin_blocked`: 409 `returns.refused`.
   - 404 with `error_code` `not_found`: 404 `returns.book_not_found`.
   - Every other answer, as brief 001 translates it: authentication failure (500), unavailable (503), or invalid response (502). A 200 without a positive `checkout_id`, `checkout`, or `item` is an invalid response.
4. The reservation is taken from Koha's `messages`: `hold_auto_filled`, or `hold_found` whose payload `status` is `waiting`, means set aside, with the reader from the embedded `hold.patron`; `hold_found` or `hold_auto_fill_failed` without `hold_auto_filled` means not set aside, without a reader; none of them means no reservation. Every other message is ignored.
5. A member's or reader's name is the first name, a space, and the last name, as Koha holds them; a part that Koha does not hold is left out. When Koha's answer has no patron, the member is `null`.
6. `listRecentReturns` returns Koha's returned loans in Koha's order, at most 20. A loan whose patron Koha no longer holds is listed, with the member `null`. A loan whose book Koha no longer holds (Koha then has no item for it) is listed, with the barcode, the title, and the title's Koha number `null`; the page shows a dash.
7. Dates and times are passed on as Koha sends them, with their offset. The frontend shows the return as date and time and the due date as a date, in the browser's time zone.
8. When Koha fails, times out, or cannot be reached, the answer is brief 001's masked failure.

The test Koha checks (`TS-013`) show rules 2 to 6 against the test Koha: a return of a loaned book, a book that is not on loan (its `last_seen_date` does not change), an unknown barcode, a reserved book that Koha sets aside, and the list, including a loan whose patron was deleted. Each check creates the patron, the book, the loan, and the reservation that it needs, and deletes what Koha lets it delete.

## 4. Decisions

| Decision | Instead of | Why |
| --- | --- | --- |
| Barcode only; nothing recorded for a book not on loan; one branch, no transfers; no damaged books, accompanying materials, backdated returns, or book-drop mode; one box and the 20 most recent returns; the member's name and card number after a return. | Item numbers; recording a shelf scan; Koha's check-in options. | tundx, 2026-12-04. |
| A page of its own in a new sidebar group "Circulation". | Returning on the member's page. | Staff scan a returned book without knowing its member. |
| A reserved book is set aside for its reader by Koha, in the same call as the return, through Koha's system preference `HoldsAutoFill` (`koha-config.md`, section 5). | A second call, `POST /checkins/{checkin_id}/hold_confirmation`; a Confirm button. | tundx, 2026-12-08: no button. Koha's source, `Koha/REST/V1/Checkins.pm` at `v26.11.00`: with `HoldsAutoFill` on, `POST /checkins` fills the reservation itself and adds the message `hold_auto_filled`, or `hold_auto_fill_failed` if it cannot. One write cannot stop half-way; a lost second call could not be repeated, because scanning again answers "not on loan". Test Koha, 26.11, 2026-12-04, preference off: 200 with `hold_found` and the embedded `hold.patron`; the reservation stayed pending. |
| Fines wait for a later brief; Koha still charges them on return. | Show and waive the fine after the return. | tundx, 2026-12-08. |
| One call per scan, with `x-koha-embed`. | Look up the item, return it, then read the member. | Test Koha, 26.11, 2026-12-04: 200 with `checkout_id`, the message `was_returned`, and the embedded `checkout.patron` and `item.biblio`. |
| Minioasis never confirms "not on loan". | Confirm it, as Koha's own page does. | Test Koha, 26.11, 2026-12-04: Koha answered 412 with `confirms` `{"not_issued": …}`, and `last_seen_date` did not change. |
| A refused return and a confirmation that Minioasis does not give are one code, `returns.refused`, telling staff to call the maintainer. | Two codes; telling staff to use Koha. | Staff never open Koha (`CLAUDE.md`, section 1), and either case needs the maintainer. The log keeps Koha's `error_code`. |
| The list is Koha's returned loans, from `GET /checkouts`. | Keep it in the browser; Koha's check-in records. | It must survive a reload and show returns after a lost answer (part 5); Koha has no route that lists check-in records. Test Koha, 26.11, 2026-12-04: returned loans with the embedded book, title, and patron; `patron` `null` after the patron was deleted. |
| The barcode is trimmed and has 1 to 32 characters; letter case is left to Koha. | Refuse spaces around it. | A scanner or a paste can add a space. Koha 26.11 gives an item's `external_id` at most 32 characters. Test Koha, 26.11, 2026-12-04: Koha trimmed the barcode and ignored letter case. |
| No `library_id`. | A setting for the library. | The library has one branch; Koha then uses the service account's library. |

**Least sure of.** Koha marks every `/checkins` route "EXPERIMENTAL"; a later Koha may change it, and the test Koha checks would then fail. A refused return and `hold_auto_filled` have been read in Koha's source but not seen on the test Koha; the check of a reserved book will show `hold_auto_filled` once tundx turns `HoldsAutoFill` on there.

**Left out:** fines and waiving; Koha's other messages about a return (a lifted restriction, a refunded lost-item fee, a changed location), which Koha applies anyway; paging or filtering the list; return by item number. No new package. The focused contract `contracts/checkouts.openapi.json` of brief 007 gains `listCheckouts`, and a new focused contract `contracts/checkins.openapi.json` holds `addCheckin` (`EX-002`).

## 5. Failure and retry

- **The return is sent to Koha once.** Minioasis never repeats it.
- **Koha refuses to start** (401, a 403 other than `checkin_blocked`, 429): staff see the masked failure; nothing changed in Koha.
- **Koha fails** (5xx; Koha's source shows a 500 can follow a recorded return), **the answer is lost** (no connection, a cut-off answer, the deadline), **or it cannot be used** (502): staff see the masked failure, and Koha may have recorded the return. The page loads Recent returns again. If the book is there, it was returned; if not, staff scan it again. If the book was reserved, Koha set it aside, but staff were not told, so the book may go back to the normal shelf while Koha says it waits. This is accepted, because a lost answer is rare; a later reservations brief will list the books that wait.
- **Repeating is safe.** A second scan of a returned book answers "Not on loan" and changes nothing.
- **The reservation** is filled inside the same Koha call, so a return never stops half-way before it. If Koha cannot fill it, the return still stands and staff see step 6's second message.
- **A refused return** (`checkin_blocked`): the book stays on loan, but Koha still records a check-in record, the date last seen, and a local use (Koha's source, `Checkins.pm` at `v26.11.00`). Staff tell the maintainer.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
