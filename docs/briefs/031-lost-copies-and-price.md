- **Access:** Level 1
- **Last Updated:** 2026-12-13

# 031 — Lost copies and the price of a copy

- **Status:** draft
- **Size:** normal. The feature writes to Koha, so it is not small. It is not risky, because each write is one Koha call that either records the change or records nothing, and staff can repeat it.
- **Changes data in Koha:** yes
- **Related:** It changes the copies of briefs 013, 014, 019, 026, and 027, the books on loan of briefs 007 and 024, and the estimate of brief 022, rule 7.

## 1. Goal

Staff record the price of each copy, mark a copy that is missing from the library as lost, and mark it found again in one step. A late copy counts as lost once its fine reaches its price, and its fine never grows beyond its price.

## 2. What staff do and see

1. **The price of a copy.** The copies table of Add title (brief 019) gains the column "Price" after "Source". The form "Add a copy" and a copy's edit row on the title's page (brief 014, step 4) gain the field "Price". The copies table on the title's page gains the column "Price" after "Source", which shows the price with two decimals, such as "45.90", or a dash when the copy has none. The price is optional. A price that breaks rule 1 shows "Type a price from 0.01 to 999999.99, with at most two decimals." under the field, and the save button stays disabled (`FE-007`).
2. **Mark lost.** On the title's page, each copy whose status includes neither "Checked out" nor "Lost" has the button "Mark lost". It asks "Mark copy {barcode} as lost?" with "Mark lost" and "Cancel". After the copy is marked, the copies table reloads and the copy's status shows "Lost".
3. **Mark found.** A copy whose status includes "Lost" and not "Checked out" has the button "Found" instead. It asks nothing, because staff press it with the copy in their hand. After the copy is marked, the copies table reloads and shows the copy's new status, such as "Available".
4. **A refusal or a failure.** A copy that was lent in the meantime gives "This copy is on loan. Return it first." under the copies table, and the table reloads. After a server failure or no usable response, the failure is followed by "The change may not have been saved. The table now shows the copy as Koha holds it.", and the table reloads. Staff may press the button again.
5. **A late copy that counts as lost.** A copy on loan counts as lost when it has a price and its fine estimate, before the cap of step 6, has reached that price (rule 5). On the title's page, its status then shows "Checked out, Lost". On the patron's page, its row in "Books on loan" keeps its red background, and State shows "Lost" in red in place of "Overdue". The loan stays on the patron's record. When the book is returned, Koha charges the fine, which is at most the price, and the copy no longer counts as lost.
6. **The fine stops at the price.** On the patron's page, the estimate of each late book (brief 022) is at most the copy's price. Koha charges the fine at the return with the same limit.

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| POST | `/api/v1/titles/{id}/copies/{copyId}/lost` | 204 | `markCopyLost` (new) |
| DELETE | `/api/v1/titles/{id}/copies/{copyId}/lost` | 204 | `markCopyFound` (new) |

The build commits these shapes to `contracts/minioasis.openapi.json` first, as brief 015, decision 6, describes. `NewCopy`, `AddedCopy`, and `Copy` gain `price`, a number or `null`. `Loan` gains `lost`, a boolean. `addCopy`, `updateCopy`, and `getTitle` keep their routes.

| Situation | Status | Code | Title / detail |
| --- | --- | --- | --- |
| Rule 1 | 400 | `titles.invalid_price` | "Invalid price" / "The price must be from 0.01 to 999999.99, with at most two decimals." (new) |
| Rule 2 | 409 | `titles.copy_on_loan` | As brief 014: "Copy on loan" / "This copy is on loan. Return it first." |
| `{id}` or `{copyId}` is invalid, or the title has no copy `{copyId}`. | 400 or 404 | As brief 014 | As brief 014 |
| Koha fails, times out, or cannot be reached. | as brief 001 | masked | |

**Koha calls,** each with the deadline of brief 001:

- `markCopyLost` and `markCopyFound`: `GET /biblios/{id}/items` with `x-koha-embed: _status` (read), which finds the copy among the title's copies and gives its status, then `PUT /biblios/{id}/items/{copyId}` with only `lost_status` (write): 1 to mark it lost, 0 to mark it found.
- `addCopy` and `updateCopy`: the write also sends `replacement_price` (`null` for no price).
- `getTitle`: each copy's `price` is the item's `replacement_price`. The items read also embeds `checkout`, which gives the loan of a copy on loan. For each copy on loan whose due date has passed and that has a price, the backend reads the patron's category with `GET /patrons/{patron_id}` (read), and makes the reads of brief 022, rule 7, for the estimate.
- `listPatronLoans` and `getPatronFines`: for each late loan, the item's `replacement_price`, read with the item as these operations read it today.

No patron data is added to any answer, and none is logged.

**Rules the backend enforces** (each has a test):

