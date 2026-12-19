- **Access:** Level 1
- **Last Updated:** 2026-12-19

# 042 — Search for terminated patrons

- **Status:** draft
- **Size:** small. The feature only reads from Koha, with the request that the patrons list already makes, so a mistake cannot change a record.
- **Changes data in Koha:** no
- **Related:** brief 025 (the advanced search of the patrons list, which gains one box) and brief 030 (termination, rule 2, and decision 6).

## 1. Goal

Staff can list the terminated patrons with the advanced search of the patrons list, so that they can find a patron who has left or was removed.

## 2. What staff do and see

1. The advanced search of the patrons list (brief 025, step 4) gains the checkbox "Terminated" after the Expiry date boxes. It is not ticked when the form opens.
2. Staff tick "Terminated", fill any other boxes, and choose "Search". The list shows only the terminated patrons who meet every other filled box, in name order, from page 1. Their Status column shows "Terminated", and their rows are red (brief 030, step 6).
3. When "Terminated" is not ticked, it adds no condition: the search finds patrons of every status, as today. "Clear" removes the tick with the other boxes.
4. Back from a patron's page shows the same form, with the same tick and values, and the same page again (brief 025, step 8).

Active and suspended patrons are found as today. A suspension for an expired membership follows the Expiry date boxes, and the Status column shows every patron's status.

The simple search does not change.

## 3. The API and the rules

No route changes. `PatronAdvancedSearch` gains the optional field `terminated`, a boolean or `null`. `true` means "only terminated patrons". `false`, `null`, and a missing field all mean "not filled". Any other value is answered with `patrons.invalid_request`, as for a `gender` that the contract does not name. There is no new error code. The build commits this field to `contracts/minioasis.openapi.json` first, as brief 015, decision 6, describes.

**Koha calls, all reads:** the calls of brief 025, with one more condition in `q` when `terminated` is `true`.

**Patron data.** As brief 016 says: no log line holds a search value or a patron's field.

**Rules the backend enforces:**

1. When `terminated` is `true`, the backend adds the condition `{"extended_attributes.code": {"=": "TERMINATED"}}` to the conditions of brief 025, rule 1. A patron then matches only when the patron has the attribute `TERMINATED` and meets every other filled field. Koha orders, pages, and counts the patrons, as for any other field.
2. A search with only `terminated` set to `true` is not an empty search: it lists only the terminated patrons, in the name order of brief 025, rule 3.

**Test Koha check (`TS-013`):** the check creates two patrons with a surname unique to the run and terminates the first. A search by that surname with `terminated` set to `true` finds only the first, and the same search without it finds both. The check deletes both patrons.

## 4. Decisions

tundx asked on 2026-12-19 that the status of a patron be searchable in the advanced search. When shown that Koha cannot search by the amount owed, tundx decided the same day that active and suspended patrons are found with the expiry date, and that the search gains only a "Terminated" checkbox. Evidence marked "test Koha" is from Koha 26.11 on 2026-12-19.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. The search gains only a "Terminated" checkbox (tundx). | A Status box with Active, Suspended, and Terminated. | Koha refused a condition on `account_balance` with an internal error (test Koha), so finding the patrons who owe at least their deposit would mean reading and checking every patron, at about 8 milliseconds each (test Koha). A terminated patron is a Koha condition, so this search stays as fast as any other. |
| 2. An unticked box adds no condition. | Unticked meaning "not terminated". | Every other box of the form adds nothing when it is empty. Koha's REST API also cannot leave out the patrons who have one attribute, because its query joins each attribute as a separate row: `{"extended_attributes.code": {"!=": "TERMINATED"}}` still returned the terminated patron, through its IC attribute, and left out the patrons without attributes (test Koha). |
| 3. The condition uses `=`. | A plain string value. | `{"extended_attributes.code": "TERMINATED"}` matched no patron, while `{"=": "TERMINATED"}` matched the terminated patron, alone and together with an IC condition (test Koha). |

**Not included:** searching for active or suspended patrons, or for patrons who owe at least their deposit; a terminated box in the simple search.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
