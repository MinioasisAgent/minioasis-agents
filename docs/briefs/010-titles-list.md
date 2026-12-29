- **Access:** Level 1
- **Last Updated:** 2026-12-29

# 010 — Titles list

- **Status:** built
- **Size:** small. The feature only reads from Koha, and a mistake shows a wrong list, which staff can load again.
- **Changes data in Koha:** no
- **Changed on 2026-12-29:** the list shows one card for each title in place of a table row, each card says how many copies are on the shelf, and the list loads 50 titles at a time as staff scroll, with a button "Back to top" and without "Previous" and "Next" (part 2, steps 4, 5, 6, and 8; part 3, rule 7; decisions 5 to 7). The change only reads from Koha.
- **Related:** Built last, after brief 019. It is the "Find a book" that briefs 012 and 013 wait for. It removes "Recently added titles" of brief 013, part 2, step 3. It follows `FE-008` and `EX-014`.

## 1. Goal

Staff see every title in one paged list, newest first, and find a title by typing part of its title, author, or ISBN.

## 2. What staff do and see

1. The sidebar group "Catalogue" gets the entry "Titles", above "Add title". It opens `/titles`, titled "Titles", with an "Add title" button at the top right.
2. A text field, labelled "Title, author or ISBN", has the keyboard focus. Beside it, "Total: N titles" shows the number of titles that match, as on the patrons list (brief 016, step 2), and the line "Newest first, so a title that was just added is at the top." follows. When the field is empty, the list holds every title.
3. The list follows the typing, as brief 016, step 3, says.
4. **The list shows one card for each title.** The cards stand side by side, as many in a row as fit the window, and each card is at least 320 pixels wide. A card holds:

   | Part | Content |
   | --- | --- |
   | Cover | The cover's thumbnail, at the left, as brief 012, part 2, step 7, says |
   | Title | The title, as a link to the title's page `/titles/{id}` |
   | Author and ISBN | The author, a middle dot, and the ISBN, on one line |
   | Material type | The material type's name |
   | Copies | "{n} copies", or "1 copy", or "No copies" |
   | On the shelf | "{m} on the shelf" on a green label, or "None on the shelf" on a grey label. A title without copies shows no such label. Rule 7 says which copies count. |
   | Checkouts | "{n} checkouts, last {date}", or "1 checkout, last {date}", or "Never checked out" (brief 027, part 2, step 3) |
   | Last modified | "Last modified {date}" (brief 027, part 2, step 3) |

   Dates are shown as `YYYY-MM-DD`. A value that Koha does not hold is shown as a dash. A text that does not fit on its line is cut with "…", and pointing at it shows it whole. The list has no "#" column and no column widths to drag, because it is no longer a table. Each copy's barcode and status stay on the title's page.
5. **The list loads 50 titles at a time, as staff scroll** (decision 6). The page first shows the newest 50 titles that match. When staff scroll near the end of the cards, the page loads the next 50 and adds them below, as long as more titles follow. The list has no "Previous" and "Next", and no line "Showing … Page …".
   - While more titles load, the line "Loading more titles…" shows below the cards. When every matching title is shown and the list is longer than one screen, the line "No more titles." shows there.
   - When loading more titles fails, the failure shows below the cards with "Try again", as step 8 says, and the cards already shown stay.
   - A title shows once, also when a title that was added in the meantime moves the others by one place.
   - A new text or a new advanced search starts again with the first 50 titles.
   - The button "Back to top" appears at the bottom right of the window as soon as staff have scrolled down by more than one screen. It shows the top of the page and puts the keyboard focus in the search field, or on the first field of the advanced search.
6. **The total arrives after the rows** (decision 1). The page shows the rows as soon as `searchTitles` answers. Until `countTitles` answers, the total beside the field is not shown. When the first 50 titles are fewer than 50, the page knows the total from the cards and does not call `countTitles`. The page counts once for each text or advanced search, and not again when it loads more titles of the same search. When `countTitles` fails, the page shows no total and no message, because the list still works.
7. When no title matches the text, the page shows "No title matches this search." When Koha holds no title, it shows "No titles yet."
8. When the text is not valid, the title and detail of the answer appear below the field. A failure is shown as brief 003, part 2, step 9, describes, with "Try again". Back from another page shows the same text, the same cards, and the same place in the list again, without a new request.
9. **The add title page loses "Recently added titles".** After a server failure or no usable response to the title, brief 013, step 9, now says: "The title may have been added. Look for it at the top of Titles. If it is not there, choose Add title again."

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| POST | `/api/v1/titles/search` | 200 | `searchTitles` (new) |
| GET | `/api/v1/titles/recent` | removed | `listRecentTitles` (removed) |
| POST | `/api/v1/titles/count` | 200 | `countTitles` (new, 2026-12-27) |

