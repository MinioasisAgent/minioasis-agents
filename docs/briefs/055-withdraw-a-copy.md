- **Access:** Level 1
- **Last Updated:** 2026-12-26

# 055 — Withdraw a copy

- **Status:** built
- **Size:** normal. The feature writes to Koha, so it is not small. It is not risky, because each action is one Koha call that either records the change or records nothing, and staff can repeat it.
- **Changes data in Koha:** yes
- **Related:** It puts the actions of a copy on the title's page (briefs 014, 031, and 044) into one dropdown and adds two actions to it. It also adds two events to the history (briefs 034, 035, and 053), and one refusal to check-in (brief 008).

## 1. Goal

Staff withdraw a copy that the library no longer lends, such as a worn or outdated book. The copy keeps its record and its history but can no longer be checked out or reserved. Staff can put it back into use. All actions of a copy are in one dropdown, so that the copies table stays narrow.

## 2. What staff do and see

1. **The "Action" dropdown.** In the copies table of the title's page, the last column of each row holds one button, "Action", in place of the separate buttons. It opens a menu with the actions that apply to the copy, in this order:

   | Action | Shown for a copy whose status |
   | --- | --- |
   | "Edit" | is any |
   | "Mark lost" | includes neither "Checked out" nor "Lost" |
   | "Found" | includes "Lost" and not "Checked out" |
   | "Repaired" | includes "Damaged" |
   | "Withdraw" | includes neither "Checked out" nor "Withdrawn" |
   | "Put back" | includes "Withdrawn" |
   | "Remove" | is any |

   An action that does not apply is left out of the menu. The menu works with the mouse and the keyboard, and Escape or a click outside closes it. "Edit", "Mark lost", "Found", "Repaired", and "Remove" do what they do today, with the same questions and messages. While staff edit a row, it shows "Save" and "Cancel" as today, and no "Action".
2. **Withdraw and Put back.** "Withdraw" asks "Withdraw copy {barcode}? It can no longer be checked out or reserved." with "Withdraw" and "Cancel". "Put back" asks "Put copy {barcode} back? It can be checked out and reserved again." with "Put back" and "Cancel". While the request runs, the line "Withdrawing the copy…" or "Putting the copy back…" shows under the table. The table then reloads, and the copy's status includes "Withdrawn" or no longer includes it.
3. **A refusal.** A copy that is on loan, or that is reserved for a patron, is not withdrawn. The refusal of part 3 shows under the table, and the table reloads.
4. **A failure.** After a server failure or no usable response, the failure is followed by "The change may not have been saved. The table now shows the copy's current status.", as for "Mark lost", and the table reloads. Staff may choose the action again.
5. **History.** The page "History" shows the events "Withdrawn" and "Put back", with the copy's title and barcode. The filter "Event" gains one choice for both, "Withdrawn or put back", directly after "Lost or found". The filters "Title" and "Barcode" find these events too.
6. **Check-in.** When staff scan a withdrawn copy on "Check in", the page tells them that the copy is withdrawn and how to put it back (part 3), in place of "Tell the maintainer."

These parts of Minioasis already treat a withdrawn copy correctly and do not change: the status "Withdrawn" (brief 027), the advanced search by copy status (brief 025), the refusal at check-out (brief 007), and the reservation rule that ignores a withdrawn copy (brief 023, rule 3). "Edit", "Mark lost", "Found", "Repaired", and "Remove" work on a withdrawn copy as on any other.

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| POST | `/api/v1/titles/{id}/copies/{copyId}/withdrawn` | 204 | `withdrawCopy` (new) |
| DELETE | `/api/v1/titles/{id}/copies/{copyId}/withdrawn` | 204 | `putBackCopy` (new) |
| POST | `/api/v1/history/search` | 200 | `searchHistory` (changed) |
| POST | `/api/v1/returns` | 200 | `returnBook` (changed: one new refusal) |

