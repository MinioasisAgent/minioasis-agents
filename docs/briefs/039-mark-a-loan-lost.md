- **Access:** Level 1
- **Last Updated:** 2026-12-19

# 039 — Mark a book on loan lost, and covers that fill their box

- **Status:** draft
- **Size:** risky. The feature charges the patron money, and it makes three writes to Koha that can stop half-way.
- **Changes data in Koha:** yes
- **Related:** brief 031 (a copy on the shelf marked lost; its decision 4 left out a copy on loan), briefs 022 and 037 (charges and fines), brief 023 (reservations), briefs 020 and 026 (photo boxes).

## 1. Goal

Staff mark a book on loan as lost when the patron admits losing it. The loan ends, the copy shows "Lost", and the patron owes the copy's price. Cover photos fill their boxes, as portraits do.

## 2. What staff do and see

1. **The button.** On the patron's page, the last column of "Books on loan" holds "Lost" after "Renew".
2. **The question.** "Lost" asks "Mark copy {barcode} as lost? The patron will owe its price, {price}, and any late fine for this book is cancelled." with "Mark lost" and "Cancel". The price comes from the loan's new field `price` (part 3), with two decimals.
3. **Done.** After "Mark lost", the line "Copy {barcode} is marked lost. The patron owes {price} for it." shows above the table. The table reloads without the book, and "Owes" reloads. On the title's page the copy's status shows "Lost", and on the Fines tab the patron has a charge of the kind "Lost book" for the price.
4. **A copy without a price.** When the loan's `price` is `null`, "Lost" shows no question. It shows under the table "This copy has no price. Add its price on the title's page first." Nothing changes.
5. **A refusal.** A refusal of rule 3 or rule 4 shows its detail under the table, and the table reloads.
6. **A failure.** After a server failure or no usable response, the failure is followed by "The change may have stopped half-way. If the book is still in Books on loan, press Lost again. If it is gone, open the title's page and check that the copy shows Lost; if it does not, press Mark lost there." The table and "Owes" reload.
7. **Covers fill their box.** A cover photo is cropped to fill its box, as a portrait is, on the title's page, on Add title, and in every table (Titles, Books on loan, Recent returns). The box sizes do not change: 240 × 320 pixels on the title's page, 180 × 240 on Add title, and 90 × 120 in tables. A cover whose shape differs from its box loses its outer edges.

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| POST | `/api/v1/patrons/{id}/loans/{itemId}/lost` | 204 | `markLoanLost` (new) |

`markLoanLost` has no request body. `Loan` gains the required field `price`, a number or `null`: the copy's price as brief 031, rule 1, gives it, so `null` also stands for a price of 0. `listPatronLoans`, `checkOutBook`, and the renewal routes return it. The build commits the route, its codes, and `price` to `contracts/minioasis.openapi.json` first, as brief 015, decision 6, describes.

| Situation | Status | Code | Title / detail shown to staff |
| --- | --- | --- | --- |
| The patron id is not valid. | 400 | `patrons.invalid_identifier` | As brief 003. |
| The item id is not valid (brief 001, part 3). | 400 | `lost.invalid_identifier` | "Invalid item identifier" / "The item identifier must be a valid positive identifier." |
| Koha has no patron with that number. | 404 | `patrons.not_found` | As brief 003. |
| Rule 2. | 404 | `lost.not_on_loan` | "Not on loan" / "This book is not on loan to this patron." |
| Rule 3. | 409 | `lost.no_price` | "No price" / "This copy has no price. Add its price on the title's page first." |
| Rule 4. | 409 | `lost.reserved` | "Reserved" / "Another patron is waiting for a copy of this title. This book cannot be marked lost until that reservation is filled by another copy or cancelled." |
| Koha fails, times out, or cannot be reached. | As brief 001 | | Masked, with the trace identifier. |

**Koha requests,** each with the time limit of brief 001:

- Reads: `GET /patrons/{patron_id}`; the patron's checkouts, as `listPatronLoans` reads them; the item's `replacement_price`, as brief 031 reads it; `GET /holds?biblio_id={biblio_id}`; and `GET /patrons/{patron_id}/account/debits`, every page, filtered by the backend, because Koha's `q` on this route fails (test Koha, 2026-12-19).
- Write A: `POST /patrons/{patron_id}/account/debits` with exactly `type` `LOST`, `amount` (the price), `item_id`, `checkout_id`, and `library_id` (`MINIOASIS_KOHA_LIBRARY_ID`).
- Write B: `POST /checkins` with exactly `item_id`, `library_id`, and `exempt_fine` `true`.
- Write C: `PUT /biblios/{biblio_id}/items/{item_id}` with only `lost_status` 1, as brief 031 sends it.

No patron data is added to any answer, and none is logged.

**Rules the backend enforces** (each has a test):

