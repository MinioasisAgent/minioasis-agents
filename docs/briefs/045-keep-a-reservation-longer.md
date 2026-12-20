- **Access:** Level 1
- **Last Updated:** 2026-12-20

# 045 — Keep a reservation longer

- **Status:** draft
- **Size:** normal. The feature writes to Koha, so it is not small. It is not risky, because one Koha request either changes the last day or changes nothing, staff can repeat it safely, and no money is involved.
- **Changes data in Koha:** yes
- **Related:** It changes the page "Ready for pickup" of brief 023 (steps 7 and 8). The library's date is the one of brief 028.

The Koha behavior in this brief comes from Koha's source at `v26.11.00`: `Koha/REST/V1/Holds.pm` (`edit`), `C4/Reserves.pm` (`ModReserve`, `CancelExpiredReserves`), and `Koha/Hold.pm` (`cancel`).

## 1. Goal

When a patron asks the library to keep a book that is ready for pickup for longer than the pickup days, staff move the reservation's last day to a later date, so that Koha does not pass the book to the next patron that night. Every other uncollected reservation is still cancelled by Koha at night, as brief 023 describes.

## 2. What staff do and see

1. **The button.** On "Ready for pickup", each row gains a "Keep longer" button in a last column without a heading.
2. **The dialog.** "Keep longer" opens a dialog with the heading "Keep longer", the line "{title} for {patron name} ({card number})", the date field "Last day", and the buttons "Save" and "Back". The field starts with the row's last day, or with today if that day has passed. Without a patron, the line shows only the title.
3. **Saving.** While the request is in progress, the button reads "Saving…" and ignores further presses (`FE-007`). When the last day is saved, the dialog closes, the page says "Kept until {last day}: {title}.", and the list reloads. The row then shows the new last day, and the patron's "Reservations" tab shows "Ready for pickup until {last day}".
4. **An invalid date.** For `reservations.invalid_last_day`, the dialog stays open and shows the detail below the field.
5. **Refused.** For any other 400, 404, or 409 response, the dialog closes, and the page shows its title and detail and reloads the list.
6. **Failure.** When Koha fails, times out, or cannot be reached, the dialog closes, and the page shows the failure as brief 003, part 2, step 9, defines it, then "Check the list below before you try again." and reloads the list.
7. **The page text.** The text below the heading (brief 023, step 8) becomes: "Koha cancels a reservation in the night after its last day and gives the book to the next patron in the queue. If a patron asks for more time, press Keep longer before the end of the last day. Put back on the shelf any book on the pickup shelf that this list no longer shows. If a book is still listed after its last day, tell the maintainer."

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| PUT | `/api/v1/reservations/{reservationId}/last-day` | 204 | `setReservationLastDay` (new) |

The build commits the contract first, as brief 015, decision 6, describes. The request body is the new schema `ReservationLastDay`, an object with one required field, `lastDay`, a string in the form `YYYY-MM-DD`. `{reservationId}` is `ReadyReservation.id`.

| Situation | Status | Code | Title / detail shown to staff |
| --- | --- | --- | --- |
| The reservation id is not a valid Koha number. | 400 | `reservations.invalid_identifier` | As in brief 023. |
| The body is not a JSON object with a string `lastDay`. | 400 | `invalid_request` | As in brief 023. |
| `lastDay` is not a date, or is before today or more than 30 days after today. | 400 | `reservations.invalid_last_day` (new) | "Invalid last day" / "The last day must be a date from today to 30 days after today." |
| Koha has no current reservation with that number. | 404 | `reservations.not_found` | As in brief 023. |
| The reservation is not ready for pickup. | 409 | `reservations.not_ready` (new) | "Not ready for pickup" / "Only a book that is ready for pickup can be kept longer." |
| Koha fails, times out, or cannot be reached. | As in brief 001 | | Masked, with the trace identifier. |

**Koha requests,** each with the 10-second time limit of brief 001, added to the focused contract `contracts/holds.openapi.json`:

- The read `GET /holds?hold_id={id}`, which returns only current reservations.
- The one write `PATCH /holds/{hold_id}` with only `{"expiration_date": "<lastDay>"}`.

No patron data is returned, and none is logged.

**Rules the backend enforces:**

1. The reservation id is checked by brief 001, part 3. `lastDay` is checked before Koha is called: today is the library's date in `MINIOASIS_TIME_ZONE` (brief 028), and a date from today to today plus 30 days is valid.
2. The backend reads the reservation. If Koha returns none, the response is `reservations.not_found`. If its `status` is not `W`, or its `priority` is not 0, the response is `reservations.not_ready`. In both cases nothing is written.
3. The write sends only `expiration_date`. A 404 from the write is `reservations.not_found`. Any other Koha response is handled as in brief 001, and the backend never repeats the write by itself (`EX-010`).

The test Koha check (`TS-013`) creates and deletes its own patron, title, and copy. It makes a reservation ready for pickup by a return, sets its last day, and reads back the new `expiration_date` with `status` still `W`. It also confirms `reservations.not_ready` for a reservation in the queue and `reservations.not_found` for a cancelled one.

## 4. Decisions

1. **Koha keeps cancelling uncollected reservations at night; staff move the last day only for a patron who asks** (tundx, 2026-12-20). Reason: exceptions are rare, and a book whose patron never comes still passes to the next patron when staff forget it. The other choice, where staff cancel every uncollected reservation by hand, would turn off `ExpireReservesMaxPickUpDelay`, and Minioasis would then need two Koha writes to pass a book on, because `DELETE /holds/{hold_id}` cancels without giving the book to the next patron (`Koha/Hold.pm`, `cancel` without `autofill`).
2. **The new last day is from today to 30 days after today** (the coordinator). Reason: 30 days covers a patron's holiday, and the limit stops a mistyped year from keeping a book from the next patron for a year. Staff may press "Keep longer" again for more time, and may also choose an earlier day. A last day of today means that Koha cancels the reservation in the following night.
3. **Only a reservation that is ready for pickup can be kept longer** (rule 2). Evidence: in `ModReserve`, a reservation with a `found` status and `priority` 0 changes only its `expiration_date`. With any other priority, the same request would undo the setting aside. A reservation in the queue has no last day that Koha acts on.
4. **Koha respects the new day.** Evidence: Koha's nightly job (`CancelExpiredReserves`) cancels a reservation ready for pickup only when its `expiration_date` is before today. The patron type's pickup days are used only when Koha sets the book aside (`set_waiting`), so they do not reset the new day.
5. **The button is on "Ready for pickup" only.** Reason: staff look after the pickup shelf there, and the list shows the last day of every book on it.

**Not included:** a charge for keeping a book longer, a message to the patron, and a last day for a reservation in the queue. No new package, and no change to `koha-config.md`.

## 5. Failure and retry

One write either sets the last day or changes nothing. A failure before the write changes nothing.

- **Koha fails, times out, or the response is lost after "Save".** The last day may have changed. The list reloads (step 6) and shows the last day that Koha holds. Saving the same date again is safe, because it sets the same value.
- **The patron collects the book, or Koha cancels the reservation, between the read and the write.** Koha answers the write with 404, and staff see `reservations.not_found`. Nothing is changed.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