Neither new route has a request body. In `searchHistory`, the request's `events` accepts the new value `withdrawnOrPutBack` and holds from 0 to 9 values in place of 0 to 8, and an event's `kind` has the new values `withdrawn` and `putBack`. The build commits these shapes to `contracts/minioasis.openapi.json` first, as brief 015, decision 6, describes.

| Situation | Status | Code | Title / detail |
| --- | --- | --- | --- |
| Rule 1, the copy is on loan. | 409 | `titles.copy_on_loan` | As today: "Copy on loan" / "This copy is on loan. Check it in first." |
| Rule 1, the copy is reserved. | 409 | `titles.copy_set_aside` (new) | "Copy reserved" / "This copy is reserved for a patron. Withdraw it after the reservation is collected or cancelled." |
| Rule 5, a check-in of a withdrawn copy. | 409 | `returns.withdrawn` (new) | "Copy withdrawn" / "The copy with barcode {barcode} is withdrawn. On the title's page, choose Put back under Action first, then check it in if it is on loan." |
| `{id}` or `{copyId}` is invalid, or the title has no copy `{copyId}`. | 400 or 404 | As `markCopyLost` (brief 031) | As `markCopyLost` |
| Koha fails, times out, or cannot be reached. | As brief 001 | masked | |

**Koha calls,** each with the time limit of brief 001:

- `withdrawCopy` and `putBackCopy`: `GET /biblios/{id}/items` with `x-koha-embed: _status` (read), which finds the copy among the title's copies and gives its status. Then `PUT /biblios/{id}/items/{copyId}` with only `withdrawn` (write): 1 to withdraw the copy, 0 to put it back.
- `searchHistory`: the calls of brief 034, with one more kind of log row (rule 4).
- `returnBook`: its calls do not change.

No patron data is added to any answer, and none is logged.

**Rules the backend enforces** (each has a test):

1. `withdrawCopy` writes nothing and refuses with 409 `titles.copy_on_loan` when the copy's status includes `checked_out`, and with 409 `titles.copy_set_aside` when it includes `on_hold`. When it includes both, the answer is `titles.copy_on_loan`. A copy whose status already includes `withdrawn` gets 204 before these two checks, and nothing is written.
2. `putBackCopy` puts a copy back whatever its other statuses are, also when it is on loan. A copy whose status does not include `withdrawn` gets 204, and nothing is written.
3. Each write is sent once and never retried (`EX-010`). Koha's 404 on the write gives 404 `titles.copy_not_found`.
4. A row of Koha's log with the module `CATALOGUING`, the action `MODIFY`, an `info` that begins with "item", and a `diff` that contains `"withdrawn"` is an event. The new value `N` of `withdrawn` decides which: above 0 is `withdrawn`, and 0 is `putBack`. A row that also changes `itemlost` stays the event of brief 034, "Marked lost" or "Marked found"; Minioasis never writes both in one call.
5. When Koha answers a check-in with 403 `checkin_blocked` and its `blockers` contain `blocked_withdrawn`, `returnBook` returns 409 `returns.withdrawn`. Every other `checkin_blocked` stays `returns.refused` (brief 008).

**Test Koha checks (`TS-013`),** each deleting what it creates:

- Rules 1 and 2: a copy is withdrawn, shows `withdrawn` in `getTitle`, is withdrawn again with 204 and no write, and is put back and shows `available`. A copy on loan is refused with `titles.copy_on_loan`, and a copy set aside for a patron is refused with `titles.copy_set_aside`; the item's `withdrawn` stays 0 in both cases.
- Rule 4: `searchHistory` returns "Put back" and "Withdrawn" for the first copy, newest first, with its title and barcode, and the choice `withdrawnOrPutBack` returns them.
- Rule 5: a check-in of a withdrawn copy is refused with `returns.withdrawn`. The check needs `BlockReturnOfWithdrawnItems` on, as it is on the test Koha.

## 4. Decisions

tundx asked on 2026-12-23 for a withdraw function for a copy. Decision 9 is tundx's. The other decisions are the author's, and tundx accepts them with this brief.

