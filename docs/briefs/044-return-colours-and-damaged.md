- **Access:** Level 1
- **Last Updated:** 2026-12-28

# 044 — Return colours and the "Damaged" box

- **Status:** built
- **Size:** normal. The feature writes to Koha, so it is not small. It is not risky, because the two writes (mark the copy damaged, then return it) can be repeated safely when the second one fails, and the feature handles no money.
- **Changes data in Koha:** yes
- **Related:** It changes "Return books" (briefs 008 and 016) and the copies table of the title's page (briefs 014, 027, and 031). The library's date is the one of brief 028.

## 1. Goal

When staff return a book, the result panel shows at a glance whether the return was in order: green for no problem, red for a late book, and yellow for a damaged book. Staff tick "Damaged" to record in Koha that the copy is damaged but can be repaired, and clear the mark on the title's page once the copy is repaired. A book that is beyond repair is marked lost instead (decision 8).

## 2. What staff do and see

1. **The "Damaged" box.** On "Return books", a check box "Damaged" sits to the right of the "Return" button. It starts unticked. When staff tick or untick it, the keyboard focus goes back to the "Barcode" box, so that the next scan goes there.
2. **Sending.** A press of Enter or "Return" sends the barcode and the state of the box. After every return that is sent, whatever its answer, the box unticks itself, so that the mark never carries over to the next book. When nothing is sent, because the barcode box is empty (brief 008, step 3), the box keeps its state.
3. **The colour of the "Returned" panel** (brief 008, steps 5 and 6) follows the answer:

   | The return | Panel colour | Panel heading | Extra line in the panel |
   | --- | --- | --- | --- |
   | On time, and the copy is not damaged | Green | "Returned" | None |
   | On time, and the copy is damaged | Yellow | "Returned" | "The copy is marked damaged." |
   | Late, whether or not the copy is damaged | Red | "Returned late" | "Late by {n} day(s)." Then, if the copy is damaged, "The copy is marked damaged." |

   "Late by 1 day." and "Late by 3 days." show the singular and plural. The panel's other lines (brief 008, steps 5 and 6) do not change. A refusal and a failure stay red.
4. **A copy that was already damaged.** A copy that Koha already holds as damaged shows the yellow or red panel with "The copy is marked damaged.", whether or not staff ticked the box.
5. **"Damaged" on a book that is not on loan.** The panel shows "Not on loan" as brief 008, step 7, describes, and the copy is not marked damaged.
6. **A failure after "Damaged" was ticked.** The masked failure of brief 008, step 8, is followed by: "The book may have been returned and marked damaged. Look for it in Recent returns. If it is not there, tick Damaged and scan it again." Without the tick, the sentence of brief 008 stays.
7. **Recent returns.** A row whose book was returned late has the light red background that a late book has on the patron's page (brief 024, step 3). Other rows keep the normal background. The columns do not change.
8. **"Repaired" on the title's page.** In the copies table of the title's page, each copy whose status includes "Damaged" has a button "Repaired" next to its other buttons. It asks nothing, as "Found" does (brief 031, decision 3). After the change, the copies table reloads and the copy's status no longer shows "Damaged". A failure shows under the copies table as brief 031, step 4, describes for "Found", followed by "The change may not have been saved. The table now shows the copy as Koha holds it.", and the table reloads. Staff may press the button again.

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| POST | `/api/v1/returns` | 200 | `returnBook` (changed) |
| GET | `/api/v1/returns` | 200 | `listRecentReturns` (changed) |
| DELETE | `/api/v1/titles/{id}/copies/{copyId}/damaged` | 204 | `markCopyRepaired` (new) |

The build commits these shapes to `contracts/minioasis.openapi.json` first, as brief 015, decision 6, describes:

- `BookToReturn` gains `damaged`, an optional boolean. A missing value means `false`. Any other value that is not a boolean gives 400 `invalid_request`, as a barcode that is not a string does.
- `BookReturn` gains `daysLate`, an integer of 0 or more, and `damaged`, a boolean.
- `RecentReturn` gains `daysLate`, an integer of 0 or more.

