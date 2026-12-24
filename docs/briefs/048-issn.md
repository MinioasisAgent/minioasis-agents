- **Access:** Level 1
- **Last Updated:** 2026-12-24

# 048 — ISSN on titles

- **Status:** built
- **Size:** normal. The feature writes the ISSN into a title's record in Koha, so it is not small. It is not risky, because the ISSN travels in the one write that Add title and Edit title already send, which either records the whole title or records nothing.
- **Changes data in Koha:** yes
- **Related briefs:** This brief changes brief 013 (rules 3 and 7), brief 014 (rule 3), brief 032 (part 2, step 1), and briefs 010 and 041 (the simple search of the titles list).

## 1. Goal

Staff can record a title's ISSN, see it on the title's page, and find the title by it in the simple and the advanced search, so that magazines and other serials are identified as books are by their ISBN.

## 2. What staff do and see

1. **Add title and Edit title** gain the optional text field "ISSN" directly after ISBN and its tick box "This book has no ISBN". The tick box does not affect the ISSN field, so a magazine without an ISBN has the box ticked and the ISSN filled in.
2. **The form check.** Staff may type the ISSN with or without its hyphen and with spaces. When the field is not empty and, without spaces and hyphens, is not seven digits followed by a digit, `X`, or `x`, the field shows "Type the ISSN as 8 digits, such as 0376-4583. The last may be X." and the save button stays disabled (`FE-007`). When the text has that form but fails another check of rule 1, the field shows "The ISSN is not valid. Check each digit against the magazine." An empty field is valid.
3. **The title's page** shows ISSN after ISBN, in the form `0376-4583`. A title without an ISSN shows the field as the page shows any other empty field.
4. **The titles list.** The search field is labelled "Title, author, ISBN, ISSN or barcode". A title is found by its whole ISSN, typed with or without the hyphen, or by part of it as stored, such as `0376`. The home page's "Find a title" placeholder follows the same label (brief 043, part 2, step 2). "Find a title" on the Reservations tab and `/search` of the patrons' Telegram bot use the same search, so they find a title by its ISSN too.
5. **The advanced search** of the titles list and of "Find a title" (brief 025, part 2, step 6) gains the text box "ISSN" directly after ISBN. It finds the titles whose ISSN contains every typed word, matched as in step 4.

## 3. The API and the rules

No route changes. In the first commit of the build, the contract changes as brief 015, decision 6, describes:

- `NewTitle` (used by `addTitle` and `updateTitle`) gains `issn`, a string or `null`, not required, after `noIsbn`. Its description states rule 1.
- `Title` gains `issn`, a string or `null`, required, after `isbn`.
- `addTitle` and `updateTitle` gain the 400 code `titles.invalid_issn`. The fields are still checked in the order of the properties of `NewTitle`.
- `TitleAdvancedSearch` gains `issn`, a string or `null`, after `isbn`, with the length limit of the other text fields. Its description states rule 5.
- The descriptions of `text` in `TitleSearch` and of the 200 answer of `searchTitles` name the ISSN and the barcode, as rule 5 and brief 041 say.

| Situation | Status | Code | Title / detail |
| --- | --- | --- | --- |
| Rule 1 | 400 | `titles.invalid_issn` | "Invalid ISSN" / "The ISSN is not valid. Check each digit against the magazine." The form shows the messages of step 2. |

No new Koha call. The ISSN is written by the existing writes of briefs 013 and 014, and read by the existing reads of `getTitle` and `searchTitles`. No patron data is involved.

**Rules the backend enforces** (each has a test):

1. The ISSN is optional. The backend trims white space (brief 003, part 3), removes spaces and hyphens, and turns a lower-case `x` into `X`. What remains must be seven ASCII digits followed by an ASCII digit or `X`. Its check digit must be correct: multiply the eight characters by 8, 7, 6, and so on down to 1, from the left, where `X` counts as 10; the sum must be divisible by 11. It must not be `00000000`, which passes that test but is only a placeholder. The backend stores it as the first four characters, a hyphen, and the last four, such as `0376-4583`. The checks other than the form were decided on 2026-12-24, together with those of the ISBN (brief 013, rule 3). An empty ISSN is not written.
2. Brief 013, rule 7, gains the place `022 __ $a` ISSN, written after `020` and before `041`. The test of the exact record includes it.
3. Brief 014, rule 3, treats `022 $a` as one of its places: a value replaces it, and an empty value removes it, and the field `022` too when no subfield is left.
4. `getTitle` reads the ISSN from the first `022 $a`, as brief 013, rule 8, reads every place, and returns it as the record holds it.
5. Brief 041, rule 1, gains the ISSN: a word also matches a title whose ISSN contains it, without regard to letter case. For the ISSN condition only, a word that, without hyphens, is seven digits followed by a digit, `X`, or `x` is written with its hyphen and an upper-case `X`, without a test of its check digit, so that `03764583` finds `0376-4583`; any other word is compared with the ISSN as typed. The title, the author, the ISBN, and the barcode are compared as before. The backend adds one condition, `-like` on Koha's field `issn`, to the conditions of each word. The ISSN box of the advanced search follows brief 025, rule 1: every word must be contained in the ISSN, and each word is written as this rule says for the ISSN condition.
6. The writes are sent once and never retried (`EX-010`), as before.

**Test Koha checks (`TS-013`),** each deleting the titles it creates: a title added with the ISSN `0376 4583` is read back as `0376-4583`; `updateTitle` with an empty ISSN removes `022`; the simple search and the advanced search's ISSN box, each with `03764583` and with `0376-4583`, find the title.

## 4. Decisions

tundx asked on 2026-12-20 to add the ISSN to titles. The rest was decided while this brief was written. Evidence marked "test Koha" is from Koha 26.11 on 2026-12-20.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. The ISSN is optional, and independent of the box "This book has no ISBN". | Required, or required when the box is ticked. | Only serials have an ISSN, and a book without an ISBN, such as an old local print, often has no ISSN either. Staff add it when the item shows one. |
| 2. The ISSN is stored with its hyphen, as `0376-4583`, in `022 $a`. | Without the hyphen, as the ISBN is stored. | MARC 21 records an ISSN in `022 $a` with its hyphen, and an ISBN in `020 $a` without hyphens. Each follows its standard, so Koha and any later system read the record correctly. Koha's default framework maps `022 $a` to `biblioitems.issn`. Test Koha: a record with `022 $a 0376-4583` was returned with `issn` `0376-4583`, and `q` with `-like` on `issn` found it. Consequence: the search writes a whole ISSN in the stored form (rule 5), and the data migration writes the old system's ISSNs in the same form. A record whose `022 $a` is not valid under rule 1 keeps it in Edit title until staff change it, as for the ISBN (brief 014, rule 2). |
| 3. The simple search finds a title by its ISSN, and the advanced search has an ISSN box. | Only one of the two. | Staff find a title by its ISBN in both places, and an ISSN is used in the same way. tundx asked for the advanced search box on 2026-12-20. One more condition on each word of the simple search costs little. |

**Not included:** the ISSN in the titles list; a check that no other title has the same ISSN; the volume or issue number of a serial.

## 5. Failure and retry

The ISSN travels in the single write of Add title and Edit title. A failure is handled, and staff may repeat the save, exactly as briefs 013 and 014 describe.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
