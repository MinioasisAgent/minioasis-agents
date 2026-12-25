- **Access:** Level 1
- **Last Updated:** 2026-12-25

# 032 — ISBN, series, tags, several languages, and list entries

- **Status:** built
- **Size:** normal. The feature writes to Koha, so it is not small. It is not risky, because each write is one Koha call that either records the change or records nothing, as briefs 013, 014, and 026 already describe. It changes what a title and a copy hold in Koha, which this brief settles.
- **Changes data in Koha:** yes
- **Changed on 2026-12-25:** the author and the languages are compulsory (part 2, steps 3 and 9; part 3, rules 2 and 7; decisions 8 to 10).
- **Related:** It changes briefs 013, 014, 019, 025, and 026. Brief 033 adds renaming and removal to the same lists, and is built after this brief.

## 1. Goal

Staff give every title an ISBN or say that it has none, give every title an author or say that it has none, give every title one or more languages, give a title a series and several tags, and choose a publisher, source, series, or tag from its list or add a new entry from the field itself. Titles and copies hold the list entry itself, not a copy of its name, so that a rename in brief 033 shows on every title at once.

## 2. What staff do and see

1. **The title fields** on Add title and Edit title become, in this order: Title, Material type, ISBN with the tick box "This book has no ISBN" beside it, Class mark, Author, Publisher, Series, Subject, Languages, Tags, and Binding.
2. **ISBN** is required unless the box is ticked. Ticking the box empties the ISBN field and disables it. With the field empty and the box not ticked, the field shows "Type the ISBN, or tick "This book has no ISBN"." and the save button stays disabled (`FE-007`). Edit title of a title without an ISBN opens with the box ticked.
3. **Languages** is a box like Material type that lets staff choose one or more languages. Each chosen language appears as a small label with a "×" that removes it, in the order chosen. A language is required: with none chosen, the box shows "This field is required." and the save button stays disabled (`FE-007`). This also applies to Edit title of an older title that has no language, so staff choose its language before they can save any other change to it.
4. **Publisher, Series, and a copy's Source** are boxes as brief 026, step 5, describes, with one addition: when the typed text, without regard to letter case, is not the name of an entry, the list ends with the choice "Add "{text}"". It appears once every matching entry is loaded (brief 026, step 5), because only then is it certain that no entry has that name. Choosing it adds the text to its list at once, shows "Adding…" meanwhile, and selects the new entry. A name that the list already holds shows "{name} is already in the list." under the box, so that staff choose it from the list. A failure shows "{name} could not be added. Try again." under the box. The empty list says "No series yet. Type a name to add one." for Series, and the same for the other lists with their own word.
5. **Tags** is the same box, but staff may choose several entries, which appear as labels with "×", as Languages do.
6. **The title's page** shows Series, Tags, and Languages, with tags and languages joined with ", ".
7. **A value that is not in the list.** A title or copy that holds a value that is not an entry of its list, such as a publisher's name saved before this brief, shows "{value} (not in the list)" as brief 026, step 6, describes, and Edit keeps it while staff do not change it.
8. **Advanced search** of the titles list (brief 025) gains the text boxes Series and Tag after Publisher. Publisher, Series, Tag, and Copy source find the titles whose entry has a name that contains every typed word.
9. **Author** is required unless the tick box "This title has no author" beside it is ticked, for example for a magazine. Ticking the box empties the Author field and disables it. With the field empty and the box not ticked, the field shows "Type the author, or tick "This title has no author"." and the save button stays disabled (`FE-007`). Edit title of a title without an author opens with the box ticked.

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| POST | `/api/v1/series/search` | 200 | `searchSeries` (new) |
| POST | `/api/v1/series` | 201, the new entry | `addSeries` (new) |
| POST | `/api/v1/tags/search` | 200 | `searchTags` (new) |
| POST | `/api/v1/tags` | 201, the new entry | `addTag` (new) |

The four new operations use the shapes, rules, and error codes of the publisher operations of brief 026. The build commits these shapes to `contracts/minioasis.openapi.json` first, as brief 015, decision 6, describes:

- A new schema `ListValue` holds `id` (a string), `name` (a string), and `inList` (a boolean). For an entry, `id` is its number and `name` its name. For a value that is not an entry, `id` and `name` are both the value that the record holds, and `inList` is `false`.
- `NewTitle` (used by `addTitle` and `updateTitle`): `noIsbn` (a boolean, required) is added; `publisher` becomes `publisherId`; `seriesId` (a string or `null`) and `tagIds` (an array of strings) are added; `languageId` becomes `languageIds` (an array of strings).
- `NewTitle`, changed on 2026-12-25: `noAuthor` (a boolean, required) is added directly before `author`. `languageIds` becomes required and holds 1 to 10 strings; it can no longer be `null`. The descriptions follow rules 2 and 7, and the fields are still checked in the order of the properties. `Title` does not change, because an older title may hold no author or no language.
- `Title`: `publisher` and the new `series` are a `ListValue` or `null`; the new `tags` is an array of `ListValue`; `language` becomes `languages`, an array of the language entries that it held.
- `NewCopy` (used by `addCopy` and `updateCopy`): `source` becomes `sourceId`. `AddedCopy` and `Copy`: `source` is a `ListValue` or `null`.
- `TitleAdvancedSearch` gains `series` and `tag`, strings or `null`.

