- **Access:** Level 1
- **Last Updated:** 2027-01-02

# 016 — Patrons list, and paged recent returns

- **Status:** built
- **Size:** small. The feature only reads from Koha, and a mistake shows a wrong list, which staff can load again.
- **Changes data in Koha:** no
- **Changed on 2027-01-02:** recent returns leave out an ended loan that has no return time (part 3, rule 6).
- **Related:** Built after briefs 015 and 018. It replaces the page "Find member" of brief 006 and extends "Recent returns" of brief 008. It follows `FE-008` and `EX-014`.

## 1. Goal

Staff see every patron in one paged list, newest first, find a patron by typing, and see at once whose membership has expired. Recent returns are paged in the same way.

## 2. What staff do and see

1. The sidebar entry "Find patron" becomes "Patrons". It opens `/patrons`, titled "Patrons", with an "Add patron" button at the top right.
2. A text field, labelled "Card number, name, IC or mobile", has the keyboard focus. Beside it, "Total: N patrons" shows the number of patrons that match. When the field is empty, the list holds every patron, and the line "Newest first. A red row is a patron whose membership has expired." follows the total. While the field holds a text, the line says "In name order. A red row is a patron whose membership has expired."
3. The list follows the typing: 300 milliseconds after staff stop typing, the page asks for page 1 of the new search. An answer that arrives after a newer request is ignored.
4. The table has these columns:

   | Column | Content |
   | --- | --- |
   | # | The row's position in the whole list, from 1 |
   | Portrait | The portrait's thumbnail (brief 018), or a grey tile "No portrait" |
   | Name, gender and IC | First line: last name, first name, and Chinese name, as a link to the patron's page. Second line: gender, a middle dot, and the IC |
   | Mobile | The mobile number |
   | Patron type | The patron type's name |
   | Membership | "{date enrolled} to {expiry date}" |
   | Note | The note with its line breaks, and with long lines wrapped, on up to 6 lines, which fit beside the portrait. A longer note is cut with "…" after the sixth line, and the whole note appears when the pointer rests on it (changed on 2026-12-23; before, the note was on one line) |
   | Status | A dot and "Active" in green, or "Expired" in red |

   Every cell of an expired patron's row has a light red background. A value that Koha does not hold is shown as a dash.
5. Below the table, the page shows "Showing {from} to {to} of {total}. Page {p} of {pages}." with "Previous" and "Next", as `FE-008` says. The page size fits the window.
6. When no patron matches the text, the page shows "No patron matches this search." in place of the table. When Koha holds no patron, it shows "No patrons yet."
7. When the text is not valid (part 3), the title and detail of the answer appear below the field.
8. A failure is shown as brief 003, part 2, step 9, describes, with a "Try again" button that repeats the last request.
9. **Back** from a patron's page shows the same text, the same page, and its rows again, as brief 006, step 8, says for the search.
10. **Recent returns** (brief 008) get the column "#" first, the line "Total: N" beside the heading, and the paging line of step 5. After a return, the list reloads at page 1.

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| POST | `/api/v1/patrons/search` | 200 | `searchPatrons` (changed) |
| GET | `/api/v1/returns?page={p}&pageSize={n}` | 200 | `listRecentReturns` (changed) |

`searchPatrons` receives `text`, `page`, and `pageSize`. It returns `total` and `patrons`: one page of patron summaries. The schemas are `PatronSearch` (`text`, `page`, and `pageSize`, all required) and `PatronSearchResult` (`total` and `patrons`). `PatronSummary` gains three fields beside those of brief 006: `gender`, `dateEnrolled`, and `note`, typed as in `PatronRecord` and `null` when Koha holds no value. `listRecentReturns` takes the query parameters `page` and `pageSize`, both required, and returns the schema `RecentReturnPage` with `total` and `returns`, one page of brief 008's `RecentReturn`. The build pull request writes these shapes into `contracts/minioasis.openapi.json` (brief 015, decision 6).

| Situation | Status | Code | Title / detail |
| --- | --- | --- | --- |
| The body is not a JSON object, or a field is missing or has the wrong type | 400 | `invalid_request` | "Invalid request" / "The request is not in the form that Minioasis expects." |
| The text, without white space around it, is longer than 100 characters | 400 | `patrons.invalid_search` | "Invalid search" / "Type at most 100 characters." |
| `page` or `pageSize` is missing, not a whole number, `page` is less than 1, or `pageSize` is outside 1 to 100 | 400 | `patrons.invalid_page` or `returns.invalid_page` | "Invalid page" / "The page must be at least 1, and the page size from 1 to 100." |
| Koha fails, times out, or cannot be reached | as brief 001 | as brief 001 | masked, with the trace identifier |

**Koha operations, all reads:** `GET /patron_categories`, then `GET /patrons` with `q`, `_page`, `_per_page`, `_order_by`, and `x-koha-embed: extended_attributes`, in which columns of the patron are qualified with `me.`, such as `me.patron_id` and `me.category_id` (test Koha, 2026-12-10: `-patron_id` gave 500 with this embed); for returns, `GET /checkouts?checked_in=true&_order_by=-checkin_date` with `_page` and `_per_page`. The total is Koha's `X-Total-Count` header in both (test Koha, 2026-12-10).

**Patron data.** One page of names, ICs, mobile numbers, and notes goes only to signed-in staff. No log line holds the search text or a patron's field.

**Rules the backend enforces:**

1. The text, without white space around it, may now be empty; an empty text matches every patron. Otherwise rule 2 of brief 006 decides a match.
2. `page` is a whole number of at least 1, and `pageSize` a whole number from 1 to 100. Otherwise the backend answers 400 without calling Koha.
3. With an empty text, the order is the Koha number, highest first (`_order_by=-me.patron_id`), so that the newest patron comes first. With a text, the order is brief 006's: last name, first name, Koha number.
4. Patrons of a Staff category are excluded inside Koha's query, so that `total` and every page count only the patrons that staff may see.
5. A page past the end returns `patrons` empty and the true `total`.
6. `listRecentReturns` applies rule 2, orders by return time, newest first, and returns Koha's total. An ended loan that has no return time is not a return, so Koha leaves it out of both the list and the total. The migration creates such loans: the old system closed them because the patron reported the book lost, and the book never came back.
7. A missing or malformed `X-Total-Count` is an invalid response (`EX-014`, `ER-010`).

## 4. Decisions

1. **One page for finding and listing** (tundx, 2026-12-10, decision card). Reason: newest first with paging already shows a patron who was just added, so no separate "recently added" list is needed.
2. **Red means expired, and only expired** (tundx, 2026-12-10, decision card). It is Koha's `expired` value, as brief 006, rule 5, says.
3. **The list follows the typing** instead of waiting for a "Search" button, as the approved demo showed. One staff member types at a time, so the extra Koha reads are harmless.
4. **The order with a text stays alphabetical,** because a name search is easier to scan in name order. Without a text, newest first is the order of `FE-008`.

Out of scope: sorting by a column; filters by type or status.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
