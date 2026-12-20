- **Access:** Level 1
- **Last Updated:** 2026-12-20

# 039 — Mark a book on loan lost, and a smaller cover box

- **Status:** built
- **Size:** risky. The feature charges the patron money, and it makes three writes to Koha that can stop half-way.
- **Changes data in Koha:** yes
- **Related:** brief 031 (a copy on the shelf marked lost; its decision 4 left out a copy on loan), briefs 022 and 037 (charges and fines), brief 030 (suspension), brief 023 (reservations), brief 026 (the cover box).

## 1. Goal

Staff mark a book on loan as lost when the patron admits losing it, or when it comes back damaged beyond repair. The loan ends, the copy shows "Lost", and the patron owes a set multiple of the copy's price on top of any late fine. The cover on the title's page has the portrait's size.

## 2. What staff do and see

1. **The button.** On the patron's page, the last column of "Books on loan" holds "Lost" after "Renew". A book that comes back damaged beyond repair is handled the same way: staff press "Lost" on its loan instead of returning it. Repairable damage is not part of this brief.
2. **The question.** "Lost" asks "Mark copy {barcode} as lost? The patron will owe {charge} for it, on top of any late fine." with "Mark lost" and "Cancel". {charge} is the loan's new field `lostCharge` (part 3), with two decimals.
3. **Done.** After "Mark lost", the line "Copy {barcode} is marked lost. The patron owes {charge} for it." shows above the table. The table, "Owes", and the patron's status reload; the patron is often "Suspended" now (brief 030). On the title's page the copy shows "Lost". On the Fines tab the patron has a "Lost book" charge of {charge}, and any late fine of the book stays owed. Because Koha ends the loan with a return, the book also appears in "Recent returns" and on the History page as returned.
4. **A copy without a price.** When `lostCharge` is `null`, "Lost" shows no question. It shows under the table "This copy has no price. Add its price on the title's page first." Nothing changes.
5. **A refusal.** Every refusal of part 3 shows its detail under the table, and the table reloads.
6. **A failure.** After a server failure or no usable response, the failure is followed by "The change may have stopped half-way. Wait one minute. If the book is still in Books on loan, press Lost again. If it is gone, open the title's page and check that the copy shows Lost; if it does not, press Mark lost there." "Lost" stays hidden in that row for one minute, as "Pay" does in brief 022, step 7. The table, "Owes", and the status reload.
7. **A lost book that turns up.** Staff press "Found" on the title's page (brief 031). An unpaid "Lost book" charge is then removed, and money already paid is kept (decision 5). A late fine stays. Scanning the book on "Return books" does not clear the lost status, because Koha answers that the book is not on loan.
8. **The cover box.** On the title's page the cover box becomes 180 × 240 pixels, the size of the portrait on the patron's page, in place of 240 × 320. A cover is still shrunk, never cropped, so that the whole cover shows. Other cover boxes do not change.

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| POST | `/api/v1/patrons/{id}/loans/{itemId}/lost` | 204 | `markLoanLost` (new) |

`markLoanLost` has no request body. `Loan` gains the required field `lostCharge`, a number or `null`: the copy's price (brief 031, rule 1) times the multiple (rule 6), rounded to two decimals, or `null` when the copy has no price. `listPatronLoans`, `checkOutBook`, `renewLoan`, and `renewLoanByBarcode` return it. The build commits the route, its codes, and the field to `contracts/minioasis.openapi.json` first, as brief 015, decision 6, describes.

| Situation | Status | Code | Title / detail shown to staff |
| --- | --- | --- | --- |
| The patron id is not valid. | 400 | `patrons.invalid_identifier` | As brief 003. |
| The item id is not valid (brief 001, part 3). | 400 | `lost.invalid_identifier` | "Invalid item identifier" / "The item identifier must be a valid positive identifier." |
| Koha has no patron with that number. | 404 | `patrons.not_found` | As brief 003. |
| Rule 2. | 404 | `lost.not_on_loan` | "Not on loan" / "This book is not on loan to this patron." |
| Rule 3. | 409 | `lost.no_price` | "No price" / "This copy has no price. Add its price on the title's page first." |
| Rule 4. | 409 | `lost.reserved` | "Reserved" / "Another patron is waiting for a copy of this title, so this book cannot be marked lost now. Tell the maintainer." |
| Koha fails, times out, refuses a write, or cannot be reached. | As brief 001 | | Masked, with the trace identifier. |

