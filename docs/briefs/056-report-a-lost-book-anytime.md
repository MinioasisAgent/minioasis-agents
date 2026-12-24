- **Access:** Level 1
- **Last Updated:** 2026-12-24

# 056 — Report a lost book at any time

- **Status:** draft
- **Size:** risky. The feature charges a patron money, and marking a book on loan lost now takes up to four writes to Koha that can stop half-way.
- **Changes data in Koha:** yes
- **Related:** It extends brief 039 (mark a book on loan lost) and brief 031 (mark a copy that is not on loan lost). It replaces brief 039, rule 4 and decision 4, and the refusal in brief 039, step 4. It changes when the "Action" menu of brief 055 offers "Mark lost". It uses the reservation change of brief 045.

## 1. Goal

Staff can report a copy as lost whenever they learn of the loss, on the title's page as well as on the patron's page. A loan, a missing price, or a reservation no longer sends them elsewhere or stops them.

| State of the copy | Today | With this brief |
| --- | --- | --- |
| On loan | Only on the patron's page | Also on the title's page (step 1) |
| On loan, without a price | Refused | Staff type the price in the same window (step 3) |
| On loan, and another patron waits for the title | Refused: "Tell the maintainer" | Works; the other patron stays in the queue (step 5) |
| Set aside for a patron | Works, but the patron is still told that the book is ready | Works; the patron returns to the queue (step 6) |
| On loan and withdrawn | The patron is charged, and then the action fails | Refused before the charge; staff choose "Put back" first (part 3) |
| On the shelf, damaged, or withdrawn | Works | No change |

## 2. What staff do and see

1. **The menu.** On the title's page, the "Action" menu of a copy offers "Mark lost" when the copy's status includes "Checked out" or does not include "Lost". A late copy that only counts as lost ("Checked out, Lost") therefore offers it too. The rest of the menu does not change.
2. **A copy on loan, on the title's page.** "Mark lost" first loads the loan, and the line "Loading the loan…" shows under the table. Then it asks "Mark copy {barcode} as lost? {patron} will owe {charge} for it, on top of any late fine." with "Mark lost" and "Cancel". {patron} is the name and card number, such as "Tan Mei Ling (0123)". {charge} is the charge of brief 039, such as "91.80" for a price of 45.90 and a multiple of 2.
3. **A copy without a price.** On both pages, a window first shows "Copy {barcode} has no price. Type its price. Minioasis saves it on the copy and works out the patron's charge from it." with the field "Price", "Continue", and "Cancel". The field shows the message of brief 031, step 1, for a wrong price. "Continue" saves the price, loads the loan, and shows the question of step 2 with the charge. "Cancel" in that question changes nothing more; the copy keeps its new price. If saving the price or loading the loan fails, the window shows the failure and stays open, and staff may press "Continue" again.
4. **Done.** On the title's page, the line "Copy {barcode} is marked lost. {patron} owes {charge} for it." shows above the table. The table reloads, and the copy shows "Lost". The patron's page shows what brief 039, step 3, describes.
5. **Another patron waits for the title.** Marking a book on loan lost no longer stops. The waiting patrons keep their places in the queue and receive the next copy that is checked in.
6. **A copy set aside for a patron.** When the copy's status includes "Reserved" and not "Checked out", "Mark lost" asks "Mark copy {barcode} as lost? It is set aside for a patron. That patron goes back to first in the queue. If the patron was told that the book is ready, tell them that it is not." The copy then shows "Lost", and it leaves the page "Ready for pickup".
7. **A refusal.** Its title and detail show under the table, and the table reloads.
8. **A failure while a book on loan is marked lost.** On the title's page, the failure is followed by "The change may have stopped half-way. Wait one minute. If the copy still shows Checked out, or does not show Lost, choose Mark lost again." The table reloads, and "Mark lost" is left out of that copy's menu for one minute. On the patron's page, brief 039, step 6, applies, and its last words change from "press Mark lost there" to "choose Mark lost under Action there". On both pages, the question before leaving the page (brief 039, part 5) applies while the request runs.

