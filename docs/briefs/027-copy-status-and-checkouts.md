- **Access:** Level 1
- **Last Updated:** 2026-12-29

# 027 — Copy status, checkout counts, and "Last modified"

- **Status:** built
- **Size:** small. The feature only reads from Koha, through calls that the title's page and the titles list already make. The column "Borrower" (step 4), added on 2026-12-27, is also only a read.
- **Changes data in Koha:** no
- **Related:** Built after brief 026, which adds the column "Source" to the same copies table. It changes brief 013, step 10 (the title's page), and brief 010, step 4 (the titles list).

## 1. Goal

Staff see the status of each copy as Koha records it, and how often and how recently each title and copy was borrowed, so that they can answer a reader and judge which titles are used.

## 2. What staff do and see

1. **The copies table on the title's page** gains three columns after "Source": "Status", "Checkouts", and "Last checkout". Status shows Koha's statuses of the copy in Koha's order, joined with ", ", such as "Checked out, Reserved", with the words of the table below. A status that the table does not name is shown as Koha's code. Checkouts is a whole number. Last checkout is a date, `YYYY-MM-DD`, or "Never".

   | Koha's code | Word shown |
   | --- | --- |
   | `available` | Available |
   | `checked_out` | Checked out |
   | `local_use` | Local use |
   | `in_transit` | In transit |
   | `lost` | Lost |
   | `withdrawn` | Withdrawn |
   | `damaged` | Damaged |
   | `not_for_loan` | Not for loan |
   | `on_hold` | Reserved |
   | `recalled` | Recalled |
   | `restricted` | Restricted |

2. **The title's details** on the title's page gain three facts: "Last modified", as `YYYY-MM-DD HH:mm` in the library's time; "Checkouts", the title's total; and "Last checkout", a date or "Never".
3. **The titles list** (brief 010, step 4) shows, for each title, "Last modified", a date, `YYYY-MM-DD`, in place of "Added", and the title's checkouts and last checkout. Brief 010, step 4, says how the card words them. The list keeps its order: the title that Koha added last comes first.
4. **The borrower of a copy.** The copies table on the title's page gains the column "Borrower" after "Status". For a copy on loan, it shows the patron who has the copy, as "{name} ({card number})", with the card number shown with at least four digits, such as "Ali bin Ahmad (0123)". The text is a link to the patron's page (`/patrons/{id}`), as on "Return books" (brief 049). For a copy that is not on loan, the cell is empty. The menu "Action" of a copy on loan still offers no "Mark lost": staff open the borrower's page and press "Lost" in "Books on loan" (brief 039).

## 3. The API and the rules

No route changes. The build commits these shapes to `contracts/minioasis.openapi.json` first, as brief 015, decision 6, describes:

- `Copy` gains `status` (an array of Koha's status codes, as strings), `checkoutCount` (a whole number), and `lastCheckout` (a date, `YYYY-MM-DD`, or `null`).
- `Copy` gains the required field `borrower`: a `ReturnPerson` (brief 008), or `null`. The build of this change of 2026-12-27 commits it to the contract first.
- `Title` gains `lastModified` (a date and time with its offset from UTC, or `null`), `checkoutCount`, and `lastCheckout`.
- `TitleListEntry` loses `dateAdded` and gains `lastModified`, `checkoutCount`, and `lastCheckout`, with the same types.

No new error code. Koha's failures are translated as before.

**Koha calls,** all reads:

- `getTitle`: `GET /biblios/{id}/items` sends `x-koha-embed: _status,checkout.patron` (the patron since 2026-12-27), and the backend also reads `GET /biblios/{id}` with `Accept: application/json` for `timestamp`.
- `searchTitles`: no new call. The embedded items already carry `checkouts_count` and `last_checkout_date`, and the title carries `timestamp`.

**Rules the backend enforces** (each has a test):

1. A copy's `status` is Koha's `_status` array, unchanged and in Koha's order. Words are chosen by the frontend, because they are only display.
2. A copy's `checkoutCount` is Koha's `checkouts_count`, or 0 when Koha holds none. Its `lastCheckout` is Koha's `last_checkout_date`.
3. A title's `checkoutCount` is the sum over its copies, and its `lastCheckout` is the latest `lastCheckout` of its copies, or `null` when none has one.
4. A title's `lastModified` is Koha's `timestamp` of the title, with its offset unchanged. The frontend shows it in the library's time, which is the time of that offset.
5. A copy's `borrower` is the patron of the copy's current loan, from Koha's embedded `checkout.patron`: `id` is `patron_id`, `cardNumber` is `cardnumber`, and `name` is built as for a return (brief 008). It is `null` when the copy is not on loan, or when Koha's response embeds no patron.

**Test Koha check (`TS-013`):** a title with one copy that the check lends and returns shows the status `checked_out` while it is lent and `available` after the return, with `checkoutCount` 1 and today's `lastCheckout`. The check deletes what it creates. While the copy is lent, its `borrower` is the patron of the loan; after the return, it is `null`.

## 4. Decisions

tundx decided on 2026-12-11: each copy shows its status, Koha is the single source of truth for it, and staff do not change a status in this feature; the titles list shows "Last modified" instead of "Added"; each title shows its total checkouts and its last checkout.

Evidence marked "test Koha" is from Koha 26.11 on 2026-12-11. Source references are to Koha `v26.11.00`.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. The status is Koha's computed `_status`. | Reading `lost_status`, `withdrawn`, and the other fields, and combining them in Minioasis. | Koha computes it in `Koha/Item.pm`, `_status`, from the checkout, transfer, lost, withdrawn, damaged, not-for-loan, reservation, recall, and restriction values. Minioasis invents no status. Test Koha returned `["checked_out"]` and `["available"]`. `GET /items` refuses this embed, so only `GET /biblios/{id}/items` uses it. |
| 2. "On hold" is shown as "Reserved". | Koha's own word. | Minioasis calls a hold a reservation everywhere (brief 023). |
| 3. The counts are Koha's `checkouts_count` and `last_checkout_date`. | Counting past loans. | Koha raises `issues` and sets `datelastborrowed` in `C4/Circulation.pm`, `AddIssue`; a renewal does not count as a checkout. A copy that staff remove no longer counts toward its title's total. |
| 4. "Last modified" is the title's `timestamp`. | The latest change of the title or any copy. | Test Koha: an edit of the subject alone changed the title's `timestamp`, and adding a copy did not. A copy's change is therefore not a change of the title. |
| 5. The titles list keeps the order "newest added first". | Ordering by "Last modified". | tundx asked only for the column. Staff still find a title that they have just added at the top. |
| 6. The borrower comes from the embed `checkout.patron` of the same request. | A second request for each copy on loan. | Koha embeds the loan's patron in `GET /biblios/{id}/items` (test Koha, 2026-12-24), so the title's page makes no extra call to Koha. tundx asked for the column on 2026-12-27, so that staff go from a copy to its borrower in one click. |
| 7. A copy on loan has no "Mark lost" on the title's page. | Marking it lost there. | tundx's choice on 2026-12-27. Marking a book on loan lost makes the borrower owe money and can suspend the borrower, and only the patron's page shows the amount owed and the status (brief 039). The column "Borrower" leads staff there. |

**Not included:** "Mark lost" for a copy on loan on the title's page (decision 7); changing a copy's status, such as marking it lost, damaged, or withdrawn, which can charge a patron and needs its own brief; the reason for a status, such as which kind of loss; a history of past loans.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