Evidence marked "test Koha" is from Koha 26.11 on 2026-12-23. Source references are to Koha `v26.11.00`.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. Withdrawn is Koha's `withdrawn` 1 on the item. | Removing the copy, or a mark of Minioasis's own. | Koha already refuses to lend a withdrawn copy, and the copy keeps its record. Test Koha: `PUT /biblios/{id}/items/{item_id}` with only `withdrawn` 1 set `withdrawn_date`, made the status `["withdrawn"]`, and kept the shelf mark, the price, and the lost status. `withdrawn` 0 cleared the date and made the status `["available"]`. Koha's availability check for a check-out then named the blocker `WTHDRAWN`. |
| 2. A copy on loan cannot be withdrawn. | Withdrawing it at once. | Koha refuses to check in a withdrawn copy while its setting `BlockReturnOfWithdrawnItems` is on, as it is on the test Koha (`C4/Circulation.pm`, `AddReturn`), so the loan could not end. Koha itself does not stop the withdrawal unless `PreventWithdrawingItemsStatus` says so, and on the test Koha it is empty, so the backend checks. |
| 3. A copy that is reserved for a patron cannot be withdrawn. | Withdrawing it anyway. | Test Koha: withdrawing a copy that was set aside gave the status `["withdrawn","on_hold"]`, and the reservation stayed ready for pickup. The patron would be told to collect a book that staff cannot check out. |
| 4. "Put back" also works on a copy on loan. | Refusing it, as "Found" does. | A copy can be both on loan and withdrawn only through a change in Koha or the data migration. Such a copy cannot be checked in (decision 2), and "Put back" is how staff repair it. Test Koha: a copy on loan and withdrawn was refused at check-in; after `withdrawn` 0, the check-in succeeded. |
| 5. "Withdraw" and "Put back" both ask first. | Asking for neither, or only before "Withdraw". | tundx asked on 2026-12-26 for a warning before every change of a copy's status, so that a wrong click in the menu "Action" changes nothing. |
| 6. The history shows both events. | Leaving them out. | The history already shows lost, found, and removed copies, so a withdrawal without an event would be a gap. Test Koha: each change wrote one log row whose `diff` held `"withdrawn":{"O":0,"N":1}` or the reverse. Withdrawals made in Koha before this feature appear too, if its log holds them. |
| 7. The check-in of a withdrawn copy has its own refusal. | Keeping "Tell the maintainer." (`returns.refused`). | Test Koha: `POST /checkins` of a withdrawn copy that is not on loan gives 403 `checkin_blocked` with `blocked_withdrawn`. Nothing is broken, and staff can solve it themselves. With `BlockReturnOfWithdrawnItems` off, Koha does not block the check-in, and staff see the usual answer, such as "Not on loan". |
| 8. A reservation that is still in the queue does not stop a withdrawal. | Refusing it, or warning staff. | Such a reservation names the title and not a copy, so another copy can still fill it. If staff withdraw the last copy, the reservation waits until staff cancel it. This is rare, because a title can be reserved only while every copy is out. |
| 9. All actions of a copy are in one "Action" dropdown. | One more button in each row. | tundx's choice of 2026-12-23. A row could otherwise hold five buttons. Each action takes one more click. The menu uses the package `@base-ui/react`, which the frontend already has. This replaces the row buttons of briefs 014, 031, and 044; their other behavior stays. |

**Not included:** an "Action" dropdown in other tables; the reason for a withdrawal, such as worn or outdated; withdrawing several copies at once; a separate list of withdrawn copies, because the advanced search already finds the titles that have one; showing the date of a withdrawal in the copies table, because the history shows it. The brief needs no new package and no new setting.

## 5. Failure and retry

- **Withdraw or Put back receives no usable response.** Koha may or may not hold the change. The table reloads and shows the copy's current status, so staff see whether to repeat it. Repeating it is harmless, because rules 1 and 2 write nothing when the copy already has the requested status.
- **The copy is lent between the backend's read and its write.** This needs two staff windows within about one second. The copy is then on loan and withdrawn, and staff choose "Put back" (rule 2).

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
