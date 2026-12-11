- **Access:** Level 1
- **Last Updated:** 2026-12-11

# 023 — Reservations

- **Status:** draft
- **Size:** normal. The feature writes to Koha, so it is not small. It is not risky, because each reservation and each cancellation is one Koha request that either succeeds or changes nothing, a repeated reservation is refused, and no money is involved.
- **Changes data in Koha:** yes
- **Related briefs:** 007 (check out a reserved book), 008 (a returned book is set aside), 010 (the title search), 017 and 020 (the patron's page).

The Koha behavior in this brief comes from Koha's source at `v26.11.00`: `Koha/REST/V1/Holds.pm` (`add`, `delete`), `C4/Reserves.pm` (`CanBookBeReserved`, `CancelExpiredReserves`), `Koha/Hold.pm` (`cancel`), and `debian/koha-core.koha-common.cron.daily`. Koha calls a reservation a "hold".

## 1. Goal

Staff reserve a title for a patron when every copy is out, see and cancel the patron's reservations, and see which set-aside books wait to be collected, so that they can contact those patrons.

## 2. What staff do and see

**The patron's page** gains a "Reservations" tab beside "Check out" (tundx, 2026-12-11).

1. **The patron's reservations.** The tab shows the table "Reservations ({N})" with the columns #, Title, Reserved on, and State, and a last column without a heading that holds a "Cancel" button. The rows are in the order of "Reserved on", oldest first. State is "Number {n} in the queue", or "Ready for pickup until {last day} ({barcode})" for a book that Koha has set aside, or "Being set aside" for any other state that Koha reports. Without reservations, the tab shows "No reservations." If the table cannot be loaded, the tab shows the failure with a "Try again" button.
2. **Find a title.** Above the table is the field "Find a title". While staff type, the tab shows the first five titles that match, with the search of brief 010, rule 1, and the columns Title, Author, ISBN, and Copies, and a "Reserve" button on each row. If more titles match, it says "More titles match. Type more words." If none match, it says "No title matches this search."
3. **Reserve.** While the request is in progress, the button reads "Reserving…", and every "Reserve" button ignores further presses (`FE-007`). When the reservation is placed, the tab says "Reserved: {title}. The patron is number {n} in the queue.", clears the field, and reloads the table.
4. **Refused.** For a 400, 404, or 409 response (part 3), the tab shows its title and detail, and keeps the field.
5. **Cancel.** "Cancel" asks "Cancel the reservation of {title}?" with "Cancel reservation" and "Keep". While the request is in progress, the button reads "Cancelling…". When it succeeds, the tab says "Reservation cancelled: {title}." and reloads the table. A book that is ready for pickup has no "Cancel" button (decision 4).
6. **Failure.** When Koha fails, times out, or cannot be reached, the tab shows the failure as brief 003, part 2, step 9, defines it, then "Check the reservations below before you try again." and reloads the table.

**"Ready for pickup"** is a new page in the sidebar group "Circulation", after "Return books".

7. The page lists every book that Koha has set aside and that its patron has not yet collected, with the columns Title, Barcode, Patron (name and card number), Mobile, Ready since, and Last day. The rows are in the order of "Last day", earliest first. A row whose last day has passed is red. The list is paged as `FE-008` says, with the total, such as "Total: 4 books".
8. Without such books, the page shows "No books are waiting for pickup." If the list cannot be loaded, the page shows the failure with a "Try again" button.
9. A patron's name opens the patron's page.

## 3. The API and the rules

| Method | Route | Success | Operation | Used by |
| --- | --- | --- | --- | --- |
| GET | `/api/v1/patrons/{id}/reservations` | 200 | `listPatronReservations` | Step 1 |
| POST | `/api/v1/patrons/{id}/reservations` | 201 | `placeReservation` | Step 3 |
| DELETE | `/api/v1/patrons/{id}/reservations/{reservationId}` | 204 | `cancelReservation` | Step 5 |
| GET | `/api/v1/reservations/ready` | 200 | `listReadyReservations` | Step 7 |

Step 2 uses `searchTitles` of brief 010 with `pageSize` 5. `placeReservation` takes `titleId` and returns the new reservation. `listReadyReservations` takes `page` and `pageSize` in the query, as `listRecentReturns` does. `contracts/minioasis.openapi.json` defines the fields; this pull request adds the four routes.

| Situation | Status | Code | Title / detail shown to staff |
| --- | --- | --- | --- |
| The patron id is not valid. | 400 | `patrons.invalid_identifier` | As in brief 003. |
| The title id or reservation id is not a valid Koha number (brief 001, part 3). | 400 | `reservations.invalid_identifier` | "Invalid identifier" / "The identifier must be a valid positive identifier." |
| The body is not a JSON object with a string `titleId`. | 400 | `reservations.invalid_request` | "Invalid request" / "The request must be a JSON object." |
| `page` or `pageSize` is missing or out of range. | 400 | `reservations.invalid_page` | As `returns.invalid_page` (brief 016). |
| Koha has no patron with that number. | 404 | `patrons.not_found` | As in brief 003. |
| Koha has no title with that number. | 404 | `reservations.title_not_found` | "Title not found" / "This title is no longer in the catalogue." |
| The patron has no current reservation with that number. | 404 | `reservations.not_found` | "Reservation not found" / "This reservation no longer exists." |
| The membership has expired. | 409 | `reservations.patron_expired` | "Membership expired" / "This patron's membership has expired, so the patron cannot reserve." |
| The title has no copies. | 409 | `reservations.no_copies` | "No copies" / "This title has no copies to reserve." |
| A copy is on the shelf. | 409 | `reservations.copy_on_shelf` | "Copy on the shelf" / "A copy of this title is on the shelf. Lend that copy instead." |
| The patron has already reserved this title. | 409 | `reservations.already_reserved` | "Already reserved" / "This patron has already reserved this title." |
| The patron holds as many reservations as Koha allows. | 409 | `reservations.limit_reached` | "Reservation limit reached" / "This patron holds as many reservations as allowed." |
| The patron owes more than Koha allows. | 409 | `reservations.patron_owes` | "Patron owes money" / "This patron owes more than Koha allows for reserving." |
| Koha refuses because of a restriction, a lost card, or a bad address. | 409 | `reservations.patron_blocked` | "Patron cannot reserve" / "Koha does not allow this patron to reserve now because of a restriction." |
| Koha refuses for another reason. | 409 | `reservations.refused` | "Reservation refused" / "Koha does not allow this reservation ({reason}). Tell the maintainer." |
| The reservation is ready for pickup. | 409 | `reservations.ready_for_pickup` | "Ready for pickup" / "This book is waiting for the patron. Koha cancels the reservation after its last day." |
| Koha fails, times out, or cannot be reached. | As in brief 001 | | Masked, with the trace identifier. |

**Koha requests,** each with the 10-second time limit of brief 001. The coder copies the operations into a focused contract `contracts/holds.openapi.json` (`EX-002`).

- `listPatronReservations`: `GET /patrons/{patron_id}`, then `GET /patrons/{patron_id}/holds` with `x-koha-embed: biblio,item` and `_per_page=-1`. Both are reads.
- `placeReservation`: the reads `GET /patrons/{patron_id}`, `GET /biblios/{biblio_id}/items` with `_per_page=-1`, and `GET /holds?biblio_id={id}&_per_page=-1`; then the one write `POST /holds`.
- `cancelReservation`: the read `GET /patrons/{patron_id}/holds`, then the one write `DELETE /holds/{hold_id}`.
- `listReadyReservations`: the read `GET /holds?status=W&_order_by=+expiration_date` with `_page`, `_per_page`, and `x-koha-embed: biblio,item,patron`; the total comes from `X-Total-Count` (`EX-014`).

**Patron data.** `listReadyReservations` returns the patron's name, card number, and mobile number. The backend logs neither patron data nor Koha's responses.

**Rules the backend enforces:**

1. Identifiers are checked by brief 001, part 3, and the paging values by the rules of `listRecentReturns`, before Koha is called.
2. `placeReservation` reads the patron first. If Koha has none, the response is `patrons.not_found`. If Koha's `expired` value is true, the response is `reservations.patron_expired`, and nothing is written.
3. If Koha has no title with the number, the response is `reservations.title_not_found`. If the title has no items, the response is `reservations.no_copies`.
4. A copy is on the shelf when its item has no checkout, `lost_status` 0, `withdrawn` 0, and `not_for_loan_status` 0, and no current hold of the title names that item. If any copy is on the shelf, the response is `reservations.copy_on_shelf`, and nothing is written.
5. The write is `POST /holds` with `patron_id`, `biblio_id`, and `pickup_library_id` set to the patron's `library_id`. The backend sends no item, no dates, and no `x-koha-override` header, so Koha's settings decide the limits (`koha-config.md`, section 10).
6. Koha refuses with 409 and an `error_code`, or with 403 and an `error` that ends in "Reason: {status}". The response is the row below that names the code or status.

   | Koha's code or status | Response |
   | --- | --- |
   | `expired` | `reservations.patron_expired` |
   | `hold_limit`, `tooManyReserves`, `tooManyReservesToday` | `reservations.limit_reached` |
   | `tooManyHoldsForThisRecord`, `alreadyReserved` | `reservations.already_reserved` |
   | `debt_limit` | `reservations.patron_owes` |
   | `restricted`, `card_lost`, `bad_address` | `reservations.patron_blocked` |
   | Any other code or status | `reservations.refused`, with it as `{reason}` |

   Any other Koha response is handled as in brief 001.
7. `cancelReservation` cancels only a current hold of this patron. It finds the hold among `GET /patrons/{patron_id}/holds` and otherwise responds with `reservations.not_found`. Koha checks no ownership on `DELETE /holds/{hold_id}`. If the hold has any `status`, the response is `reservations.ready_for_pickup`, and nothing is written. A 404 from the delete is also `reservations.not_found`.
8. A reservation's state is `queued` with Koha's `priority` as its place when `status` is null, `readyForPickup` with the item's barcode and `expiration_date` as its last day when `status` is `W`, and `settingAside` otherwise.
9. In `listReadyReservations`, a row is past its last day when its `expiration_date` is before today in the library's time zone. A value that Koha no longer holds is `null`, as in brief 008, rule 6.
10. If Koha fails, times out, or cannot be reached, the response is brief 001's masked error. The backend never repeats a write by itself (`EX-010`).

The test Koha check (`TS-013`) creates and deletes its own patron, title, and items. It covers rule 4 with a copy on the shelf, a reservation when every copy is on loan, rule 6 for `tooManyHoldsForThisRecord`, rule 7 for another patron's hold and for a waiting hold, a return that sets the book aside and its row in `listReadyReservations`, and a check-out of that book to its patron, which fills the reservation.

## 4. Decisions

1. **Staff reserve on the patron's page** (tundx, 2026-12-11). Reason: staff serve one patron at a time there.
2. **A reservation is for a title, not for one copy.** Reason: any copy serves the patron, and the first copy returned is set aside (brief 008).
3. **A title with a copy on the shelf cannot be reserved** (tundx, 2026-12-11, rule 4). Reason: the patron can take that copy at once. Minioasis checks this itself, because Koha's rule `onshelfholds` is not applied by `POST /holds`: `CanBookBeReserved` does not read it, and only Koha's own pages call `IsAvailableForItemLevelRequest`.
4. **A book that is ready for pickup cannot be cancelled in Minioasis; Koha cancels it after its last day** (rule 7). Reason: `DELETE /holds/{hold_id}` cancels without passing the book to the next patron, and Minioasis cannot return a book that is not on loan (brief 008). Koha's nightly job `cancel_expired_holds.pl` passes the book on, with `ExpireReservesAutoFill` on. Consequence: a patron who no longer wants a set-aside book keeps it from others for at most the pickup days.
5. **Pickup days and the limit are Koha settings that the maintainer changes** (tundx, 2026-12-11: "configurable", 3 days and 5 reservations for now). Reason: both rarely change, and only the maintainer changes settings. `koha-config.md`, section 10, says where.
6. **Staff contact the patron from "Ready for pickup"** (tundx, 2026-12-11), not Koha by email. Reason: it needs no outgoing mail. A book on the pickup shelf that the list no longer shows had its reservation cancelled and goes back to the shelf.
7. **An expired patron cannot reserve** (rule 2). Reason: it matches check-out and renewal.

**Not included:** a reservation of one particular copy, suspending or reordering reservations, a fee for reserving, notices to patrons, and a change of the pickup days or the limit in Minioasis. No new package.

## 5. Failure and retry

Each reservation and each cancellation is one Koha write that either succeeds or changes nothing. A failure before the write changes nothing.

- **Koha fails, times out, or the response is lost after "Reserve".** The reservation may exist. The table reloads (step 6), and a repeated "Reserve" is refused with `reservations.already_reserved`, because Koha allows one reservation of a title per patron (`koha-config.md`, section 10). Repeating is therefore safe.
- **The same after "Cancel".** The table reloads. A repeated "Cancel" of a cancelled reservation responds with `reservations.not_found`, which changes nothing.
- **Koha's state changes between the reads and the write.** A copy returned in that moment lets a reservation through although that copy is on the shelf. This is rare and harmless: staff lend that copy to the patron, which fills the reservation, or cancel it. Any other change makes Koha refuse, and rule 6 or 7 applies.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