1. A price is optional. A missing value and `null` mean none. `getTitle` returns `null` for a price of 0 in Koha, such as one from the data migration. Otherwise it is a number from 0.01 to 999999.99 with at most two decimals, which Koha's column `replacementprice`, `decimal(8,2)`, holds exactly. `updateCopy` without a price clears the copy's price, as it clears its source (brief 026, rule 5).
2. `markCopyLost` refuses with 409 `titles.copy_on_loan`, and writes nothing, when the copy's status includes `checked_out`. A copy whose status already includes `lost` gets 204, and nothing is written.
3. `markCopyFound` refuses with 409 `titles.copy_on_loan`, and writes nothing, when the copy's status includes `checked_out`. A copy whose status does not include `lost` gets 204, and nothing is written.
4. Each write is sent once and never retried (`EX-010`). Koha's 404 on the write gives 404 `titles.copy_not_found`.
5. A copy on loan **counts as lost** when its price is above 0 and its estimate, computed as brief 022, rule 7, says but without `overduefinescap` and without the limit of rule 6, is equal to or above its price. Then `getTitle` adds `lost` to the end of the copy's `status` when Koha's status does not hold it, and the loan's `lost` is `true` in `listPatronLoans`. Otherwise `lost` is `false`. Nothing is written to Koha.
6. The estimate of a late book (brief 022, rule 7) is at most the copy's price when the price is above 0 and the effective rule `cap_fine_to_replacement_price` of the patron's category is on, as Koha's `C4::Overdues::CalcFine` limits it. The backend reads that rule with the rules that rule 7 already reads. The last sentence of brief 022, rule 7, therefore no longer lists `cap_fine_to_replacement_price` among what the estimate ignores.

**Test Koha checks (`TS-013`),** each deleting what it creates:

- Rules 2 and 3: a copy is marked lost, shows `lost` in `getTitle`, is marked lost again with 204, and is marked found and shows `available`. A lent copy is refused with 409 by both operations, and its `lost_status` stays 0.
- Rule 1: `addCopy` with a price, then `getTitle`, returns the price; `updateCopy` without a price clears it.
- Rules 5 and 6 are covered by unit tests with answers in the shape that the test Koha returns, because the test Koha cannot make a loan late without waiting.

## 4. Decisions

tundx decided on 2026-12-13, by decision cards and in the thread: staff mark only a copy that is not on loan as lost; a lost copy goes back to available easily; each copy has its own price; a late copy counts as lost once its fine reaches its price, its loan stays, and its fine stops at the price and is charged at the return; Minioasis works the late copy's status out each time and saves nothing (after tundx said that a stock check is not needed soon).

Evidence marked "test Koha" is from Koha 26.11 on 2026-12-13. Source references are to Koha `v26.11.00`.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. The price is Koha's `replacement_price` of the item (MARC `952 $v`). | A new field. | It is Koha's field for the price of a copy, and Koha's fine limit reads it (`C4/Overdues.pm`, `CalcFine`). The old system also held a price for each copy, which the data migration can copy here. |
| 2. Lost is Koha's `lost_status` 1. | Another value of Koha's list `LOST`. | Test Koha: `PUT /biblios/{id}/items/{item_id}` with `lost_status` 1 set `lost_date` and made the status `["lost"]`; `lost_status` 0 cleared both. `Koha/Item.pm`, `store`, then only records a statistic and refunds nothing, because nothing was charged. Koha does not check the value against its list `LOST`, which is empty on the test Koha. |
| 3. Found needs no question. | A question, as for Mark lost. | tundx asked that staff make a lost copy available easily. Marking it found again undoes a mistake at once. |
| 4. A copy on loan cannot be marked lost. | Ending the loan and charging the patron. | tundx's choice. A book that a patron loses is handled by rule 5 or by a later brief that charges for it. |
| 5. A late copy counts as lost without a write to Koha. | A nightly job that saves the status in Koha. | tundx's choice, so that the backend has no scheduled job. Every reader of Minioasis's API, such as a later Telegram bot, gets the same answer. The consequence is that Koha itself shows such a copy only as checked out, and the advanced search for the status "Lost" (brief 025) finds only copies that staff marked lost. A later stock check may need a nightly job that saves the status (`docs/ROADMAP.md`). Saving it would cost the fine: Koha charges no overdue fine at the return of a copy whose `itemlost` is set (`C4/Circulation.pm`, `AddReturn`). |
| 6. The limit is Koha's own rule "Cap fine at replacement price", which the maintainer turns on in the default rule (`koha-config.md`). | Minioasis limiting the fine itself. | Koha charges the fine at the return (brief 022, decision 5), and only Koha's rule limits what Koha charges. Minioasis sets other rules for each patron type (brief 004) but not this one, so the default rule applies to every type. `useDefaultReplacementCost` must be off, because with it on Koha caps the fine of a copy without a price at its item type's default cost (`C4/Overdues.pm`, `CalcFine`), which the estimate does not do. |
| 7. Lending a lost copy clears its lost status. | Refusing the loan. | Koha's `AddIssue` sets `itemlost` to 0 (`C4/Circulation.pm`) when `IssueLostItem` lets the loan go ahead (`koha-config.md`, "Choices that Minioasis works with"). A copy found on the shelf and lent is therefore no longer lost. Koha's source also clears the lost status at a check-in of a copy that is not on loan, unless `BlockReturnOfLostItems` is on (`C4/Circulation.pm`, `AddReturn`), so scanning it on "Return books" may mark it found too. This is not proven, and the feature does not rely on it. |

**Not included:** charging a patron for a lost book; marking a copy on loan lost; the kinds of loss, damage, and withdrawal; a list of all lost copies; restoring a removed copy.

## 5. Failure and retry

- **Mark lost or Found receives no usable response.** Koha may or may not hold the change. The table reloads and shows the copy as Koha holds it, so staff see whether to press again. Pressing again is harmless, because rules 2 and 3 write nothing when the copy already has the requested status.
- **A copy save with a price fails.** It fails as briefs 013, 014, and 019 describe. The price adds no Koha call.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