**Koha requests,** each with the time limit of brief 001:

- Reads: `GET /patrons/{patron_id}`; the patron's checkouts, as `listPatronLoans` reads them; the item's `replacement_price`, as brief 031 reads it; `GET /holds?biblio_id={biblio_id}&_per_page=-1`; and `GET /patrons/{patron_id}/account/debits` with a URL-encoded `q` of `{"type":"LOST","checkout_id":<checkout_id>}` and `_per_page=-1`, as brief 037 filters this route.
- Write A: `POST /patrons/{patron_id}/account/debits` with exactly `type` `LOST`, `amount` (the `lostCharge`), `item_id`, `checkout_id`, and `library_id` (`MINIOASIS_KOHA_LIBRARY_ID`).
- Write B: `POST /checkins` with exactly `item_id` and `library_id`.
- Write C: `PUT /biblios/{biblio_id}/items/{item_id}` with only `lost_status` 1, as brief 031 sends it.

No patron data is added to any answer, and none is logged.

**Rules the backend enforces** (each has a test):

1. The item id must be valid by brief 001, part 3; otherwise the answer is `lost.invalid_identifier`, without a call to Koha.
2. The patron must have a current loan of the item; otherwise the answer is `lost.not_on_loan`, and nothing is written.
3. The copy must have a price above 0; otherwise the answer is `lost.no_price`, and nothing is written.
4. The title must have no reservation that waits for a copy: a hold whose `status` is `null` and whose `suspended` is `false`. Otherwise the answer is `lost.reserved`, and nothing is written. Decision 4 says why.
5. The writes run in the order A, B, C, each sent once and never retried (`EX-010`). Any answer to a write other than its success status (201, 200, 200) stops the sequence and gives the masked failure of brief 001. Write A is skipped when the patron already has a `LOST` debit whose `checkout_id` is this loan's, so that a repeat after a failure does not charge twice. A repeat within Koha's processing time of a lost answer could still charge twice; step 6's minute covers this, as brief 022, part 5, describes for payments.
6. The multiple is the new required setting `MINIOASIS_LOST_BOOK_PRICE_MULTIPLE`: a number from 1 to 10 with at most two decimals, such as `2`. The backend refuses to start without a valid value, as for `MINIOASIS_TIME_ZONE` (brief 028). `docs/running.md`, `docs/deploying.md`, `.env.example`, and `docker-compose.yml` list it.
7. `getPatronFines`, `listPatronCharges`, and `listPatronCredits` need no change: brief 022 already shows `LOST` as "Lost book".

**Test Koha checks (`TS-013`):**

- Rules 2 to 5: a check lends a copy with a price and posts an `OVERDUE` debit with the loan's `checkout_id`, as brief 037's check does. It marks the loan lost and confirms that the loan is gone, that the copy's `lost_status` is 1, that the patron has one `LOST` debit of the `lostCharge` with the loan's id in `old_checkout_id`, and that the late fine is still owed. It then marks the copy found (brief 031) and confirms that Koha removed the unpaid `LOST` charge. A copy without a price and a title with a waiting reservation are refused, with no write.
- Rule 5's repeat: a request after write A alone, which the check makes with Koha directly, adds no second `LOST` debit.

## 4. Decisions

tundx decided on 2026-12-19, by decision cards and in the thread: the patron pays the late fine plus a multiple of the price, which the maintainer sets as a server setting; a copy without a price is refused until staff add its price; when a lost book turns up, only the unpaid charge is removed, and money collected is never refunded; the cover is never cropped, and the cover box on the title's page is 180 × 240, as the portrait's; a book damaged beyond repair is handled as lost.