`searchTitles` receives `text`, `page`, and `pageSize`. The request schema is `TitleSearch` (`text`, `page`, and `pageSize`, all required). The answer, `TitleSearchResult`, holds `hasMore`, which is true when at least one more title follows this page, and `titles`, one page of `TitleListEntry`. Each entry holds `id` (the Koha number, a string as in `TitleSummary`), `title`, `author`, and `isbn` (each a string or `null`), `materialTypeName` (a string or `null`), `copyCount` (a whole number), and `dateAdded` (a date, `YYYY-MM-DD`, or `null`). Since 2026-12-29 each entry also holds `onShelfCount` (a whole number, required): the number of the title's copies that are on the shelf (rule 7). The build pull request writes these shapes into `contracts/minioasis.openapi.json` (brief 015, decision 6).

`countTitles` receives the same `text` and `advanced` as `searchTitles`, without `page` and `pageSize`, and returns `total`: the number of titles that match. It gives the same 400 answers as `searchTitles`, except `titles.invalid_page`. Its shapes are in the contract of this pull request.

| Situation | Status | Code | Title / detail |
| --- | --- | --- | --- |
| The body is not a JSON object, or a field is missing or has the wrong type | 400 | `invalid_request` | "Invalid request" / "The request is not in the form that Minioasis expects." |
| The text, without white space around it, is longer than 100 characters | 400 | `titles.invalid_search` | "Invalid search" / "Type at most 100 characters." |
| `page` or `pageSize` is not a whole number, `page` is less than 1, or `pageSize` is outside 1 to 100 | 400 | `titles.invalid_page` | "Invalid page" / "The page must be at least 1, and the page size from 1 to 100." |
| Koha fails, times out, or cannot be reached | as brief 001 | as brief 001 | masked, with the trace identifier |

**Koha operations, both reads:** `GET /item_types` for the material type names, as `listMaterialTypes` reads them, and `GET /biblios` with `Accept: application/json`, `x-koha-embed: items`, `q`, `_page`, `_per_page`, and `_order_by=-biblio_id`. The test Koha (2026-12-10) returned `title`, `author`, `isbn`, `item_type`, `creation_date`, and the embedded `items` in this form, filtered with `q` and `-like`, and sent no `X-Total-Count`; the test Koha sent none again on 2026-12-27, while `GET /patrons` and `GET /items` did. `countTitles` uses only `GET /biblios` with `q`, `_page`, `_per_page=1`, and `_order_by=-biblio_id`, and, for a list field of the advanced search, the same list reads as `searchTitles`. It does not read the item types. It sends `x-koha-embed: items` only when `q` holds a condition on a copy, which is every text that is not empty (the barcode, brief 041) and an advanced search with a copy field, because the test Koha answers 500 for such a condition without the embed (2026-12-27). With the embed, Koha still counts one position for each title, not for each copy (test Koha, 2026-12-27). For `onShelfCount`, `searchTitles` also reads `GET /holds?_per_page=-1` once for each search, without an embed and at the same time as the titles, because it needs only the `item_id` of each hold; `countTitles` does not.

**Rules the backend enforces:**

1. The text, without white space around it, has 0 to 100 characters. An empty text matches every title. A text that is not empty is split into words at white space, and a title matches when every word is contained in its title, its author, or its ISBN, without regard to letter case. Each word may match a different field. For the ISBN, hyphens in the word are ignored, because brief 013 stores an ISBN without them.
2. `page` and `pageSize` follow brief 016, rule 2.
3. The order is always the Koha number, highest first.
4. The backend reads the page with `_page={page}` and `_per_page={pageSize}`. If Koha returns fewer than `pageSize` titles, `hasMore` is false. Otherwise the backend reads one more title with `_page={page × pageSize + 1}` and `_per_page=1`, which is the first title of the next page, and `hasMore` is true when Koha returns one (`EX-014`).
5. The number of copies is the number of embedded items. The material type name is the name of the title's item type from the same list as `listMaterialTypes`; an item type without a name gives its code.
6. `countTitles` finds the total by asking Koha whether a title exists at a position: Koha returns a title for `_page={position}` with `_per_page=1` exactly when at least that many titles match. The backend sends 2 such reads at the same time, and waits for both before the next round. Two, because the test Koha answers only 2 requests at once (2026-12-27), so more reads at once only wait in Koha's queue.
   1. The first rounds ask for the next two powers of 3: 3 and 9, then 27 and 81, and so on, until a position holds no title or the position 14,348,907 (3^15) holds one. The largest position that holds a title is the lower bound, and the smallest that holds none is the upper bound. When position 3 holds no title, the bounds are 0 and 3. When position 14,348,907 holds a title, the backend returns 14,348,907.
   2. Each further round asks for the 2 positions that split the space between the bounds into three equal parts, or for the one position between them when only one is left, and narrows the bounds. When the upper bound is one more than the lower bound, the lower bound is the total.
   3. A list field of the advanced search that matches no entry gives the total 0, without a title read, as it gives no titles in `searchTitles` (brief 032, part 3).
   4. When a read fails, the backend returns the failure, not a partial count.

   For 30 titles this takes 6 rounds and 11 reads; for 10,000 titles, about 14 rounds and 28 reads. On the test Koha one round takes about 0.35 seconds. A title added or removed while the backend counts may make the total differ by that title.
