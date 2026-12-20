- **Access:** Level 1
- **Last Updated:** 2026-12-19

# 034 — History page and timestamps

- **Status:** built
- **Size:** small. The feature only reads from Koha. It needs one more Koha setting, `RenewalLog`, which the maintainer turns on.
- **Changes data in Koha:** no
- **Related:** It adds a page to the sidebar group "Circulation" (briefs 008 and 023). It changes the title's page (briefs 013 and 027), the patron's summary card (briefs 020 and 024), "Books on loan" (brief 007), and the lists of brief 022.

## 1. Goal

Staff see what happened in the library, newest first: loans, returns, renewals, new titles and copies, lost and found copies, and removals. Each record shows when it was added and last changed, and each loan, return, and payment shows its time as well as its date.

## 2. What staff do and see

1. **The page "History"** (`/history`) is the last entry of the sidebar group "Circulation".
2. **The table** has the columns #, "When" (`YYYY-MM-DD HH:mm`), "Event", "Title", "Barcode", and "Patron". Title links to the title's page, and Patron, shown as "{card number} {last name}, {first name}", links to the patron's page. A value that does not apply or is no longer known is shown as a dash. The newest event comes first. The table is paged as `FE-008` says, with "Total: {N} events".
3. **The events** and their words are: "Checked out", "Returned", "Renewed", "Title added", "Copy added", "Marked lost", "Marked found", "Copy removed", and "Title removed".
4. **Filters** above the table: "Event", a list with "All events" first and then the events of step 3, in which "Marked lost" and "Marked found" are one choice, "Lost or found"; and "From" and "To", two dates. Changing a filter shows page 1. A "From" date after the "To" date shows the refusal of rule 2 under the filters.
5. A failure to load is shown as brief 003, part 2, step 9, describes, with "Try again".
6. **Timestamps.** Dates with a time use `YYYY-MM-DD HH:mm` in the library's time, which is the time of the offset that Koha sends.
   - The title's page shows "Added" (a date) before "Last modified" (brief 027).
   - The copies table on the title's page gains "Added" (a date) and "Last modified" (a date and time) as its last two columns.
   - The patron's summary card gains "Last modified" (a date and time) after "Expiration date" (brief 024, step 1).
   - "Books on loan" shows "Checkout date" with its time.
   - The charges and credits of brief 022 show the time of each. "Recent returns" already shows the date and time of each return (brief 008, rule 7) and does not change.

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| POST | `/api/v1/history/search` | 200 | `searchHistory` (new) |

`searchHistory` receives `event` (one of `checkedOut`, `returned`, `renewed`, `titleAdded`, `copyAdded`, `lostOrFound`, `copyRemoved`, `titleRemoved`, or `null` for all), `from` and `to` (dates or `null`), `page`, and `pageSize`. It returns `total` and `events`. Each event holds `at` (a date and time with its offset), `kind` (the event of step 3: one of the values above, with `markedLost` and `markedFound` in place of `lostOrFound`), and `titleId`, `title`, `barcode`, and `patron` (`id`, `cardNumber`, and `name`), each `null` when unknown. The build commits these shapes to `contracts/minioasis.openapi.json` first, as brief 015, decision 6, describes, with these other changes: `Title` and `Copy` gain `dateAdded` (a date); `Copy` gains `lastModified` (a date and time); `PatronRecord` gains `lastModified` (a date and time); and `Loan.checkoutDate` becomes a date and time with its offset.

| Situation | Status | Code | Title / detail |
| --- | --- | --- | --- |
| The body is not a JSON object, or a field is missing or has the wrong type. | 400 | `invalid_request` | "Invalid request" / "The request is not in the form that Minioasis expects." |
| Rule 1 | 400 | `history.invalid_page` | "Invalid page" / "The page must be at least 1, and the page size from 1 to 100." |
| Rule 2 | 400 | `history.invalid_date_range` | "Invalid dates" / "The "from" date must not be after the "to" date." |
| Koha fails, times out, or cannot be reached. | as brief 001 | masked | |

**Koha calls,** all reads:

- `searchHistory`: `GET /action_logs` with `q` for the chosen events and dates, `_order_by=-action_id`, `_page`, and `_per_page`; the total is Koha's `X-Total-Count`. Then one read each, for the page's rows only: the copies with `GET /items` and `q` on their numbers, the titles with `GET /biblios` and `q` on their numbers, and the patrons with `GET /patrons` and `q` on their numbers.
- The timestamps come from reads that the pages already make: the title's `creation_date`, the item's `acquisition_date` and `timestamp`, the patron's `updated_on`, and the checkout's `checkout_date`.

