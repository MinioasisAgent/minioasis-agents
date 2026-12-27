- **Access:** Level 1
- **Last Updated:** 2026-12-27

# 010 — Titles list

- **Status:** built
- **Size:** small. The feature only reads from Koha, and a mistake shows a wrong list, which staff can load again.
- **Changes data in Koha:** no
- **Related:** Built last, after brief 019. It is the "Find a book" that briefs 012 and 013 wait for. It removes "Recently added titles" of brief 013, part 2, step 3. It follows `FE-008` and `EX-014`.

## 1. Goal

Staff see every title in one paged list, newest first, and find a title by typing part of its title, author, or ISBN.

## 2. What staff do and see

1. The sidebar group "Catalogue" gets the entry "Titles", above "Add title". It opens `/titles`, titled "Titles", with an "Add title" button at the top right.
2. A text field, labelled "Title, author or ISBN", has the keyboard focus. Beside it, "Total: N titles" shows the number of titles that match, as on the patrons list (brief 016, step 2), and the line "Newest first, so a title that was just added is at the top." follows. When the field is empty, the list holds every title.
3. The list follows the typing, as brief 016, step 3, says.
4. The table has these columns:

   | Column | Content |
   | --- | --- |
   | # | The row's position in the whole list, from 1 |
   | Cover | The cover's thumbnail, as brief 012, part 2, step 7, says |
   | Title, author and ISBN | First line: the title, as a link to the title's page `/titles/{id}`. Second line: the author, a middle dot, and the ISBN |
   | Material type | The material type's name |
   | Copies | The number of copies |
   | Added | The date on which Koha created the title, as `YYYY-MM-DD` |

   A value that Koha does not hold is shown as a dash.
5. Below the table, the page shows "Showing {from} to {to} of {total}. Page {p} of {pages}." with "Previous" and "Next", as on the patrons list (brief 016, step 5). "Next" is enabled while more titles follow. The page size fits the window (`FE-008`).
6. **The total arrives after the rows** (decision 1). The page shows the rows as soon as `searchTitles` answers. Until `countTitles` answers, the total beside the field is not shown, and the line below the table says only "Page {p}". When the first page holds fewer titles than the page size, the page knows the total from the rows and does not call `countTitles`. The page counts once for each text or advanced search, and not again when staff go to another page of the same search. When `countTitles` fails, the page shows no total and no message, because the list still works.
7. When no title matches the text, the page shows "No title matches this search." When Koha holds no title, it shows "No titles yet."
8. When the text is not valid, the title and detail of the answer appear below the field. A failure is shown as brief 003, part 2, step 9, describes, with "Try again". Back from a title's page shows the same text and page again.
9. **The add title page loses "Recently added titles".** After a server failure or no usable response to the title, brief 013, step 9, now says: "The title may have been added. Look for it at the top of Titles. If it is not there, choose Add title again."

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| POST | `/api/v1/titles/search` | 200 | `searchTitles` (new) |
| GET | `/api/v1/titles/recent` | removed | `listRecentTitles` (removed) |
| POST | `/api/v1/titles/count` | 200 | `countTitles` (new, 2026-12-27) |

`searchTitles` receives `text`, `page`, and `pageSize`. The request schema is `TitleSearch` (`text`, `page`, and `pageSize`, all required). The answer, `TitleSearchResult`, holds `hasMore`, which is true when at least one more title follows this page, and `titles`, one page of `TitleListEntry`. Each entry holds `id` (the Koha number, a string as in `TitleSummary`), `title`, `author`, and `isbn` (each a string or `null`), `materialTypeName` (a string or `null`), `copyCount` (a whole number), and `dateAdded` (a date, `YYYY-MM-DD`, or `null`). The build pull request writes these shapes into `contracts/minioasis.openapi.json` (brief 015, decision 6).

`countTitles` receives the same `text` and `advanced` as `searchTitles`, without `page` and `pageSize`, and returns `total`: the number of titles that match. It gives the same 400 answers as `searchTitles`, except `titles.invalid_page`. Its shapes are in the contract of this pull request.

| Situation | Status | Code | Title / detail |
| --- | --- | --- | --- |
| The body is not a JSON object, or a field is missing or has the wrong type | 400 | `invalid_request` | "Invalid request" / "The request is not in the form that Minioasis expects." |
| The text, without white space around it, is longer than 100 characters | 400 | `titles.invalid_search` | "Invalid search" / "Type at most 100 characters." |
| `page` or `pageSize` is not a whole number, `page` is less than 1, or `pageSize` is outside 1 to 100 | 400 | `titles.invalid_page` | "Invalid page" / "The page must be at least 1, and the page size from 1 to 100." |
| Koha fails, times out, or cannot be reached | as brief 001 | as brief 001 | masked, with the trace identifier |

**Koha operations, both reads:** `GET /item_types` for the material type names, as `listMaterialTypes` reads them, and `GET /biblios` with `Accept: application/json`, `x-koha-embed: items`, `q`, `_page`, `_per_page`, and `_order_by=-biblio_id`. The test Koha (2026-12-10) returned `title`, `author`, `isbn`, `item_type`, `creation_date`, and the embedded `items` in this form, filtered with `q` and `-like`, and sent no `X-Total-Count`; the test Koha sent none again on 2026-12-27, while `GET /patrons` and `GET /items` did. `countTitles` uses only `GET /biblios` with `q`, `_page`, `_per_page=1`, and `_order_by=-biblio_id`, and, for a list field of the advanced search, the same list reads as `searchTitles`. It does not read the item types. It sends `x-koha-embed: items` only when `q` holds a condition on a copy, which is every text that is not empty (the barcode, brief 041) and an advanced search with a copy field, because the test Koha answers 500 for such a condition without the embed (2026-12-27). With the embed, Koha still counts one position for each title, not for each copy (test Koha, 2026-12-27).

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

   For 30 titles this takes about 5 rounds and 10 reads; for 10,000 titles, about 14 rounds and 28 reads. On the test Koha one round takes about 0.35 seconds. A title added or removed while the backend counts may make the total differ by that title.

The test Koha check (`TS-013`) shows rules 1, 3, 4, and 6, including a search of two words that match different fields, and a total that equals the number of titles that `searchTitles` returns over all pages for the same text.

## 4. Decisions

1. **A total, counted by asking Koha for single positions, in its own request** (tundx, 2026-12-27, asked for the most efficient way). Koha 26.11's list of titles sends no total, and reading every matching title to count it would grow slow with the catalogue. Asking whether a title exists at a position costs one small read. Reads go 2 at a time, because the test Koha answers 2 requests at once; 8 at a time took 8 to 13 seconds for 28 titles in the check of 2026-12-27, because the extra reads only waited. The count is a separate request, so that the rows never wait for it and paging does not count again. `searchTitles` keeps `hasMore`, so "Find a title" and the Telegram bot, which need no total, pay nothing for it.
2. **One page for finding and listing,** as brief 016, decision 1, says for patrons. It replaces "Recently added titles".
3. **Newest first, also with a text,** because a stable order makes "Next" predictable.
4. **The class mark is not a column.** Koha's list returns the title as JSON, which does not hold the class mark (brief 013), and reading MARC for every row would be slower. The class mark stays on the title's page.

Out of scope: searching by subject, publisher, or class mark; filters by material type.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