| Situation | Status | Code | Title / detail |
| --- | --- | --- | --- |
| Rule 1 | 400 | `titles.isbn_required` | "ISBN required" / "Type the ISBN, or tick "This book has no ISBN"." (new) |
| Rule 2 | 400 | `titles.invalid_language` | As brief 013, also when no language is given |
| Rule 7 | 400 | `titles.author_required` | "Author required" / "Type the author, or tick "This title has no author"." (new) |
| Rule 3, series | 400 | `titles.invalid_series` | "Invalid series" / "Choose a series from the list." (new) |
| Rule 3, tag | 400 | `titles.invalid_tag` | "Invalid tag" / "Choose each tag from the list, once." (new) |
| Rule 3, publisher or source | 400 | `titles.invalid_publisher`, `titles.invalid_source` | As brief 026 |

**Where a title and a copy hold each value** (MARC 21, as brief 013, rule 7, writes it):

| Value | Place | What it holds |
| --- | --- | --- |
| Publisher | `264 _1 $b` | The entry's number |
| Series | `490 0_ $a` | The entry's number |
| Tags | one `690 __ $a` for each tag, in the order chosen | The entry's number |
| Languages | one `041 __` field, with one `$a` for each language, in the order chosen | The language code |
| Source | the item's `acquisition_source` | The entry's number |

An entry's number is Koha's vendor number, written in decimal. A series is a Koha vendor of the type `Series`, and a tag a vendor of the type `Tag`, as publishers and sources are (brief 026, decision 1).

**Koha calls,** each with the deadline of brief 001:

- `searchSeries`, `addSeries`, `searchTags`, and `addTag`: as the publisher operations of brief 026, with the type `Series` or `Tag`.
- `addTitle`, `updateTitle`, `addCopy`, and `updateCopy`: one read, `GET /acquisitions/vendors` with `q` for the given numbers (read), which checks rule 3, then the write of briefs 013, 014, and 026.
- `getTitle`: one more read of the same kind for the numbers that the title and its copies hold, which gives their names.
- `searchTitles`: for each filled box among Publisher, Series, Tag, and Copy source, one search of its list for the names that contain every word (read), at most 100 entries in name order, then the search of brief 025 with `-in` on those numbers in `publisher`, `series_title`, or the copy's `acquisition_source`. Tag uses one `-regexp` condition on Koha's column `collection_title`, `(^| [|] )(n1|n2|…)( [|] |$)` with the entries' numbers, as decision 4 explains. A box that matches no entry gives no titles, without the title search. When more than 100 entries match a box, only the first 100 by name are used (decision 7).

**Rules the backend enforces** (each has a test):

1. When `noIsbn` is `false`, the ISBN is required and follows brief 013, rule 3. When `noIsbn` is `true`, no ISBN is written, whatever `isbn` holds, and `updateTitle` removes `020 $a`.
2. `languageIds` holds 1 to 10 codes, each one of the three languages of brief 050, rule 1, or, for `updateTitle`, one that the title holds now (brief 014, rule 2), with no code twice. A missing value, `null`, an empty array, or a code that breaks this is refused with `titles.invalid_language`.
3. `publisherId`, `seriesId`, and each of `tagIds` must be the number of an entry of its own list, or, for `updateTitle`, the value that the title holds now in that place. `sourceId` follows the same rule for the copy. `tagIds` holds 0 to 20 values with no value twice. `null`, a missing value, and an empty string mean none.
4. `updateTitle` writes the places of the table above as brief 014, rule 3, says for single places, with two differences: every `690` field is replaced by the tags, in order, and the `$a` subfields of the first `041` field are replaced by the languages, in order. Other fields and subfields are kept.
5. `getTitle` gives a `ListValue` with `inList` `true` when the held value is the number of an entry of the place's own list, and with `inList` `false` otherwise, such as for a name saved before this brief.
6. Each write is sent once and never retried (`EX-010`).
7. When `noAuthor` is `false`, the author is required, with 1 to 255 characters after trimming: an empty one gives `titles.author_required`, and a longer one gives `titles.invalid_author` as before. When `noAuthor` is `true`, no author is written, whatever `author` holds, and `updateTitle` removes `100 $a`. A request without `noAuthor` is refused with `invalid_request` before any field is checked, as one without `noIsbn` is.

**Test Koha checks (`TS-013`),** each deleting what it creates: a title added with a publisher, a series, two tags, two languages, and `noIsbn` `true` is read back with the same entries, names, and order, and without `020`; a copy added with a source is read back with its name; an advanced search by a tag's name finds the title once `collection_title` is mapped (decision 4), and the check says "not proven" while it is not. For rule 7, `updateTitle` with `noAuthor` `true` removes the author of a title, and the title is read back without one.