`markCopyRepaired` uses the identifier checks, codes, and texts of `markCopyFound` (brief 031) for an invalid `{id}` or `{copyId}` and for a copy that is not found. It adds no error code. `returnBook` adds no error code: a ticked box on a book that is not on loan gives the existing 409 `returns.not_on_loan`.

**Koha calls,** each with the deadline of brief 001:

- `returnBook` without `damaged`, or with `false`: unchanged, one `POST /checkins` (write).
- `returnBook` with `damaged` `true`: `GET /items?q={"external_id":"<barcode>"}` (read), which gives the copy's number, its title's number, whether it is on loan (`checked_out_date`), and its `damaged_status`. Then, when the copy is on loan and not yet damaged, `PUT /biblios/{biblio_id}/items/{item_id}` with only `{"damaged_status": 1}` (write). Then the unchanged `POST /checkins` (write).
- `markCopyRepaired`: `GET /biblios/{id}/items` (read), which finds the copy among the title's copies, then, when the copy is damaged, `PUT /biblios/{id}/items/{copyId}` with only `{"damaged_status": 0}` (write).

No patron data is added to any answer, and none is logged.

**Rules the backend enforces** (numbered, never renumbered; each has a test):

1. **Late.** A return is late when its return time is after its due date and time. `daysLate` is then the number of calendar days from the library's date of the due date to the library's date of the return, and at least 1. Otherwise `daysLate` is 0. The library's date is the date in `MINIOASIS_TIME_ZONE` (brief 028). `returnBook` and `listRecentReturns` both apply this rule, to Koha's `checkin_date` and `due_date` of the loan.
2. **Damaged in the answer.** `BookReturn.damaged` is `true` when the item that Koha embeds in its check-in answer has a `damaged_status` other than 0. Otherwise it is `false`.
3. **The order of the writes.** With `damaged` `true`, the backend marks the copy damaged before it returns the book, never after. The backend sends each write once and never retries it (`EX-010`).
4. **No write without a loan.** With `damaged` `true`, the backend returns 404 `returns.book_not_found` and writes nothing when no item has the barcode, and returns 409 `returns.not_on_loan` and writes nothing when the item is not on loan.
5. **No needless write.** With `damaged` `true`, the backend does not write `damaged_status` when the copy's `damaged_status` is already other than 0. `markCopyRepaired` returns 204 and writes nothing when the copy's `damaged_status` is 0.
6. **"Repaired" on a copy on loan.** `markCopyRepaired` clears the mark whether or not the copy is on loan, because Koha lends a damaged copy as any other.
7. **The rules of brief 008 still apply** to the check-in and to the translation of its answer. Rule 4 amends brief 008, rule 2: a ticked box on a barcode that is unknown or not on loan sends no `POST /checkins`.

**Test Koha checks (`TS-013`),** each deleting or undoing what it creates:

- Rules 2, 3, and 5: a copy on loan is returned with `damaged` `true`. The answer has `damaged` `true`, and the item shows `damaged_status` 1 and a `damaged_date`. `markCopyRepaired` then sets `damaged_status` 0, and `damaged_date` becomes `null`.
- Rule 4: `damaged` `true` on a copy that is not on loan gives 409 `returns.not_on_loan`, and the item's `damaged_status` stays 0.
- Rule 1 is covered by unit tests, because the test Koha cannot make a return late without waiting.

## 4. Decisions

tundx asked on 2026-12-19 for green when a return has no problem, red when the book is late, and a check box that records a damaged book. tundx decided the same day that a book which the librarian judges repairable is "Damaged", and a book that is horribly damaged is "Lost". tundx chose by decision card that the box marks the copy and charges nobody.

