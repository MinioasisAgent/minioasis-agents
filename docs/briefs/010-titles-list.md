- **Access:** Level 1
- **Last Updated:** 2026-12-19

# 010 — Titles list

- **Status:** built
- **Size:** small. The feature only reads from Koha, and a mistake shows a wrong list, which staff can load again.
- **Changes data in Koha:** no
- **Related:** Built last, after brief 019. It is the "Find a book" that briefs 012 and 013 wait for. It removes "Recently added titles" of brief 013, part 2, step 3. It follows `FE-008` and `EX-014`.

## 1. Goal

Staff see every title in one paged list, newest first, and find a title by typing part of its title, author, or ISBN.

## 2. What staff do and see

1. The sidebar group "Catalogue" gets the entry "Titles", above "Add title". It opens `/titles`, titled "Titles", with an "Add title" button at the top right.
2. A text field, labelled "Title, author or ISBN", has the keyboard focus. Beside it is the line "Newest first, so a title that was just added is at the top." When the field is empty, the list holds every title.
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
5. Below the table, the page shows "Page {p}" with "Previous" and "Next", without a total (decision 1). "Next" is enabled while more titles follow. The page size fits the window (`FE-008`).
6. When no title matches the text, the page shows "No title matches this search." When Koha holds no title, it shows "No titles yet."
7. When the text is not valid, the title and detail of the answer appear below the field. A failure is shown as brief 003, part 2, step 9, describes, with "Try again". Back from a title's page shows the same text and page again.
8. **The add title page loses "Recently added titles".** After a server failure or no usable response to the title, brief 013, step 9, now says: "The title may have been added. Look for it at the top of Titles. If it is not there, choose Add title again."

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| POST | `/api/v1/titles/search` | 200 | `searchTitles` (new) |
| GET | `/api/v1/titles/recent` | removed | `listRecentTitles` (removed) |

`searchTitles` receives `text`, `page`, and `pageSize`. The request schema is `TitleSearch` (`text`, `page`, and `pageSize`, all required). The answer, `TitleSearchResult`, holds `hasMore`, which is true when at least one more title follows this page, and `titles`, one page of `TitleListEntry`. Each entry holds `id` (the Koha number, a string as in `TitleSummary`), `title`, `author`, and `isbn` (each a string or `null`), `materialTypeName` (a string or `null`), `copyCount` (a whole number), and `dateAdded` (a date, `YYYY-MM-DD`, or `null`). The build pull request writes these shapes into `contracts/minioasis.openapi.json` (brief 015, decision 6).

| Situation | Status | Code | Title / detail |
| --- | --- | --- | --- |
| The body is not a JSON object, or a field is missing or has the wrong type | 400 | `invalid_request` | "Invalid request" / "The request is not in the form that Minioasis expects." |
| The text, without white space around it, is longer than 100 characters | 400 | `titles.invalid_search` | "Invalid search" / "Type at most 100 characters." |
| `page` or `pageSize` is not a whole number, `page` is less than 1, or `pageSize` is outside 1 to 100 | 400 | `titles.invalid_page` | "Invalid page" / "The page must be at least 1, and the page size from 1 to 100." |
| Koha fails, times out, or cannot be reached | as brief 001 | as brief 001 | masked, with the trace identifier |

**Koha operations, both reads:** `GET /item_types` for the material type names, as `listMaterialTypes` reads them, and `GET /biblios` with `Accept: application/json`, `x-koha-embed: items`, `q`, `_page`, `_per_page`, and `_order_by=-biblio_id`. The test Koha (2026-12-10) returned `title`, `author`, `isbn`, `item_type`, `creation_date`, and the embedded `items` in this form, filtered with `q` and `-like`, and sent no `X-Total-Count`.

**Rules the backend enforces:**

1. The text, without white space around it, has 0 to 100 characters. An empty text matches every title. A text that is not empty is split into words at white space, and a title matches when every word is contained in its title, its author, or its ISBN, without regard to letter case. Each word may match a different field. For the ISBN, hyphens in the word are ignored, because brief 013 stores an ISBN without them.
2. `page` and `pageSize` follow brief 016, rule 2.
3. The order is always the Koha number, highest first.
4. The backend reads the page with `_page={page}` and `_per_page={pageSize}`. If Koha returns fewer than `pageSize` titles, `hasMore` is false. Otherwise the backend reads one more title with `_page={page × pageSize + 1}` and `_per_page=1`, which is the first title of the next page, and `hasMore` is true when Koha returns one (`EX-014`).
5. The number of copies is the number of embedded items. The material type name is the name of the title's item type from the same list as `listMaterialTypes`; an item type without a name gives its code.

The test Koha check (`TS-013`) shows rules 1, 3, and 4, including a search of two words that match different fields.

## 4. Decisions

1. **No total, only a page number** (tundx, 2026-12-10). Reason: Koha 26.11's list of titles sends no total (test Koha, 2026-12-10), and counting by reading every title would break `FE-008`. Patrons and returns keep their totals.
2. **One page for finding and listing,** as brief 016, decision 1, says for patrons. It replaces "Recently added titles".
3. **Newest first, also with a text,** because the list cannot count and a stable order makes "Next" predictable.
4. **The class mark is not a column.** Koha's list returns the title as JSON, which does not hold the class mark (brief 013), and reading MARC for every row would be slower. The class mark stays on the title's page.

Out of scope: searching by subject, publisher, or class mark; filters by material type.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