## 4. Decisions

tundx decided on 2026-12-13, by decision cards and in the thread: the ISBN is required, with a tick box for a book without one, also for older titles; a title has a series and tags; Language is repeatable; staff choose an existing publisher, source, series, or tag or add a new one directly in the field, and change the list on its own page; a rename shows on every title at once, and an entry that titles use cannot be removed (brief 033).

tundx asked on 2026-12-25 that the author and the language be compulsory. By a decision card on the same day, tundx chose the tick box of decision 8. The agent decided decisions 9 and 10.

Evidence marked "test Koha" is from Koha 26.11 on 2026-12-13. Source references are to Koha `v26.11.00`.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. A title and a copy hold the entry's number. | Holding the name, as brief 026, decision 2, decided. | tundx chose that a rename changes every title at once. With the number, a rename is one write to the list, and the name exists in one place only. Koha's own screens therefore show the number. The data migration must write the numbers of the entries that it creates. Titles and copies saved under brief 026 hold names. They show as "(not in the list)", and the boxes, a rename, and the use check of brief 033 do not find them. Brief 026 is not transferred, so only test data holds such names. |
| 2. Series and tags are Koha vendors of the types `Series` and `Tag`. | Koha's authorised values, or Koha's authority records. | Koha's REST API can only read authorised values (`GET` only in Koha's contract). Authority records would need Koha's search index to find the titles that use one. Vendors already serve brief 026. |
| 3. Series is `490 $a`, and a title has at most one series. | Several series. | Koha's default framework maps `490 $a` to `biblio.seriestitle`, which Koha's API returns and filters as `series_title`. Test Koha: `q` with `series_title` and `-in` found a title whose `490 $a` held a number, and `publisher` did the same for `264 $b`. The old system also gave a title one series. A number within the series, such as volume 3, is left out. |
| 4. Tags are `690 $a` (a local subject), and the maintainer maps `690 $a` to `biblioitems.collectiontitle` in Koha's MARC mapping (`koha-config.md`). | No mapping. | Koha's API cannot filter a title by its MARC record (test Koha: `q` on the record gave 500), and no column holds `690`. With the mapping, Koha joins the tags of a title with " \| " in `collection_title` (`C4/Biblio.pm`, `TransformMarcToKoha`), so the backend finds a tag by its number with one `-regexp` condition, which Koha's API allows (`Koha/REST/Plugin/Query.pm`). One `-like` condition for each pattern would make the address too long once about 30 tags match (test Koha: 414 at 32 tags). This is not proven on a Koha until the maintainer makes the mapping. Brief 033 needs it to refuse removing a tag in use. |
| 5. The languages stay in one `041` field. | One `041` field for each language. | MARC 21 repeats `$a` for several languages of one work. Brief 013 already writes `041 __ $a`. |
| 6. Without an ISBN, nothing is written. | Writing a mark into the record. | A title without `020 $a` is a title without an ISBN, so the tick box shows the record's state and needs no field of its own. |
| 7. A box uses at most 100 matching entries. | All of them. | Each number lengthens the address of Koha's list of titles, which the test Koha refuses above about 8 KB (414). With `-in`, and with one `-regexp` for tags, 100 numbers fit. Staff type more words when a word matches more than 100 entries, which a small library's lists rarely reach. |
| 8. A tick box says that a title has no author. | Staff typing a stand-in, such as "Unknown" or the publisher's name. | Magazines, journals, and some old books have no author. A stand-in would be saved in Koha as if it were an author, and searches would find it. The box works as the ISBN's does, and no mark is written (decision 6). Consequence: an older title whose author was never typed also opens with the box ticked, because its record does not say which of the two it is. |
| 9. An older title needs a language when staff next save it. | Accepting an older title without a language. | Staff can always tell a book's language, so the edit is the moment to complete the title, and no tick box is needed. Nothing is refused until staff open Edit title, so the data migration and every existing title keep working. Adding or editing a copy does not need the title's language. |
| 10. The list keeps its three languages, without an "Other". | A fourth choice for a book in another language. | tundx decided on 2026-12-21 that the list holds only Chinese, English, and Malay (brief 050). Consequence: a book in another language, which staff could save without a language until now, can be saved only under one of the three. A fourth language later needs a small brief, as brief 050, decision 1, says. |

**Not included:** a number within a series; tags on a copy; ISBN lookup; checking that an ISBN is unique; renaming and removing entries (brief 033).

## 5. Failure and retry

- **Adding an entry from a box receives no usable response.** Koha may hold the entry. The box shows the failure, and choosing "Add" again either adds it or gives "{name} is already in the list.", so staff cannot create a duplicate by repeating it.
- **A title or copy save fails.** It fails as briefs 013, 014, 019, and 026 describe. The new values add one read before the write.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