Evidence marked "test Koha" is from Koha 26.11 on 2026-12-19. Source references are to Koha `v26.11.00`.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. The charge is the late fine plus the price times the multiple. The fine stays as Koha calculates it at the return, which is at most the price (brief 031, decision 6). | The price only, or the price plus the fine. | tundx's choice. Write B sends no `exempt_fine`, so Koha keeps the fine. |
| 2. Minioasis makes the three writes itself. | Koha's `LostItem`, which charges and ends the loan in one call. | No route of Koha's REST API calls `LostItem` (`Koha/REST/V1`). `PUT .../items/{id}` with `lost_status` 1 only records a statistic (`Koha/Item.pm`, `store`). `LostItem` would also charge only the price, not a multiple. |
| 3. The order is charge, return, then lost. | Any other order. | A return clears the lost status of a lost copy and then refunds a `LOST` charge of that copy (`C4/Circulation.pm`, `AddReturn`; `Koha/Item.pm`, `_set_found_trigger`). So the copy can be marked lost only after the return. The charge comes first because the loan still exists then, so staff can press "Lost" again after a failure, and rule 5 prevents a second charge. Test Koha: write A, the return, then write C gave one `LOST` debit with `old_checkout_id` set and a copy with the status `lost`. |
| 4. A title with a waiting reservation is refused. | Marking the copy lost anyway. | `AddReturn` looks for a reservation after it ends the loan, and with `HoldsAutoFill` on (brief 008) Koha sets the copy aside for it (`Koha/REST/V1/Checkins.pm`). The reserving patron would be told that a lost book is ready, and Koha's API cannot take a reservation back from "set aside". Minioasis cannot list a title's waiting reservations, so staff ask the maintainer, who sees them in Koha. |
| 5. When a lost book turns up, Koha removes only what is still owed for it. | Paid money becomes credit, or the charge stays. | tundx's choice. "Found" runs Koha's `_set_found_trigger`. Test Koha, with no rule set: "Found" set an unpaid `LOST` debit to `FOUND` and added a `LOST_FOUND` credit of the same amount. Koha's default rule would also turn money already paid into credit. The maintainer therefore sets "Default lost item fee refund on return policy" to "Refund lost item charge (only if unpaid)" and leaves `NoRefundOnLostReturnedItemsAge` empty (`koha-config.md`). Not proven on the test Koha: that a paid charge then stays paid. |
| 6. The multiple is a server setting. | A field on the Settings page. | tundx's choice. Koha's API has no writable place for such a value, and Minioasis keeps no database. Staff cannot change the multiple; the maintainer changes it when deploying. |
| 7. The question shows the charge, but the request sends no amount to compare. | Sending the amount, as `payFines` does (brief 022, decision 7). | The price changes only when staff edit the copy. Adding a body later is possible, because a new optional field breaks no client. |

**Not included:** a fee for processing a lost book (Koha's `lost_item_processing_fee`); marking lost from the title's page a copy that is on loan; refunding money already paid; repairable damage (brief 044).

## 5. Failure and retry

- **Write A fails or gets no usable response.** The loan still exists. After one minute staff press "Lost" again, and rule 5 charges only if Koha holds no charge yet.
- **Write B fails or gets no usable response.** Koha may or may not have ended the loan. If the book is still in "Books on loan", staff press "Lost" again, and rule 5 skips the charge. If it is gone, only write C may be missing. If Koha keeps refusing the return, staff waive the "Lost book" charge on the Fines tab and tell the maintainer. A waived charge still counts for rule 5, so a later "Lost" on the same loan charges nothing.
- **Write C fails or gets no usable response.** The loan has ended and the patron owes the charge, but the copy may not show "Lost". Staff press "Mark lost" on the title's page (brief 031), as step 6 says.
- **Staff close or reload the page while "Mark lost" runs.** The page first asks "Copy {barcode} is still being marked lost. Leave this page?" when staff go to another page of Minioasis, and the browser asks with its own words when staff close or reload the tab. If staff leave anyway, the browser abandons the request, and the backend stops where it is (`EX-012`): the patron may owe the charge and the loan may have ended, while the copy does not show "Lost". Staff then open the patron's page. If the book is still in "Books on loan", they press "Lost" again, and rule 5 skips the charge. If it is gone, they open the title's page and, if the copy does not show "Lost", press "Mark lost" there. The maintainer chose on 2026-12-20 to name this case instead of letting the backend finish the writes after the browser has left.
- **The copy is never marked lost before the charge and the return,** so a half-done sequence never leaves a lost copy on loan.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
