- **Access:** Level 1
- **Last Updated:** 2026-12-28

# 023 — Reservations

- **Status:** built
- **Size:** normal. The feature writes to Koha, so it is not small. It is not risky: each reservation, cancellation, set-aside, and save of a patron type is one Koha request, a repeated reservation or set-aside is refused, a set-aside never touches a loan or a charge, and no money is involved.
- **Changes data in Koha:** yes
- **Changed on 2026-12-26:** a title can be reserved while a copy is on the shelf, and staff fetch such copies from the list "To fetch from the shelf" (part 2, steps 3 and 11 to 13; part 3, rules 4, 10, and 11; decisions 3 and 10). Every reservation is placed as non-priority, so that it never stops a renewal (rule 5; decision 11).
- **Changed on 2026-12-27:** staff confirm the cancellation of a reservation by typing "confirm" (brief 014, part 2, step 7) (part 2, step 4).
- **Changed on 2026-12-28:** a copy whose item type is not for loan cannot be lent (part 3, rule 3), and the ready reservations are ordered by the last day and then by the hold's number. Rule 3 is not built yet.
- **Related briefs:** 004 (the patron types page), 007 (check out a reserved book), 008 (a returned book is set aside), 010 (the title search), 017 and 020 (the patron's page).

The Koha behavior in this brief comes from Koha's source at `v26.11.00`: `Koha/REST/V1/Holds.pm` (`add`, `delete`), `Koha/REST/V1/Checkins.pm` (`add`), `C4/Reserves.pm` (`CanBookBeReserved`, `CanItemBeReserved`, `CancelExpiredReserves`), `Koha/Hold.pm` (`cancel`, `set_waiting`), and `debian/koha-core.koha-common.cron.daily`. Koha calls a reservation a "hold". This brief calls a book that Koha has set aside for its patron "ready for pickup".

## 1. Goal

Staff reserve a title for a patron whenever the title has a copy that can be lent, whether that copy is on the shelf or on loan, see and cancel the patron's reservations, see which reserved books they must fetch from the shelf, see which books are ready for pickup so that they can contact those patrons, and set each patron type's reservation limit and pickup days.

## 2. What staff do and see

**The patron's page** gains the tab "Reservations", after the tabs of briefs 017, 021, and 022 (tundx, 2026-12-11).

1. **The patron's reservations.** The tab shows the table "Reservations ({N})" with the columns #, Title, Reserved on, and State, oldest first. State is "Number {n} in the queue", "Ready for pickup until {last day} ({barcode})", or "Being set aside" for any other state that Koha reports. A row whose state is "Number {n} in the queue" has a "Cancel" button in a last column without a heading. Without reservations, the tab shows "No reservations." If the table cannot be loaded, the tab shows the failure with a "Try again" button.
2. **Find a title.** Above the table is the field "Find a title". While it is empty, no titles are shown. While staff type, the tab shows the first five titles that match, with the search of brief 010, rule 1, and the columns Title, Author, ISBN, and Copies, and a "Reserve" button on each row. If more titles match, it says "More titles match. Type more words." If none match, it says "No title matches this search."
3. **Reserve.** While the request is in progress, the button reads "Reserving…", and every "Reserve" and "Cancel" button ignores further presses (`FE-007`). When the reservation is placed, the tab says "Reserved: {title}. The patron is number {n} in the queue.", clears the field, and reloads the table. If a copy of the title is on the shelf (rule 10 defines it), the message adds: "A copy is on the shelf. Fetch it, then press "Set aside" on the page "Ready for pickup"."
4. **Cancel.** "Cancel" asks "Cancel the reservation of {title}?" with "Cancel reservation" and "Keep", and staff confirm by typing as brief 014, part 2, step 7, says. In this dialog, "Keep" takes the place of "Cancel". While the request is in progress, the button reads "Cancelling…". When it succeeds, the tab says "Reservation cancelled: {title}." and reloads the table.
5. **Refused.** For a 400, 404, or 409 response to "Reserve" or "Cancel" (part 3), the tab shows its title and detail and reloads the table. After "Reserve", the field keeps its text.
6. **Failure.** When Koha fails, times out, or cannot be reached, the tab shows the failure as brief 003, part 2, step 9, defines it, then "Check the reservations below before you try again." and reloads the table.

**"Ready for pickup"** is a new page in the sidebar group "Circulation", after "Return books".

7. The page lists every book that is ready for pickup, with the columns Title, Barcode, Patron (name and card number), Mobile, Ready since, and Last day, earliest last day first. The list is paged as `FE-008` says, with the total, such as "Total: 4 books". A patron's name opens the patron's page.
8. Below the heading, the page says: "Koha cancels a reservation in the night after its last day and gives the book to the next patron in the queue. Put back on the shelf any book on the pickup shelf that this list no longer shows. If a book is still listed after its last day, tell the maintainer."
9. Without such books, the page shows "No books are ready for pickup." If the list cannot be loaded, the page shows the failure with a "Try again" button.

**The patron types page** (brief 004, steps 1, 3, and 7) gains two values after "Fine per day" (tundx, 2026-12-11).

10. "Reservations" is the number of reservations that a patron of the type may hold, a whole number from 0 to 99. "Pickup days" is the number of days that a book ready for pickup waits for the patron, a whole number from 0 to 99. With 0, the last day for pickup is the day on which the book becomes ready for pickup. The table shows both, with "Not set" as brief 004 defines it. Both are required in "Add patron type" and "Change". While a type's pickup days are "Not set", Koha uses its preference `ReservesMaxPickUpDelay`, which is 7 days in a new Koha. While its reservations are "Not set", Koha uses its default circulation rule, and refuses every reservation if that rule sets no limit.

**"To fetch from the shelf"** is a second list on the page "Ready for pickup", above the list of step 7, so that staff see it without scrolling. tundx chose the list on 2026-12-26.

11. The list shows each reserved title that has a copy on the shelf, with the columns Title, Copies on the shelf, Patron (name and card number), and Reserved on, oldest reservation first. The patron is the one first in the title's queue. "Copies on the shelf" shows each copy's barcode with a "Set aside" button beside it. The list is paged as `FE-008` says, with the total, such as "Total: 2 titles". Above the list, the page says: "Take a copy off the shelf, then press Set aside beside its barcode." A patron's name opens the patron's page.
12. **Set aside.** "Set aside" asks "Set aside {barcode} for {name} ({card number})? Take this copy off the shelf first." with "Set aside" and "Cancel" (tundx, 2026-12-26). After "Set aside" in the question, while the request is in progress, the button reads "Setting aside…", and every "Set aside" button ignores further presses (`FE-007`). When it succeeds, the page says in bold "Set aside for {name} ({card number}). Put {barcode} on the reservation shelf." and reloads both lists; the copy now appears in the list of step 7. Without a patron in the response, it says "Set aside. Put {barcode} on the reservation shelf." For a 404 or 409 response, the page shows its title and detail and reloads both lists. When Koha fails, times out, or cannot be reached, the page shows the failure as brief 003, part 2, step 9, defines it, then "Check the lists below before you try again." and reloads both lists. A title or patron that Koha no longer holds is shown as a dash in the list.
13. Without such titles, the list shows "No books to fetch." If the list cannot be loaded, the list shows the failure with a "Try again" button.

## 3. The API and the rules

| Method | Route | Success | Operation | Used by |
| --- | --- | --- | --- | --- |
| GET | `/api/v1/patrons/{id}/reservations` | 200 | `listPatronReservations` | Step 1 |
| POST | `/api/v1/patrons/{id}/reservations` | 201 | `placeReservation` | Step 3 |
| DELETE | `/api/v1/patrons/{id}/reservations/{reservationId}` | 204 | `cancelReservation` | Step 4 |
| GET | `/api/v1/reservations/ready` | 200 | `listReadyReservations` | Step 7 |
| GET | `/api/v1/reservations/to-fetch` | 200 | `listReservationsToFetch` | Step 11 |
| POST | `/api/v1/reservations/set-aside` | 200 | `setAsideCopy` | Step 12 |

Step 2 uses `searchTitles` of brief 010 with `pageSize` 5. `placeReservation` takes `titleId` and returns the new reservation in the new schema `PlacedReservation`, which has the fields of `PatronReservation` and the required boolean `copyOnShelf` (rule 10) for step 3. `PatronReservation` and `listPatronReservations` do not change. `listReservationsToFetch` returns the new schema `ReservationsToFetchPage` with `total` and `titles`; each row holds `titleId` (a string), `title` (a string, or `null` when Koha holds none), `barcodes` (an array of strings), `patron` (`ReturnPerson` of brief 008, or `null` when Koha no longer holds the patron), and `reservedOn` (a date); a row is the new schema `ReservationToFetch`. `setAsideCopy` takes the new schema `CopyToSetAside` with `barcode`. The 409 responses of `placeReservation` lose `reservations.copy_on_shelf`. `setAsideCopy` returns the new schema `SetAsideCopy` with `barcode` and `patron` (`ReturnPerson` of brief 008, or `null` when Koha's response embeds none). `listReadyReservations` and `listReservationsToFetch` take `page` and `pageSize` in the query, as `listRecentReturns` does. `contracts/minioasis.openapi.json` defines the fields. The build of this change commits the shapes named here to the contract first, as brief 015, decision 6, describes.

Step 10 changes `listPatronTypes`, `addPatronType`, and `setPatronTypeLimits`. `PatronType` gains the required fields `reservationsAllowed` and `pickupDays` (`"type": ["integer", "null"]`), and `NewPatronType` and `PatronTypeLimits` gain them as required integers. New required fields would break the frontend's type check before the frontend uses them, so the coordinator adds them to the contract, with the examples, as the first commit of the build, as for brief 021.

| Situation | Status | Code | Title / detail shown to staff |
| --- | --- | --- | --- |
| The patron id is not valid. | 400 | `patrons.invalid_identifier` | As in brief 003. |
| The title id or reservation id is not a valid Koha number (brief 001, part 3). | 400 | `reservations.invalid_identifier` | "Invalid identifier" / "The identifier must be a valid positive identifier." |
| The body is not a JSON object with a string `titleId`. | 400 | `invalid_request` | "Invalid request" / "The request is not in the form that Minioasis expects." |
| `page` or `pageSize` is missing or out of range. | 400 | `reservations.invalid_page` | As `returns.invalid_page` (brief 016). |
| Reservations is not a whole number from 0 to 99. | 400 | `patron_types.invalid_reservations` | "Invalid reservations" / "The reservations must be a whole number from 0 to 99." |
| Pickup days is not a whole number from 0 to 99. | 400 | `patron_types.invalid_pickup_days` | "Invalid pickup days" / "The pickup days must be a whole number from 0 to 99." |
| Koha has no patron with that number. | 404 | `patrons.not_found` | As in brief 003. |
| Koha has no title with that number. | 404 | `reservations.title_not_found` | "Title not found" / "This title is no longer in the catalogue." |
| The patron has no current reservation with that number. | 404 | `reservations.not_found` | "Reservation not found" / "This reservation no longer exists." |
| The membership has expired. | 409 | `reservations.patron_expired` | "Membership expired" / "This patron's membership has expired, so the patron cannot reserve." |
| The title has no copy that can be lent. | 409 | `reservations.no_copies` | "No copies" / "This title has no copies that can be lent." |
| The patron has already reserved this title. | 409 | `reservations.already_reserved` | "Already reserved" / "This patron has already reserved this title." |
| The patron holds as many reservations as the patron type allows. | 409 | `reservations.limit_reached` | "Reservation limit reached" / "This patron holds as many reservations as the patron type allows." |
| The patron owes more than Koha allows. | 409 | `reservations.patron_owes` | "Patron owes money" / "This patron owes more than Koha allows for reserving." |
| Koha refuses because of a restriction, a lost card, or a bad address. | 409 | `reservations.patron_blocked` | "Patron cannot reserve" / "Koha does not allow this patron to reserve now because of a restriction." |
| Koha refuses for another reason. | 409 | `reservations.refused` | "Reservation refused" / "Koha does not allow this reservation ({reason}). Tell the maintainer." |
| The body of `setAsideCopy` is not a JSON object with a string `barcode`. | 400 | `invalid_request` | As above. |
| The trimmed barcode is empty or longer than 32 characters. | 400 | `reservations.invalid_barcode` | "Invalid barcode" / "The barcode must have from 1 to 32 characters." |
| No copy has the barcode given to `setAsideCopy`. | 404 | `reservations.copy_not_found` | "Copy not found" / "No copy has the barcode {barcode}." |
| The copy is on loan, cannot be lent, is already set aside, or its title has no reservation in the queue (rule 11). | 409 | `reservations.cannot_set_aside` | "Cannot set aside" / "The copy {barcode} cannot be set aside now. The lists below show the current state." |
| The reservation is not waiting in the queue. | 409 | `reservations.ready_for_pickup` | "Ready for pickup" / "This book is waiting for the patron. Koha cancels the reservation after its last day." |
| Koha fails, times out, or cannot be reached. | As in brief 001 | | Masked, with the trace identifier. |

**Koha requests,** each with the 10-second time limit of brief 001. The coder copies the hold operations into a focused contract `contracts/holds.openapi.json` (`EX-002`), and adds there `non_priority`, `suspended`, and the list `GET /holds`; `x-koha-override` goes into `contracts/checkins.openapi.json`.

- `listPatronReservations`: `GET /patrons/{patron_id}/holds` with `x-koha-embed: biblio,item` and `_per_page=-1`. A 404 means `patrons.not_found`.
- `placeReservation`: the reads `GET /patrons/{patron_id}`, `GET /biblios/{biblio_id}/items` with `x-koha-embed: biblio.title` and `_per_page=-1`, and `GET /holds?biblio_id={id}&_match=exact&_per_page=-1`; then the one write `POST /holds` with `non_priority` `true`. Koha matches a query value as "contains" unless `_match=exact` is sent: on the test Koha (2026-12-26), `biblio_id=8` returned the hold of title 866.
- `cancelReservation`: the read `GET /patrons/{patron_id}/holds`, where a 404 means `patrons.not_found`; then the one write `DELETE /holds/{hold_id}`.
- `listReadyReservations`: the read `GET /holds?status=W&_order_by=+expiration_date,+hold_id` with `_page`, `_per_page`, and `x-koha-embed: biblio,item,patron`; the total comes from `X-Total-Count` (`EX-014`).
- `listReservationsToFetch`: the reads of rule 10.
- `setAsideCopy`: the reads and the one write of rule 11.
- Step 10: the rules `reservesallowed` and `holds_pickup_period` are read and written with the other limits, by the requests and the reading rules of brief 004, part 3. A save now sets nine rules.

**Patron data.** `listReadyReservations` returns the patron's name, card number, and mobile number, and `listReservationsToFetch` and `setAsideCopy` return the patron's name and card number. The backend logs neither patron data nor Koha's responses.

**Rules the backend enforces:**

1. Identifiers are checked by brief 001, part 3, and the paging values by the rules of `listRecentReturns`, before Koha is called. Reservations and pickup days are checked as part 2, step 10, says, before Koha is called.
2. `placeReservation` reads the patron first. If Koha has none, the response is `patrons.not_found`. If Koha's `expired` value is true, the response is `reservations.patron_expired`, and nothing is written.
3. If `GET /biblios/{biblio_id}/items` responds with 404, the response is `reservations.title_not_found`. A copy can be lent when its `lost_status` is 0, `withdrawn` is 0, and `effective_not_for_loan_status` is 0. Koha sets that field from the copy's own "not for loan" status and, when that is 0, from its item type (test Koha, 26.11, 2026-12-28: every item holds both fields). A copy that only its item type forbids is therefore neither reservable nor a copy on the shelf (rule 10; brief 045, rule 6). Without such a copy, the response is `reservations.no_copies`.
4. If a current hold of the title belongs to the patron, the response is `reservations.already_reserved`, and nothing is written. A copy on the shelf does not stop a reservation (decision 3).
5. The write is `POST /holds` with `patron_id`, `biblio_id`, and `pickup_library_id` set to `MINIOASIS_KOHA_LIBRARY_ID` (brief 003). The backend sends `non_priority` `true` (decision 11), and no item, no dates, and no `x-koha-override` header, so the patron type's rules decide the limit.
6. Koha refuses with 409 and an `error_code`, or with 403 and an `error` that ends in "Reason: {status}". The response is the row below that names the code or status.

   | Koha's code or status | Response |
   | --- | --- |
   | `expired` | `reservations.patron_expired` |
   | `hold_limit`, `tooManyReserves`, `tooManyReservesToday`, `noReservesAllowed` | `reservations.limit_reached` |
   | `tooManyHoldsForThisRecord`, `itemAlreadyOnHold` | `reservations.already_reserved` |
   | `debt_limit` | `reservations.patron_owes` |
   | `restricted`, `card_lost`, `bad_address` | `reservations.patron_blocked` |
   | Any other code or status | `reservations.refused`, with it as `{reason}` |

   Any other Koha response is handled as in brief 001.
7. `cancelReservation` cancels only a current hold of this patron, found among `GET /patrons/{patron_id}/holds`; otherwise the response is `reservations.not_found`. Koha checks no ownership on `DELETE /holds/{hold_id}`. If the hold has any `status`, the response is `reservations.ready_for_pickup`, and nothing is written. A 404 from the delete is also `reservations.not_found`.
8. A reservation's state is `queued`, with Koha's `priority` as its place, when `status` is null; `readyForPickup`, with the item's barcode and `expiration_date` as its last day, when `status` is `W`; and `settingAside` otherwise.
9. If Koha fails, times out, or cannot be reached, the response is brief 001's masked error. The backend never repeats a write by itself (`EX-010`).
10. `listReservationsToFetch` reads every hold with `GET /holds?_per_page=-1` with `x-koha-embed: biblio,patron`, and keeps the holds whose `status` is null and whose `suspended` is false. For each title of those holds, it reads `GET /biblios/{biblio_id}/items` once, and it keeps the holds of a title by comparing `biblio_id` exactly. A copy is on the shelf when it can be lent (rule 3), has no `checked_out_date`, and no hold names it. A title with at least one copy on the shelf gives one row: the title, the barcodes of its copies on the shelf, and the patron of its hold with the lowest `priority`, with that hold's date. The rows are ordered by that date, oldest first, and paged by the backend. A title with no copy on the shelf gives no row. A 404 for a title's items means the title was deleted, and the title gives no row.
11. `setAsideCopy` sets one copy aside for the first patron in its title's queue.
    - **Checks.** It trims the barcode as brief 008, rule 1, does; an empty barcode or one longer than 32 characters gives `reservations.invalid_barcode`, before Koha is called. It reads `GET /items?external_id={barcode}&_match=exact`, as brief 007, rule 3, does; without a copy, the response is `reservations.copy_not_found`. It reads `GET /holds?biblio_id={biblio_id}&_match=exact&_per_page=-1`. The copy must be on the shelf (rule 10), and the title must have a hold whose `status` is null and whose `suspended` is false. Otherwise the response is `reservations.cannot_set_aside`, and nothing is written.
    - **The write.** It sends `POST /checkins` with the body `{"external_id": <barcode>}`, the header `x-koha-embed: hold.patron`, and the header `x-koha-override: not_issued`. Koha's API sets a copy aside only at a check-in, and asks for this confirmation for a copy that is not on loan. On the test Koha (2026-12-26), a hold placed while its copy was on the shelf gave the messages `hold_found`, `not_issued`, and `hold_auto_filled`, and the hold became `W` with the copy, a waiting date, and a last day.
    - **Koha's response.** For a 200, Koha's `messages` alone decide. With `hold_auto_filled`, or `hold_found` with the payload `status` `waiting`, the response is 200 with the patron from `hold.patron`. With `hold_found` otherwise, or `hold_auto_fill_failed`, Koha did not set the copy aside: the backend logs Koha's message under the trace identifier and returns brief 001's masked error, so that staff tell the maintainer With none of these, the reservation ended between the read and the write, and the response is `reservations.cannot_set_aside`; Koha has then recorded a check-in of a copy that was not on loan, which changes no loan and no charge. A 412, or a 403 `checkin_blocked`, is `reservations.cannot_set_aside`. Any other response is handled as in brief 001.

The test Koha check (`TS-013`) creates and deletes its own patron, title, and items, and sets the two reservation preferences of `koha-config.md` only for its run. It covers rule 4 with a reservation placed while a copy is on the shelf and with a second reservation, rule 10 with that title in `listReservationsToFetch`, rule 11 with `setAsideCopy` on that copy and a second press that is refused with `reservations.cannot_set_aside`, a lost copy refused the same way with its `lost_status` unchanged, rule 5 with a renewal of a loan of the title that succeeds while the reservation waits, a reservation when every copy is on loan, rule 6 for `tooManyReserves` with a type that allows 1, rule 7 for another patron's hold and for a hold that is ready for pickup, a return that makes the book ready for pickup with the type's pickup days and its row in `listReadyReservations`, and a check-out of that book to its patron, which fills the reservation.

## 4. Decisions

1. **Staff reserve on the patron's page** (tundx, 2026-12-11). Reason: staff serve one patron at a time there.
2. **A reservation is for a title, not for one copy.** Reason: any copy serves the patron. The copy is either the first one returned (brief 008) or the one that staff set aside from the shelf (step 12).
3. **A title can be reserved while a copy is on the shelf** (rule 4). tundx asked for this on 2026-12-26: "Book can be reserved at anytime as long as it is not unavailable. A patron can reserve books in the library or out of the library." Reason: a patron who is not in the library, for example a patron who uses the Telegram bot (brief 038), cannot take the copy from the shelf, and wants it kept. "Unavailable" means that no copy can be lent (rule 3, `reservations.no_copies`). `POST /holds` places the hold without asking about the shelf, because it ignores Koha's rule `onshelfholds` (test Koha, 2026-12-26). Consequence: Koha does not by itself set aside a copy that is on the shelf, so staff fetch the copy and press "Set aside" (decision 10). Until then, Koha treats every copy of the title as reserved; Minioasis checks out a copy to another patron without a question while enough other copies stay on the shelf, and asks with "Check out anyway" when fewer other copies stay on the shelf than patrons wait (brief 045, rule 6), while renewals are not affected (decision 11).
4. **A reservation that is ready for pickup cannot be cancelled in Minioasis; Koha cancels it in the night after its last day** (rule 7). Reason: `DELETE /holds/{hold_id}` cancels without giving the book to the next patron, and Minioasis checks in a book that is not on loan only to set it aside for a reservation in the queue (rule 11). Koha's nightly job `cancel_expired_holds.pl` gives it to the next patron when `ExpireReservesAutoFill` is on. Consequence: a patron who no longer wants a book keeps it from others for at most the pickup days.
5. **Each patron type sets its own reservation limit and pickup days on the patron types page** (tundx, 2026-12-11: "should be configurable in member type page"; 5 reservations and 3 days for now). Reason: the other limits of a patron type are set there (brief 004). They are Koha's circulation rules `reservesallowed` and `holds_pickup_period`, which Koha applies per patron category (`CanItemBeReserved`, `set_waiting`).
6. **Staff contact the patron from "Ready for pickup"** (tundx, 2026-12-11). Reason: Koha's email notices would need outgoing mail.
7. **An expired patron cannot reserve** (rule 2). Reason: it matches check-out and renewal.
8. **The list shows no red row for a passed last day.** Reason: Koha cancels those reservations every night, so such a row appears only when the nightly job did not run, and the text of step 8 covers that.
9. **Pickup days of 0 are allowed** (the coordinator's recommendation of 2026-12-23, with tundx's request for 0 loan days and renewal days). Reason: tundx keeps a type with a book limit of 0 only to record a person's details, and such a type should not need a number that means nothing. Koha's source at `v26.11.00`, `Koha/Hold.pm`, `set_waiting`, adds the rule's number of days to the day the book becomes ready for pickup, and 0 has no special meaning there; Koha uses `ReservesMaxPickUpDelay` only when the rule is missing or empty. The range was 1 to 99 before, without a recorded reason.

10. **Staff fetch a reserved copy from the shelf and press "Set aside" beside its barcode** (tundx, 2026-12-26: "The book is NOT check out, and now you want the staff to check in. Why not just let the staff to click a btn on the page directly"). This replaces tundx's earlier choice, the same day, of a scan on "Check in". It is the one exception to brief 008's decision that Minioasis never confirms the check-in of a book that is not on loan; `returnBook` does not change. A question before the write asks staff to take the copy first (tundx, 2026-12-26). Reason: staff do not check in a book that was never checked out. Koha's API has no request that only sets a copy aside, so the backend uses Koha's check-in with the confirmation for a copy that is not on loan (rule 11); staff never see it. Rule 11 refuses a lost, withdrawn, or not-for-loan copy before the write, because Koha's check-in would clear a lost status and its charge (`C4/Circulation.pm`, `AddReturn`; `Koha/Item.pm`, `_set_found_trigger`). Consequence: if staff press the button for a copy that is not in their hand, the copy shows as ready for pickup while it is on the open shelf. `listReservationsToFetch` reads all holds in one request and pages in the backend, unlike `EX-014`, because Koha cannot say in one request whether a title has a copy on the shelf. The backend sends one Koha request for each title with a queued hold, which suits a library with few reservations.

11. **A reservation never stops a renewal** (tundx, 2026-12-26: "A borrower of a book can always renew as many times as he wishes up to the renewal limit of his plan."). Every reservation is placed with Koha's flag `non_priority` (rule 5). Reason: Koha refuses to renew any copy of a title while a reservation of the title waits, and no override lifts that for the API; Koha's one setting, `AllowRenewalIfOtherItemsAvailable`, lifts it only while another copy is on the shelf (`C4/Circulation.pm`, `CanBookBeRenewed`; `Koha/REST/V1/Checkouts.pm`, `renew`, overrides only `renewal_limit` and `debt_limit`). `CanBookBeRenewed` skips holds with `non_priority`, and nothing else in Koha's circulation reads the flag. On the test Koha (2026-12-26), with one copy on loan and a non-priority reservation waiting, the loan was renewed twice, and the check-in then set the copy aside for the reservation. Consequence: the renewal limit of the patron type (brief 021) is the only limit; a patron who reserves a book that another patron keeps renewing waits until that patron reaches the limit. A reservation that is not non-priority, such as one written by the data migration or placed by Minioasis before this change, still stops renewals with `renewals.reserved`. Koha's API cannot change the flag of an existing reservation (`PATCH` and `PUT /holds` do not accept it), so the data migration writes the flag, and the maintainer sets it in Koha's database for any older reservation.

**Not included:** a reservation of one particular copy, suspending or reordering reservations, a fee for reserving, and notices to patrons. No new package.

## 5. Failure and retry

Each reservation, cancellation, set-aside, and save is one Koha write. A failure before the write changes nothing.

- **Koha fails, times out, or the response is lost after "Reserve".** The reservation may exist. The table reloads (step 6), and a repeated "Reserve" is refused with `reservations.already_reserved` (rule 4). Repeating is therefore safe.
- **The same after "Cancel".** The table reloads. A repeated "Cancel" responds with `reservations.not_found`, which changes nothing.
- **The same after a save of a patron type.** Brief 004, part 8, applies unchanged.
- **Koha fails, times out, or the response is lost after "Set aside".** The copy may have been set aside. Both lists reload (step 12). A second press for a copy that was set aside is refused with `reservations.cannot_set_aside`, which changes nothing, and the copy is in the list of step 7. Repeating is therefore safe.
- **Koha's state changes between the reads and the write.** Any change that matters makes Koha refuse, and rule 6, 7, or 11 applies. `copyOnShelf` can be out of date by the time staff read it; the list of step 11 shows the current state.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