A copy that is neither on loan nor set aside is marked lost as today (brief 031).

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| GET | `/api/v1/titles/{id}/copies/{copyId}/loan` | 200 | `getCopyLoan` (new) |
| PUT | `/api/v1/titles/{id}/copies/{copyId}/price` | 204 | `setCopyPrice` (new) |
| POST | `/api/v1/patrons/{id}/loans/{itemId}/lost` | 204 | `markLoanLost` (changed) |
| POST | `/api/v1/titles/{id}/copies/{copyId}/lost` | 204 | `markCopyLost` (changed) |

`getCopyLoan` returns `CopyLoan` with two required fields: `patron`, a `ReturnPerson` (id, card number, and name), and `lostCharge`, a number or `null`, as in `Loan`. `setCopyPrice` takes a body with the one required field `price`, a number. The frontend marks a copy on loan lost with `markLoanLost`, using the patron's id from `getCopyLoan`. The build commits these shapes to `contracts/minioasis.openapi.json` first, as brief 015, decision 6, describes.

| Situation | Status | Code | Title / detail shown to staff |
| --- | --- | --- | --- |
| `getCopyLoan`: the copy is not on loan. | 404 | `titles.copy_not_on_loan` (new) | "Not on loan" / "This copy is no longer on loan." |
| `setCopyPrice`: the price is missing, `null`, or breaks brief 031, rule 1. | 400 | `titles.invalid_price` | As brief 031. |
| `getCopyLoan` or `setCopyPrice`: `{id}` or `{copyId}` is invalid, or the title has no copy `{copyId}`. | 400 or 404 | As `markCopyLost` | As `markCopyLost` |
| `markLoanLost`: the copy is withdrawn. | 409 | `lost.withdrawn` (new) | "Copy withdrawn" / "This copy is withdrawn. On the title's page, choose Put back under Action first, then mark it lost." |
| Koha fails, times out, or cannot be reached. | As brief 001 | | Masked |

`markLoanLost` no longer gives `lost.reserved`, and the build removes that code. `lost.no_price` stays for a client that sends the request without a price.

**Koha requests,** each with the time limit of brief 001:

- `getCopyLoan`: `GET /biblios/{id}/items` with `x-koha-embed: _status,checkout,checkout.patron` (read).
- `setCopyPrice`: `GET /biblios/{id}/items` (read), then `PUT /biblios/{id}/items/{copyId}` with only `replacement_price` (write).
- `markLoanLost`: the reads and writes A, B, and C of brief 039, without the read of the title's holds before write A. After write B it reads `GET /holds?biblio_id={biblio_id}&_per_page=-1`, and write R may follow (rule 2).
- `markCopyLost`: the calls of brief 031, and for a copy that is set aside the same read of the holds and write R (rule 3).
- Write R: `PATCH /holds/{hold_id}` with exactly `{"priority": 1, "expiration_date": null, "item_id": null}`, as brief 045 sends it.

`getCopyLoan` returns the borrower's name, card number, and patron number, and no other patron data. None is logged.

**Rules the backend enforces** (each has a test):

1. `markLoanLost` refuses with `lost.withdrawn`, and writes nothing, when the item's `withdrawn` is above 0. This check runs after brief 039, rule 2, and before rule 3.
2. `markLoanLost` no longer refuses a title with a waiting reservation. Its order is write A, write B, the read of the holds, write R when it applies, write C. Write R applies when a hold of the title has the `status` `W` and the `item_id` of this copy, and it is sent for that hold. Every other hold stays as it is. Any answer to write R other than 200 or 404 stops the sequence with the masked failure of brief 001. A 404 means that the reservation no longer exists, and the sequence continues.
3. `markCopyLost`, for a copy whose status includes `on_hold`, reads the holds, sends write R under the same condition as rule 2, and then sends the write of brief 031. If no hold matches, only the write of brief 031 is sent. A copy that is already lost still gets 204 without a write, and a copy on loan is still refused with `titles.copy_on_loan`.
4. `getCopyLoan` returns the loan's borrower and `lostCharge` by brief 039, rule 6, and refuses a copy that is not on loan with `titles.copy_not_on_loan`.
5. `setCopyPrice` changes only the copy's price, also while the copy is on loan. Koha's 404 on the write gives `titles.copy_not_found`.
6. Each write is sent once and never retried (`EX-010`).

**Test Koha checks (`TS-013`),** each deleting what it creates:

