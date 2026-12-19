- **Access:** Level 1
- **Last Updated:** 2026-12-19

# 042 — Search patrons by status

- **Status:** draft
- **Size:** small. The feature only reads from Koha, with the request that the patrons list already makes, so a mistake cannot change a record.
- **Changes data in Koha:** no
- **Related:** brief 025 (the advanced search of the patrons list, which gains one box), brief 030 (the patron's status, rule 2), brief 016 (the patrons list and its order), and brief 028 (the library's date).

## 1. Goal

Staff can list the patrons who are active, suspended, or terminated, so that they can follow up on suspended patrons and find terminated ones.

## 2. What staff do and see

1. The advanced search of the patrons list (brief 025, step 4) gains the list box "Status" after "Gender". It offers "Active", "Suspended", and "Terminated", the words of the Status column of the patrons list (brief 030, step 6).
2. Staff choose a status, fill any other boxes, and choose "Search". The list shows the patrons who have that status today and meet every other filled box, in name order, from page 1. Each row's Status column shows the chosen status. "Clear" empties the Status box with the others.
3. A search that has to check more than 1,000 patrons is refused (part 3, rule 4). The title "Too many patrons to check" and the detail "More than 1,000 patrons match the other boxes. Fill another box, such as Patron type, and search again." appear below the form, as other refusals do (brief 025, step 7). A search for "Terminated" is never refused for this reason.
4. A search for "Active" or "Suspended" takes longer than other searches: about one second for every 100 patrons checked (part 4, decision 2). The page shows its usual loading state meanwhile. A failure is shown as today, with "Try again".
5. Back from a patron's page shows the same form, the same values, and the same page again (brief 025, step 8).

The simple search does not change.

## 3. The API and the rules

No route changes. `PatronAdvancedSearch` gains the optional field `status`: `"active"`, `"suspended"`, `"terminated"`, or `null`. As with `gender`, any other value is answered with `patrons.invalid_request`. The build commits this field and the new error code to `contracts/minioasis.openapi.json` first, as brief 015, decision 6, describes.

| Situation | Status | Code | Title / detail |
| --- | --- | --- | --- |
| `status` is `"active"` or `"suspended"`, and more than 1,000 patrons meet the other conditions | 409 | `patrons.too_many_to_check` (new) | "Too many patrons to check" / "More than 1,000 patrons match the other boxes. Fill another box, such as Patron type, and search again." |
| Every other case | as brief 025 | as brief 025 | as brief 025 |

**Koha calls, all reads:** `GET /patron_categories`, as today, and `GET /patrons` with `x-koha-embed: extended_attributes, account_balance`, as today. For "Active" and "Suspended", the backend makes one `GET /patrons` request for each 200 patrons that it checks.

**Patron data.** As brief 016 says: no log line holds a search value or a patron's field.

**Rules the backend enforces:**

1. A filled `status` is one more condition of brief 025, rule 1: a patron matches only when the patron also meets every other filled field. A search with only `status` filled is not an empty search.
2. **Terminated.** The backend adds the Koha condition `{"extended_attributes.code": {"=": "TERMINATED"}}` to the query of brief 025. Koha orders, pages, and counts the patrons, as for any other field.
3. **Active and Suspended.** The backend reads, from Koha, every patron who meets the other conditions, in pages of 200 in the name order of brief 025, rule 3. It works out each patron's status by brief 030, rule 2, with the same patron categories and the same calculation as the patrons list. It keeps the patrons with the chosen status, in that order. It answers the requested page of them, and their number as the total. For "Active", the Koha query also requires `expiry_date` to be today or later, or empty, because a patron whose membership has expired is never active. "Today" is the library's date of brief 028.
4. **The limit.** When Koha's `X-Total-Count` of the first read of rule 3 is above 1,000, the backend makes no further read and answers `patrons.too_many_to_check`.
5. Patrons of a Staff category stay excluded inside Koha's query (brief 016, rule 4), so they are never counted toward the limit.

**Test Koha check (`TS-013`):** the check creates two patrons with a surname unique to the run. It terminates the first, and gives the second a charge of at least the deposit of its type. A search by that surname finds only the first with "Terminated", only the second with "Suspended", and neither with "Active". The check pays the charge and deletes both patrons.

## 4. Decisions

tundx asked on 2026-12-19 that the status of a patron be searchable in the advanced search. Evidence marked "test Koha" is from Koha 26.11 on 2026-12-19.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. The box offers the three statuses of the patrons list. | The reasons of a suspension, "membership expired" and "owes", as separate values. | Staff see these three words in the Status column. An expired membership can already be found with the Expiry date box. |
| 2. For "Active" and "Suspended", Minioasis checks every patron who meets the other boxes. | A Koha condition on the amount owed. | Koha refused a condition on `account_balance` with an internal error (test Koha), and Koha's REST API has no route that lists the charges of all patrons. Reading takes about 8 milliseconds for each patron (test Koha: 194 patrons with both embeds took 2.3 to 3.6 seconds in one request, and parallel requests were no faster). |
| 3. The backend reads in pages of 200. | One request for every patron. | Each Koha request has a deadline of 10 seconds (`EX-011`, `KohaOptions.Deadline`). A page of 200 takes about 2 seconds, so no single request comes near the deadline. |
| 4. A search that has to check more than 1,000 patrons is refused. | Finishing however long it takes. | 1,000 patrons take about 10 seconds. A longer wait would make the page look broken, and one more box narrows the search. tundx chooses this on a decision card (pending). |
| 5. "Terminated" is a Koha condition. | Checking every patron, as for the other two. | Koha filters on the attribute and pages the result itself, so this search stays as fast as any other. The condition must use `=`: the same condition written with a plain string matched no patron, while `{"=": "TERMINATED"}` and `{"-in": ["TERMINATED"]}` matched the terminated patron, also together with an IC condition (test Koha). |
| 6. The status is today's status, worked out as the patrons list works it out. | A status stored with each patron. | Minioasis has no database (tundx, 2026-12-12), and a stored status would become wrong when a patron pays or a membership expires. |

**Not included:** a status box in the simple search; searching by the reason of a suspension; sorting the list by status.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