Evidence marked "test Koha" is from Koha 26.11 on 2026-12-19. Source references are to Koha `v26.11.00`.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. "Damaged" marks the copy in Koha with `damaged_status` 1. | Charging the patron an amount, as the old system did. | tundx's choice. Charging for damage handles money and would need its own brief (`docs/ROADMAP.md`, "charges that staff type by hand"). Test Koha: `PUT /biblios/{id}/items/{item_id}` with only `damaged_status` 1 set `damaged_date` and kept every other field; `damaged_status` 0 set `damaged_date` to `null`. The title's page already shows "Damaged" in the copy's status (brief 027), and the advanced search already finds damaged copies (brief 025). |
| 2. The copy is marked damaged before the return. | Returning first and marking afterwards. | If the second write fails, staff must be able to repeat the action. Marking first allows that: a second scan with the box ticked skips the mark (rule 5) and returns the book. Returning first would leave no way to repeat, because a second scan answers "Not on loan". |
| 3. A damaged copy that someone reserved is still set aside for the reader (the author's decision). | Keeping a damaged copy back from the reservation. | A repairable copy can usually still be read. It needs Koha's preference `AllowHoldsOnDamagedItems` on (`koha-config.md`). Test Koha (preference on): a reserved copy marked damaged and then returned gave `hold_found`, `was_returned`, and `hold_auto_filled`, and the reservation became waiting. With the preference off, Koha's `CheckReserves` ignores a damaged copy without a message (`C4/Reserves.pm`), and the reservation stays pending unseen. Consequence: if staff send such a copy away for repair, the reservation stays ready for pickup and the patron is told so (briefs 023 and 038), until its last day. |
| 4. Koha lends a damaged copy without a question, and Minioasis does not stop it (the author's decision). | Refusing to lend a damaged copy. | Koha's `CanBookBeIssued` (`C4/Circulation.pm`) does not check `damaged`. A copy with a small defect can still be read. Staff press "Repaired" once it is fixed. Until then, the copy's status shows "Damaged" and never "Available" (`Koha/Item.pm`, `_status`), also in the Telegram bot. |
| 5. Lateness compares the exact times, and counts calendar days in the library's time zone. | Counting only open days. | It is the rule that marks a loan overdue on the patron's page (brief 007, rule 8). The fine is still Koha's (brief 037), and it counts closed days too (`koha-config.md`). |
| 6. The colour comes from the answer's `daysLate` and `damaged`; the frontend decides nothing else. | The frontend comparing dates. | The frontend holds no library rule (`CLAUDE.md`, section 1). |
| 7. "Repaired" asks nothing. | A question, as for "Mark lost". | Staff press it with the repaired copy in their hand, as for "Found" (brief 031, decision 3). |
| 8. A book that is beyond repair is not marked damaged. Once brief 039 is built, staff mark it lost while it is still on loan, as that brief describes, and do not return it. | A second check box "Beyond repair" on "Return books". | tundx's rule of 2026-12-19: the librarian judges whether a book can be repaired, and a horribly damaged book is treated as lost. Brief 039 (a draft) marks a copy on loan lost and charges the patron, so "Return books" needs no second path. |

**Not included:** charging a patron for damage; a book beyond repair (decision 8); marking a copy damaged anywhere other than "Return books"; the kinds of damage; withdrawn copies; a list of all damaged copies (the advanced search of brief 025 finds them). The brief needs no new package.

## 5. Failure and retry

- **Without the tick,** a return fails and is repeated as brief 008, part 5, describes.
- **The read or the mark fails** (Koha fails, times out, or cannot be reached): the book is still on loan, and the copy may or may not be marked damaged. Staff see the masked failure with the sentence of step 6, do not find the book in Recent returns, tick the box, and scan again. The second attempt marks the copy, or skips the mark if it was recorded (rule 5), and returns the book.
- **The return fails after the mark:** the copy is marked damaged, and the return may or may not be recorded (brief 008, part 5). If the book is in Recent returns, nothing is left to do. If it is not, staff tick the box and scan again, which skips the mark and returns the book. If staff scan again without the tick, the book is returned and the copy stays marked damaged.
- **Koha refuses the return** (`checkin_blocked`) after the mark: the copy stays marked damaged and on loan, and staff tell the maintainer, as brief 008 describes.
- **"Repaired" fails:** it is one write, which staff may repeat after the table reloads.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
