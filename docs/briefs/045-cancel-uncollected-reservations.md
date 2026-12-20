- **Access:** Level 1
- **Last Updated:** 2026-12-20

# 045 — Staff cancel uncollected reservations

- **Status:** draft
- **Size:** normal. The feature writes to Koha, so it is not small. It is not risky, because its two Koha writes can stop half-way only in a state that staff see in the list and can finish by pressing the button again, and no money is involved.
- **Changes data in Koha:** yes
- **Related:** It changes reservations (brief 023) and `koha-config.md`: the page "Ready for pickup" (steps 7 and 8, decisions 4 and 8), and the state text and one refusal text of the patron's "Reservations" tab (step 1, rule 7). It uses the check-in of brief 008 and the library's date of brief 028.

The Koha behavior in this brief comes from Koha's source at `v26.11.00`: `Koha/REST/V1/Holds.pm` (`delete`), `Koha/REST/V1/Checkins.pm` (`add`), `Koha/Hold.pm` (`cancel`, `add_cancellation_request`), `Koha/Holds.pm` (`filter_by_has_cancellation_requests`), `C4/Reserves.pm` (`CancelExpiredReserves`), and `C4/Circulation.pm` (`AddReturn`). A spike on the test Koha (Koha 26.11, 2026-12-20) confirmed the flow of part 3: the cancellation request answered 202 and left the reservation ready for pickup; the check-in without the override answered 412 `not_issued`; with the override it answered 200 with `hold_cancelled` and, when a second patron waited, `hold_auto_filled`, and that patron's reservation was then ready for pickup with a new last day. With nobody waiting, it answered `not_issued` and `hold_cancelled` only. The check-in wrote no line of Koha's return log, so the page "History" (brief 034) does not show it.

## 1. Goal

A book that is ready for pickup waits for its patron until staff cancel the reservation, because some patrons need more time to collect. Koha no longer cancels it at night. When staff cancel, Minioasis passes the book to the next patron in the queue and tells staff where the book goes.

## 2. What staff do and see

**"Ready for pickup"** (brief 023, steps 7 to 9):

1. **Late rows.** A row whose last day is before today has the light red background of a late book (brief 024, step 3). The columns do not change.
2. **The button.** Each row has a "Cancel reservation" button in a last column without a heading. It asks "Cancel the reservation of {title} for {patron name}?" with "Cancel reservation" and "Keep". While the request is in progress, the button reads "Cancelling…", and every "Cancel reservation" button ignores further presses (`FE-007`).
3. **Passed on.** When the next patron in the queue receives the book, the page says "Reservation cancelled: {title}." and then, in bold, "Reserved for {name} ({card number}). Keep it on the reservation shelf." The list reloads and shows the book again, for its new patron, with a new last day.
4. **Nobody waits.** When no other patron has reserved the title, the page says "Reservation cancelled: {title}." and then, in bold, "Nobody else has reserved it. Put it back on the shelf." The list reloads.
5. **Not passed on.** If Koha found the next patron but did not set the book aside, the page says "Reservation cancelled: {title}." and then, in bold red, "Internal Error: reservations.not_passed_on. Trace ID {trace identifier}. Tell the maintainer."
6. **Refused.** For a 400, 404, or 409 response, the page shows its title and detail and reloads the list.
7. **Failure.** When Koha fails, times out, or cannot be reached, the page shows the failure as brief 003, part 2, step 9, defines it, then "Check the list below. If the book is still listed for the same patron, cancel the reservation again." and reloads the list.
8. **The page text.** The text below the heading becomes: "A book waits on the pickup shelf until its patron collects it or you cancel the reservation. A red row has passed its last day. Contact the patron, and cancel the reservation when the patron no longer wants the book or has had enough time. Minioasis then gives the book to the next patron in the queue."

**The patron's "Reservations" tab** (brief 023, step 1):

9. A reservation that is ready for pickup shows "Ready for pickup, last day {last day} ({barcode})" instead of "Ready for pickup until {last day} ({barcode})". Its "Cancel" button stays absent.

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| POST | `/api/v1/reservations/{reservationId}/cancellation` | 200 | `cancelReadyReservation` (new) |

The build commits the contract first, as brief 015, decision 6, describes. The request has no body. `{reservationId}` is `ReadyReservation.id`. The response is the new schema `ReadyReservationCancellation` with four required fields: `title` (string or null), `nextPatron` (the schema `ReadyPatron` without `mobile`, or null), `errorCode` (`"reservations.not_passed_on"` or null), and `traceId` (string or null, set when `errorCode` is set).

| Situation | Status | Code | Title / detail shown to staff |
| --- | --- | --- | --- |
| The reservation id is not a valid Koha number. | 400 | `reservations.invalid_identifier` | As in brief 023. |
| Koha has no current reservation with that number. | 404 | `reservations.not_found` | As in brief 023. |
| The reservation is not ready for pickup. | 409 | `reservations.not_ready` (new) | "Not ready for pickup" / "This reservation is still in the queue. Cancel it on the patron's page." |
| Koha fails, times out, or cannot be reached. | As in brief 001 | | Masked, with the trace identifier. |