7. `onShelfCount` is the number of the title's embedded items that are on the shelf, by the definition of brief 023, part 3, rule 10: the copy can be lent (`lost_status` 0, `withdrawn` 0, and `effective_not_for_loan_status` 0), it has no `checked_out_date`, and no hold names it. A hold names a copy when its `item_id` is the copy's. When the read of the holds fails, `searchTitles` returns the failure, not a list with a wrong count.

The test Koha check (`TS-013`) shows rules 1, 3, 4, 6, and 7, including a search of two words that match different fields, and a total that equals the number of titles that `searchTitles` returns over all pages for the same text. For rule 7, a title with two copies has `onShelfCount` 2, then 1 while the check lends one copy, and 2 again after the return.

## 4. Decisions

1. **A total, counted by asking Koha for single positions, in its own request** (tundx, 2026-12-27, asked for the most efficient way). Koha 26.11's list of titles sends no total, and reading every matching title to count it would grow slow with the catalogue. Asking whether a title exists at a position costs one small read. Reads go 2 at a time, because the test Koha answers 2 requests at once; 8 at a time took 8 to 13 seconds for 28 titles in the check of 2026-12-27, because the extra reads only waited. The count is a separate request, so that the rows never wait for it and paging does not count again. `searchTitles` keeps `hasMore`, so "Find a title" and the Telegram bot, which need no total, pay nothing for it.
2. **One page for finding and listing,** as brief 016, decision 1, says for patrons. It replaces "Recently added titles".
3. **Newest first, also with a text,** because a stable order makes "Next" predictable.
4. **The class mark is not a column.** Koha's list returns the title as JSON, which does not hold the class mark (brief 013), and reading MARC for every row would be slower. The class mark stays on the title's page.
5. **One card for each title, not a table row** (tundx, 2026-12-29). A row with a cover is 133 pixels high and as wide as the window, so a 16-inch screen showed about 5 titles. Cards beside each other show three to four times as many in the same space. Consequence: this list loses the "#" column and the column widths that staff could drag (`FE-009`); every value of the old row is still on the card.
6. **50 titles at a time, loaded as staff scroll, with no "Previous" and "Next"** (tundx, 2026-12-29: "show more titles per page, like 50 cards per page", and later "load automatically when I scroll to the end", "no need to show next and previous", and a button "that leads the staff to the start of the page"). This departs from `FE-008`, which sizes a page to the window and shows "Previous" and "Next"; `FE-008` now says so for a list of cards. The API does not change: the page asks `searchTitles` for page 1, 2, 3, and so on, each with `pageSize` 50, and stops when `hasMore` is false. Consequence: a long scroll keeps every loaded card on the page, and each card with a cover loads one thumbnail. The test Koha answered a page of 50 with the embedded copies in about 1 second (2026-12-29).
7. **Minioasis counts the copies on the shelf from the copies' fields, with brief 023's definition.** Instead of: Koha's computed status of each copy (brief 027, decision 1). The test Koha refuses every embed below `items` on `GET /biblios` ("Not in enum list", 2026-12-29), so the computed status would need one read of `GET /biblios/{id}/items` for each title, 50 for a page. The embedded copies already hold `lost_status`, `withdrawn`, `effective_not_for_loan_status`, and `checked_out_date` (test Koha, 2026-12-29), and one read of the holds tells which copies are set aside. Consequence: the count follows the same rule as the list "To fetch from the shelf", and a damaged copy that can still be lent counts as on the shelf, as it does there.

Out of scope: searching by subject, publisher, or class mark; filters by material type.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