- Rules 1 and 2: with two patrons in the queue, a priced copy on loan is marked lost. The loan is gone, the copy's status is only `lost`, the borrower has one unpaid `LOST` debit, and both reservations are in the queue with priorities 1 and 2 and no copy. A withdrawn copy on loan is refused, and the borrower has no debit.
- Rule 3: a copy set aside for a patron is marked lost. Its status is only `lost`, and the reservation is first in the queue with no copy.
- Rules 4 and 5: `getCopyLoan` names the borrower with a `lostCharge` of `null`; after `setCopyPrice` it returns the charge, and the copy's shelf mark is unchanged.

## 4. Decisions

tundx decided on 2026-12-24 that staff can report a loss at any time. The other decisions are the author's, and tundx accepts them with this brief.

Evidence marked "test Koha" is from Koha 26.11 on 2026-12-24, on patrons, titles, and copies that the spike created and deleted.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. A book on loan is still charged as brief 039 decided. | Marking it lost from the title's page without a charge. | The same loss must cost the patron the same on either page. The question names the patron, because staff who start from the title may not know who has the book. |
| 2. The title's page reads the borrower only when staff choose "Mark lost". | Adding the borrower to every copy of `getTitle`. | Patron data is sent only when it is needed. The request then names the patron, so if the book was checked in and lent to someone else in the meantime, nobody is charged by mistake: Minioasis answers "Not on loan". |
| 3. Staff type a missing price in the same window, and see the exact charge before they confirm. | Refusing, or marking the copy lost without a charge. | Staff can then report any loss in one go, and the library does not forget the charge. The backend works out the charge, so the frontend holds no rule about money (`FE-002`). Test Koha: `PUT` with only `replacement_price` on a copy on loan kept its shelf mark and its loan. |
| 4. A waiting reservation no longer stops the report. | The refusal of brief 039, decision 4. | Brief 039 refused because the return sets the lost copy aside for the waiting patron, and no way was known to undo that. Brief 045 found one, write R. Test Koha, with two patrons in the queue: after write B the copy was set aside for the first; after write R both were in the queue again with priorities 1 and 2; write C then left the copy `lost`, and the `LOST` debit stayed unpaid. With a second copy of the title, the next check-in set that copy aside for the first patron. |
| 5. Write R comes before write C. | Marking the copy lost first. | If the sequence stops between them, the copy does not show "Lost", so staff see that they must choose "Mark lost" again, and rule 3 finishes the work. |
| 6. A copy set aside is taken back from its patron when it is marked lost. | Leaving the reservation as it is, as today. | Test Koha: a copy that was set aside and then marked lost had the status `lost, on_hold`, and its reservation stayed ready for pickup. The patron would be told every day to collect a book that is missing. |
| 7. A withdrawn copy on loan is refused before the charge. | Putting it back automatically. | Test Koha: Koha refuses to check in a withdrawn copy, so write B would fail after the patron was charged. Such a copy arises only from a change in Koha or the data migration (brief 055, decision 4), so two clicks are enough. |

**Not included:** a warning when the lost copy was the last one that can be lent; its reservations then wait until staff cancel them, as for a withdrawn copy (brief 055, decision 8). Setting a found copy aside for a waiting patron: "Found" makes the copy available, and staff check it out to that patron. Showing unavailable actions in the menu with a reason. The brief needs no new package, no new setting, and no change to `koha-config.md`.

## 5. Failure and retry

Brief 039, part 5, applies to writes A and B on both pages. On the title's page, staff always do the same thing after one minute: if the copy does not show "Lost", or still shows "Checked out", they choose "Mark lost" again.

- **Write A or write B fails or gets no usable response.** If the loan still exists, "Mark lost" runs again, and brief 039, rule 5, prevents a second charge. If Koha ended the loan, the copy may be set aside for a waiting patron, and "Mark lost" follows rule 3.
- **The read of the holds, write R, or write C fails or gets no usable response.** The loan has ended and the patron owes the charge. The copy shows "Available" or "Reserved", and "Mark lost" follows brief 031 or rule 3. Repeating write R is harmless, because it is sent only while the copy is set aside.
- **Saving the price fails or gets no usable response.** Nobody was charged. "Continue" saves the same price again.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