`searchHistory` returns patrons' names and card numbers, and logs none of them.

**Which log rows are events** (rule 3). Koha writes a row of its log, `action_logs`, for each of these:

| Event | Koha's `module` and `action` | What the row holds |
| --- | --- | --- |
| Checked out, Returned, Renewed | `CIRCULATION`, `ISSUE`, `RETURN`, `RENEWAL` | `object`: the patron's number. `info`: the copy's number, alone for `RETURN` and as `itemnumber` in a JSON object otherwise. |
| Title added, Title removed | `CATALOGUING`, `ADD` or `DELETE`, `info` that begins with "biblio" | `object`: the title's number. For `DELETE`, `info` and `diff` also hold the record as it was. |
| Copy added, Copy removed | `CATALOGUING`, `ADD` or `DELETE`, `info` "item" | `object`: the copy's number. |
| Marked lost, Marked found | `CATALOGUING`, `MODIFY`, `info` that begins with "item", and `diff` containing `"itemlost"` | `object`: the copy's number. In `diff`, `itemlost` holds the old value as `O` and the new value as `N`: `N` above 0 is lost, 0 is found. Koha leaves out of `diff` a value that did not change. |

**Rules the backend enforces** (each has a test):

1. `page` is at least 1, and `pageSize` from 1 to 100.
2. `from` must not be after `to`. A date is a whole day in the library's time zone (`MINIOASIS_TIME_ZONE`). The backend sends Koha the start of `from` and the end of `to` as RFC 3339 date-times with the zone's offset, because Koha's `q` on `timestamp` refuses a date alone (test Koha: 400 `bad_parameter`).
3. Only the rows of the table above are events. Every other row of Koha's log is left out, also from the total.
4. The barcode of a removed copy comes from the `diff` of its removal row. The title of a removed title comes from `245 $a` of the record in the `diff` of its removal row, and its `titleId` is `null`. Every other title and barcode comes from the current copy and title, found by the copy's number or, for a removed copy, by the `biblionumber` in its removal row; when Koha no longer holds them, the title, the barcode, and `titleId` are `null`.

**Test Koha check (`TS-013`):** a title and a copy are added, and the copy is lent, returned, marked lost through Koha's API, and marked found. `searchHistory` then returns these six events, newest first, with the right words, title, and barcode. The copy and the title are then removed, and `searchHistory` returns "Copy removed" with the barcode and no title, and "Title removed" with the title and no `titleId`. Koha's log keeps its rows.

## 4. Decisions

tundx decided on 2026-12-13, by decision card, that each title, copy, and patron shows when it was added and last changed, and that loans, returns, and payments show their time; tundx asked for a history page under "Circulation". The events are the agent's reading of tundx's words "checkout, checkin, new books, books lost, etc.", stated in the thread: patron changes and payments are left out, because the patron's page already shows them.

Evidence marked "test Koha" is from Koha 26.11 on 2026-12-13. Source references are to Koha `v26.11.00`.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. The history is Koha's log, read with `GET /action_logs`. | A log kept by Minioasis. | Minioasis keeps no records. Test Koha: the route returned rows for adding a title and a copy, removing a copy, and marking a copy lost and found, each with its time and a `diff`; `q` with `-like` on `diff` found the lost and found rows. Koha writes these rows when `CataloguingLog`, `IssueLog`, `ReturnLog`, and `RenewalLog` are on (`C4/Circulation.pm`, `Koha/Item.pm`, `C4/Biblio.pm`). On the test Koha, `RenewalLog` is off, so the maintainer turns it on (`koha-config.md`). Koha's daily cron does not delete log rows. |
| 2. The history starts when Koha's log starts. | Importing the old system's history. | The data migration does not write log rows, so older events are not shown. |
| 3. A late copy that counts as lost (brief 031, rule 5) has no event. | An event at the day it counts as lost. | Nothing is written to Koha for it, so Koha's log has no row. Likewise, when a lost copy is lent, Koha clears its lost status without a log row (`C4/Circulation.pm`, `AddIssue`, which saves with `log_action => 0`), so the history shows "Marked lost" and then "Checked out", with no "Marked found". |
| 4. "Added" for a title, copy, or patron is a date. | A date and time. | Koha keeps only the date: `biblio.datecreated`, `items.dateaccessioned`, and `borrowers.dateenrolled` are dates. "Last modified" is Koha's `timestamp` or `updated_on`. A copy's `timestamp` also changes at each loan and return, because Koha saves the item then (`C4/Circulation.pm`, `AddIssue` and `AddReturn`). |

**Not included:** patron changes, payments, fines, and reservations in the history; who did each action, because every action is the service account's; a history of one copy or one patron.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