1. The item id must be valid by brief 001, part 3; otherwise the answer is `lost.invalid_identifier`, without a call to Koha.
2. The patron must have a current loan of the item; otherwise the answer is `lost.not_on_loan`, and nothing is written.
3. The copy must have a price above 0; otherwise the answer is `lost.no_price`, and nothing is written.
4. The title must have no reservation that is waiting for a copy: a hold whose `status` is `null` and whose `suspended` is `false`. Otherwise the answer is `lost.reserved`, and nothing is written. Decision 4 says why.
5. The writes run in the order A, B, C, each sent once and never retried (`EX-010`). Write A is skipped when the patron already has a `LOST` debit whose `checkout_id` is this loan's, so that a repeat after a failure does not charge twice. A failure stops the sequence and gives the masked failure of brief 001.
6. `getPatronFines`, `listPatronCharges`, and `listPatronCredits` need no change: brief 022 already maps `LOST` to "Lost book" and `FORGIVEN` to "Waiver".

**Test Koha checks (`TS-013`),** each undoing what it can:

- Rules 2 to 5: a check lends a copy with a price, marks the loan lost, and confirms that the loan is gone, that the copy's `lost_status` is 1, and that the patron has one `LOST` debit of the price with the loan's id in `old_checkout_id`. It then marks the copy found (brief 031) and confirms that Koha removed the unpaid charge (decision 5). A copy without a price is refused, and a title with a waiting reservation is refused, each with no write.
- Rule 5's repeat: a second request after write A alone, which the check makes with Koha directly, adds no second `LOST` debit.
- The cancelled fine is covered by unit tests only, because the test Koha cannot make a loan late (brief 031).

## 4. Decisions

tundx decided on 2026-12-19 by decision cards: a copy without a price is refused until staff add its price (rule 3). **[Waiting for tundx: what a late patron pays, what happens when a lost book turns up, and which cover change is meant. This draft follows the recommended answers.]**

Evidence marked "test Koha" is from Koha 26.11 on 2026-12-19. Source references are to Koha `v26.11.00`.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. The patron pays the price only. Write B sends `exempt_fine`, so Koha forgives the late fine of this loan in the same write. | Price plus the late fine so far. | tundx's choice. A late fine already stops at the price (brief 031), so a patron who never returns the book pays at most the price; a patron who admits the loss should not pay more. `AddReturn` first calculates the final fine (`CalculateFinesOnReturn`), then `_FixOverduesOnReturn` forgives what is owed with a `FORGIVEN` credit (`C4/Circulation.pm`). Test Koha: `exempt_fine` `true` is accepted (200). |
| 2. Minioasis makes the three writes itself. | Koha's `LostItem`, which charges, ends the loan, and forgives the fine in one call. | No route of Koha's REST API calls `LostItem` (`Koha/REST/V1`). `PUT .../items/{id}` with `lost_status` 1 only records a statistic (`Koha/Item.pm`, `store`). |
| 3. The order is charge, return, then lost. | Any other order. | A return clears the lost status of a lost copy (`BlockReturnOfLostItems` off, `koha-config.md`), and Koha then refunds a `LOST` charge of that copy (`Koha/Item.pm`, `_set_found_trigger`). So the copy can be marked lost only after the return. The charge comes first because the loan still exists then, so staff can press "Lost" again after a failure, and rule 5 prevents a second charge. Test Koha: write A, then the return, then write C gave one `LOST` debit with `old_checkout_id` set and a copy with the status `lost`. |
| 4. A title with a waiting reservation is refused. | Marking the copy lost anyway. | `AddReturn` looks for a reservation after it ends the loan (`C4/Circulation.pm`), and with `HoldsAutoFill` on (brief 008) Koha sets the copy aside for it (`Koha/REST/V1/Checkins.pm`). The reserving patron would be told that a lost book is ready, and Koha's API has no route that takes a reservation back from "set aside". The case is rare. Staff try again once another copy fills the reservation. |
| 5. A lost copy that turns up: the unpaid charge is removed, and money already paid is kept. | Paid money becomes credit, or the charge stays. | tundx's choice. "Found" on the title's page (brief 031) and a return of the copy (brief 008) run Koha's `_set_found_trigger`. Test Koha, with no rule set: "Found" set the unpaid `LOST` debit to `FOUND` and added a `LOST_FOUND` credit of the same amount, so nothing stayed owed. Koha's default rule also turns money already paid into credit, which Minioasis does not handle (brief 022, step 13). The maintainer therefore sets "Default lost item fee refund on return policy" to "Refund lost item charge (only if unpaid)" (`refund_unpaid`), which this pull request adds to `koha-config.md`. |
| 6. A cover fills its box (CSS `object-fit: cover`). | Shrinking it so that the whole cover shows. | tundx's choice. The cover boxes are never smaller than the portrait boxes; only the fit made a cover look smaller. |

**Not included:** a fee for processing a lost book (Koha's `lost_item_processing_fee`); marking lost from the title's page a copy that is on loan; refunding money already paid.

## 5. Failure and retry

- **Write A fails or gets no usable response.** The loan still exists. Staff press "Lost" again; rule 5 charges only if Koha holds no charge yet.
- **Write B fails or gets no usable response.** Koha may or may not have ended the loan. If the book is still in "Books on loan", staff press "Lost" again, and rule 5 skips the charge. If it is gone, Koha ended the loan, and only write C may be missing.
- **Write C fails or gets no usable response.** The loan has ended and the patron owes the price, but the copy may not show "Lost". The title's page shows the copy as Koha holds it, and staff press "Mark lost" there (brief 031). Step 6 tells staff this.
- **The charge and the lost status are never half-applied in the other direction.** No write removes money, and the copy is marked lost only after the charge and the return.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
