- **Access:** Level 1
- **Last Updated:** 2026-12-19

# 041 — Find a title by a copy's barcode

- **Status:** approved
- **Size:** small. The feature only reads from Koha, and a mistake shows a wrong list, which staff can load again.
- **Changes data in Koha:** no
- **Related:** It changes the simple search of brief 010 (part 2, step 2, and rule 1), which "Find a title" of brief 023 and `/search` of the Telegram bot (brief 038) also use. The advanced search of brief 025 keeps its own "Copy barcode" field.

## 1. Goal

Staff can type or scan a copy's barcode into the search field of the titles list, and the list shows the title of that copy.

## 2. What staff do and see

1. On the titles list (`/titles`), the search field is labelled "Title, author, ISBN or barcode".
2. Staff type or scan a barcode, or part of one. The list shows each title that has a copy whose barcode contains what was typed, in the same columns, order, and paging as before.
3. Words can be mixed. For example, "potter 00123" finds a title with "Potter" in its title and a copy whose barcode contains "00123".
4. The "Copies" column, and every other column that counts copies, counts all of the title's copies, not only the copy whose barcode matched.
5. "Find a title" on a patron's Reservations tab finds a title by barcode in the same way, because it uses the same search. Its field keeps its label "Find a title".
6. Every message and failure stays as brief 010 describes.

## 3. The API and the rules

No route, field, or error code changes. In the first commit of the build, the description of `text` in the schema `TitleSearch` of `contracts/minioasis.openapi.json` changes to "What staff typed: words of a title, an author, an ISBN, or a copy's barcode", as brief 015, decision 6, describes.

**Koha calls, all reads:** the calls of brief 010, with one more condition in `q` for each word, and, when the text is not empty, a second read of the page's titles by their numbers (rule 2).

**Rules the backend enforces:**

1. Brief 010, rule 1, gains the barcode. A title matches when every word is contained in its title, its author, its ISBN, or the barcode of one of its copies, without regard to letter case. Each word may match a different field. For the ISBN, hyphens in the word are ignored, as before. For the barcode, the word is compared as typed.
2. Each title in the answer holds all of its copies. When the text is not empty, the backend therefore takes only the title numbers from the first read, and reads those titles again with `biblio_id` `-in` the numbers, with every copy, before it builds the page, as brief 025, rule 5, does for the copy fields. `hasMore` comes from the first read.
3. The order and the paging of brief 010, rules 3 and 4, do not change.

**Test Koha check (`TS-013`):** the check creates a title with two copies, searches with part of one copy's barcode in lowercase, and finds that title with both copies; it then searches with a title word and the same part of the barcode, and finds it again. The check deletes what it creates.

## 4. Decisions

tundx asked on 2026-12-19 that the simple search of titles also find a barcode. The agent decided the rest.

Evidence marked "test Koha" is from Koha 26.11 on 2026-12-19.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. A word matches a barcode that contains it. | Only an exact match of the whole barcode. | Every other word of the simple search, and the "Copy barcode" field of brief 025, match by "contains". A scanned barcode contains itself, so a scan still finds its title, and part of a barcode finds it too. A short number may then also match some barcodes, as it already matches ISBNs. |
| 2. The barcode is compared with the word as typed. | Removing hyphens, as for the ISBN. | Hyphens are removed from an ISBN because brief 013 stores an ISBN without them. A barcode is stored exactly as staff scanned or typed it. |
| 3. Every search with text reads the page's titles a second time (rule 2). | A second read only for the titles that matched by barcode alone. | When a word matches only a barcode, Koha returns only the matching copy of that title (test Koha: a title with 6 copies, found by one barcode, came back with 1 copy). Koha's answer does not say which field matched, and the backend cannot tell without repeating Koha's rules for letter case and accents. The consequence is one more Koha read for each search with text, which one staff member does not notice. |
| 4. "Find a title" and the Telegram bot's `/search` also find a barcode. | Keeping their search as it was. | They call the same search, and one rule for all three is simpler. A barcode is not personal data, so a patron who finds a title by its barcode learns nothing new. |

**Not included:** a barcode column in the titles list (the title's page lists each copy's barcode); opening the title's page at once when a scan finds exactly one title; a barcode search on the patrons list.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