The detail of `reservations.ready_for_pickup` (brief 023, rule 7) becomes "This book is waiting for the patron. Cancel the reservation on the page Ready for pickup."

**Koha requests,** each with the 10-second time limit of brief 001, added to the focused contracts `contracts/holds.openapi.json` and `contracts/checkins.openapi.json`:

- The read `GET /holds?hold_id={id}` with `x-koha-embed: biblio,item,cancellation_requested`.
- The write `DELETE /holds/{hold_id}` with `x-koha-override: cancellation-request-flow`, which records a cancellation request and leaves the reservation ready for pickup (202).
- The write `POST /checkins` with `{"external_id": <barcode>}`, `x-koha-override: not_issued`, and `x-koha-embed: hold.patron`. Koha cancels the reservation that has the cancellation request and, because `HoldsAutoFill` is on, sets the book aside for the next patron in the same request.

`nextPatron` holds the next patron's name and card number. The backend logs neither patron data nor Koha's responses.

**Rules the backend enforces:**

1. The reservation id is checked by brief 001, part 3, before Koha is called.
2. The backend reads the reservation. If Koha returns none, the response is `reservations.not_found`. If its `status` is not `W`, the response is `reservations.not_ready`. In both cases nothing is written.
3. The backend sends the cancellation request only when the reservation has none yet. A 404 from it is `reservations.not_found`.
4. The backend then checks the copy in by its barcode, as rule 3 of brief 008 does, with the override `not_issued`.
5. The backend reads Koha's `messages` as brief 008, rule 4, does, and ignores `hold_cancelled` and `not_issued`: `hold_auto_filled`, or `hold_found` with the payload `status` `waiting`, gives `nextPatron` from `hold.patron`; `hold_found` or `hold_auto_fill_failed` otherwise gives `reservations.not_passed_on` with the trace identifier, and the backend logs Koha's message and `error_code` under it; none of these gives `nextPatron` null. A name is formed as in brief 008, rule 5.
6. Any other Koha response is handled as in brief 001. The backend never repeats a write by itself (`EX-010`).

The test Koha check (`TS-013`) creates and deletes its own patrons, title, and copy. It makes a reservation ready for pickup with a second patron in the queue, cancels it, and confirms that the book is ready for pickup for the second patron. It cancels that one too and confirms that nobody waits. It stops after the cancellation request once, presses again, and confirms that the book passes on and that Koha holds no reservation twice cancelled. It also confirms `reservations.not_ready` for a reservation in the queue.

## 4. Decisions

1. **Koha no longer cancels a reservation that is ready for pickup** (tundx, 2026-12-20). Reason: some patrons need more time, and only staff can judge that. Consequence: `koha-config.md` sets `ExpireReservesMaxPickUpDelay` to "Don't allow", so Koha's nightly job (`CancelExpiredReserves`) skips reservations that are ready for pickup. A book stays on the shelf until staff act, and the red row reminds them. The patron type's pickup days now only set the last day after which the row turns red. This replaces brief 023, decisions 4 and 8.
2. **Minioasis passes the book on with a cancellation request and a check-in,** which is the way Koha's own returns page does it. Reason: `DELETE /holds/{hold_id}` alone cancels without giving the book to the next patron (`Koha/Hold.pm`, `cancel` without `autofill`), and the REST API has no request that does both. A check-in of a copy that is not on loan needs the override `not_issued`; brief 008 never sends it, because a scan on "Return books" of a book that is not on loan is a mistake, whereas here the copy is known to be on the pickup shelf.
3. **Only one cancellation request for each reservation** (rule 3). Reason: Koha's table of cancellation requests has no unique key, and the check-in cancels each reservation once for each request (`filter_by_has_cancellation_requests` joins them), so a second request would make the check-in fail. On the test Koha, a check-in after two requests answered 500, after Koha had already cancelled the reservation and before it looked for the next patron.
4. **Staff cancel a reservation that is ready for pickup only on "Ready for pickup".** Reason: the response tells staff where the book goes next, and that page is where staff look after the pickup shelf.

**Not included:** a charge for a book that is not collected, a message to the patron, and a way to cancel without passing the book on. No new package.

## 5. Failure and retry

- **Koha fails before the cancellation request is recorded.** Nothing changed. The row stays, and staff press the button again.
- **The cancellation request is recorded, and the check-in fails or its response is lost.** If the check-in did not happen, the reservation is still ready for pickup with its request, the row stays, and a second press skips the request (rule 3) and checks the copy in. If the check-in happened, the row has gone or shows the next patron, and staff follow the list.
- **The patron collects the book after the request and before the check-in.** Koha's check-out fills the reservation, so the read finds none, and a second press gives `reservations.not_found`.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
