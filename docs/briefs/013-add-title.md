- **Access:** Level 1
- **Last Updated:** 2026-12-24

# 013 — Add a title and its copies

- **Status:** built
- **Size:** risky. One save writes to Koha in several steps: the title, then each copy, then the cover photo. The save can stop after any step, so this brief states what staff see and do when it does.
- **Changes data in Koha:** yes
- **Related:** brief 012 (cover photos), which needs the title's page that this brief creates. Brief 014 will edit a title and edit or remove a copy. Brief 010, "Find a book", will add the search for titles.

## 1. Goal

Staff add a new title, with or without copies, and add copies to an existing title, so that the copies can be lent without anyone opening Koha.

A **title** is one edition of a book or other work; Koha calls it a bibliographic record. A **copy** is one physical copy of a title, with its own barcode label; Koha calls it an item.

## 2. What staff do and see

1. The sidebar gets a new group, "Catalogue", between "Circulation" and "Settings", with the entry "Add title". It opens `/titles/new`.
2. **The add title page** shows a form with these fields: Title (required), Material type (required, a list), ISBN, Class mark, Author, Publisher, Subject, Language (a list), Binding (a list), and Cover photo (optional). Below them, the section "Copies" holds one row with Barcode and Shelf mark. The button "Add another copy" adds a row and puts the keyboard focus on its Barcode. Each row has a "Remove" button.
3. Below the form, the list "Recently added titles" shows the 10 titles that Koha added last, newest first, with Title, Author, and ISBN, and no cover thumbnail. Each title links to its page. Until brief 010 exists, this list is the only way to reach an older title's page. If the list cannot be loaded, it shows the failure with a "Try again" button, and the form still works.
4. If Koha holds no material types, the page shows "No material types are set up in Koha. Ask the maintainer." in place of the form. If the material types or the languages cannot be loaded, the page shows the failure with a "Try again" button.
5. **"Add title"** runs the form checks of brief 005 against the rules of part 3. A copy row whose Barcode and Shelf mark are both empty is ignored, so a title can be added without copies. While Minioasis saves, the button shows "Saving…" and ignores further presses.
6. **The save.** The browser sends the title. When Koha has saved it, the browser sends each copy, one after another, and then the cover photo, as brief 012, part 2, steps 2 to 4, describe. A copy that fails does not stop the copies after it or the photo.
7. **Everything was saved.** The title's page opens with the panel "Title added".
8. **The title was saved, but a copy or the photo was not.** The title's page opens with the panel "The title was saved, but some parts were not." The panel lists each copy that was not saved, with its barcode and the reason, such as "Barcode already in use", and ends with "Add them again below." If the photo was not saved, the panel says "The photo was not saved. Add it again here." The title is never sent twice.
9. **The title was not saved.** The form shows the failure as brief 003, part 2, steps 5 and 9, describe, and keeps what staff typed. After a server failure (500, 502, or 503) or no usable response, the failure is followed by "The title may have been added. Look for it in Recently added titles. If it is not there, choose Add title again." and the list reloads.
10. **The title's page,** at `/titles/{id}`, shows the title's fields and its cover, with add, replace, and remove, as brief 012, part 2, steps 1 to 6, describe. The section "Copies" lists each copy with Barcode and Shelf mark. Below the list, the form "Add a copy" has Barcode, Shelf mark, and the button "Add copy". After a copy is added, the list reloads, the form empties, and Barcode keeps the focus. A failure is shown under the form, which keeps what staff typed. After a server failure or no usable response, the list reloads, and the failure is followed by "The copy may have been added. If it is not in the list, choose Add copy again."
11. A title that Koha does not have shows "Title not found". Every other failure to load the page is shown as brief 003, part 2, step 9, describes, with a "Try again" button.

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| GET | `/api/v1/material-types` | 200 | `listMaterialTypes` |
| GET | `/api/v1/languages` | 200 | `listLanguages` |
| POST | `/api/v1/titles` | 201, the new title's id | `addTitle` |
| GET | `/api/v1/titles/recent` | 200 | `listRecentTitles` |
| GET | `/api/v1/titles/{id}` | 200, the title and its copies | `getTitle` |
| POST | `/api/v1/titles/{id}/copies` | 201, the new copy | `addCopy` |

`{id}` is the title's Koha number, which also names its cover (brief 012). `contracts/minioasis.openapi.json` defines the fields. Each list returns a code and a description per entry.

| Situation | Status | Code | Title | Detail |
| --- | --- | --- | --- | --- |
| The body is not a JSON object, or a property has the wrong JSON type. | 400 | `invalid_request` | Invalid request | The request is not in the form that Minioasis expects. |
| Rule 2, title | 400 | `titles.invalid_title` | Invalid title | The title must have from 1 to 255 characters. |
| Rule 5, material type | 400 | `titles.invalid_material_type` | Invalid material type | Choose a material type from the list. |
| Rule 3 | 400 | `titles.invalid_isbn` | Invalid ISBN | The ISBN is not valid. Check each digit against the book. |
| Rule 4 | 400 | `titles.invalid_class_mark` | Invalid class mark | The class mark must be three digits, optionally followed by a point and up to 8 digits. |
| Rule 2, author | 400 | `titles.invalid_author` | Invalid author | The author must have at most 255 characters. |
| Rule 2, publisher | 400 | `titles.invalid_publisher` | Invalid publisher | The publisher must have at most 255 characters. |
| Rule 2, subject | 400 | `titles.invalid_subject` | Invalid subject | The subject must have at most 255 characters. |
| Rule 5, language | 400 | `titles.invalid_language` | Invalid language | Choose a language from the list. |
| Rule 5, binding | 400 | `titles.invalid_binding` | Invalid binding | Choose a binding from the list. |
| Rule 6, barcode | 400 | `titles.invalid_barcode` | Invalid barcode | The barcode must have from 1 to 32 characters. |
| Rule 6, shelf mark | 400 | `titles.invalid_shelf_mark` | Invalid shelf mark | The shelf mark must have at most 255 characters. |
| Rule 1 | 400 | `titles.invalid_identifier` | Invalid title identifier | The title identifier must be a valid positive identifier. |
| Koha has no title `{id}`. | 404 | `titles.not_found` | Title not found | No title was found with identifier {id}. |
| Another copy has the barcode. | 409 | `titles.barcode_in_use` | Barcode already in use | Another copy already has the barcode {barcode}. |
| Koha fails, times out, or cannot be reached. | As brief 001 defines | Masked | | |

The form checks of step 5 show these details under their fields, and "This field is required." for an empty Title, Material type, or copy Barcode. Only the ISBN field says more exactly what is wrong. It shows the first of these messages that applies:

| The ISBN, without spaces and hyphens | Message under the field |
| --- | --- |
| Fails rule 3, check 1 | "The ISBN must have 13 digits, or 10 characters of which the last may be X." |
| Fails rule 3, check 2 | "This is not a book's ISBN. An ISBN of 13 digits starts with 978 or 979, but not with 9790." |
| Fails rule 3, check 3 or 5 | "The ISBN is not valid. Check each digit against the book." |
| Fails rule 3, check 4 | "No country or language has the prefix of this ISBN. Check each digit against the book." |

**Koha calls,** each with the deadline of brief 001. Every list call sends `_per_page=-1`, because Koha otherwise returns only 20 entries (test Koha). "The two lists" are `GET /item_types` and `GET /authorised_value_categories/LANG/authorised_values`.

- `listMaterialTypes` and `listLanguages`: one list each (read).
- `addTitle`: the two lists (read), then `POST /biblios` (write) with the content type `application/marc-in-json`, the header `x-confirm-not-duplicate: 1`, and the record of rule 7.
- `listRecentTitles`: `GET /biblios?_order_by=-biblio_id&_per_page=10` with `Accept: application/json` (read). Without that header, test Koha answered 406.
- `getTitle`: `GET /biblios/{id}` with `Accept: application/marc-in-json`, `GET /biblios/{id}/items`, and the two lists, for the descriptions (all read).
- `addCopy`: `POST /biblios/{id}/items` (write) with `external_id` (the barcode), `callnumber` (the shelf mark, or `null`), and `home_library_id` and `holding_library_id` set to `MINIOASIS_KOHA_LIBRARY_ID`.

The generated Koha client cannot make the two MARC-in-JSON calls, because Koha's contract gives `addBiblio` no request body and `getBiblio` no response schema. `Minioasis.Koha` makes them through the same `HttpClient` and handlers as the generated clients (brief 001), with the paths of those two operations (`EX-001`). The other calls come from a focused contract (`EX-002`).

No patron data is involved. Logs may contain a title's id and a barcode.

**Rules the backend enforces** (each has a test):

1. `{id}` follows the rule of `getItem` (brief 001). Otherwise the backend returns 400 without calling Koha.
2. The backend trims white space, as brief 003, part 3, defines it, from every text field. Title must then have 1 to 255 characters. Author, publisher, and subject are optional, with at most 255 characters each. An empty optional field is not sent to Koha.
3. Brief 032, rule 1, says when an ISBN is required. The backend removes spaces and hyphens, turns a final `x` into `X`, and stores what remains if it passes all five checks (decided on 2026-12-24):
   1. It is 13 ASCII digits, or 9 ASCII digits followed by an ASCII digit or `X`.
   2. If it has 13 digits, it starts with `978` or `979`, but not with `9790`, which belongs to printed music. The barcode of a magazine, which starts with `977`, is therefore refused.
   3. Its check digit is correct. For 13 digits, multiply the digits by 1, 3, 1, 3, and so on, from the left; the sum must be divisible by 10. For 10 characters, multiply them by 10, 9, 8, and so on down to 1, from the left, where `X` counts as 10; the sum must be divisible by 11.
   4. Its country or language prefix has been issued. For 10 characters, that prefix is at the start; for 13 digits, it follows `978` or `979`. An ISBN of 10 characters uses the prefixes of `978`. The issued prefixes, from the list of the International ISBN Agency of 2026-12-24, are:
      - after `978`: 0 to 5, 7, 65, 66, 80 to 94, 600 to 609, 611 to 635, 950 to 989, 9905 to 9989, 69990, 99901 to 99906, and 99908 to 99998;
      - after `979`: 8 and 10 to 13.
   5. It is not `0000000000` or its 13-digit form `9780000000002`. Both pass check 3 but are only placeholders. Another repeated digit is not refused for that reason: `7777777777` starts with the prefix of China and is accepted.
4. Class mark is optional. When given, it is three ASCII digits, optionally followed by a point and 1 to 8 ASCII digits, such as `857` or `851.486`. This is the syntax of the New Classification Scheme for Chinese Libraries. The backend does not check that the class exists.
5. Material type is required and must be a code in `GET /item_types`. The backend checks this, because test Koha accepted a copy with the unknown item type `NOPE`. Language is optional and must be a code in Koha's category `LANG`. Binding is optional and is one of `paperback`, `hardcover`, `thread-bound`, and `spiral`.
6. A barcode has 1 to 32 characters after trimming. A shelf mark is optional, with at most 255 characters. The backend leaves the letter case of a barcode to Koha, as brief 008 does.
7. `addTitle` sends a MARC 21 record with the leader `00000nam a22000007a 4500` and only these fields, each present only when it has a value: `020 __ $a` ISBN and `$q` binding, in one field; `041 __ $a` language; `084 __ $a` class mark and `$2 ncsclt`; `100 1_ $a` author; `245 10 $a` title; `264 _1 $b` publisher; `653 __ $a` subject; `942 __ $c` material type. A test asserts the exact record.
8. `getTitle` reads each field from the first occurrence of the place where rule 7 writes it, and returns `null` where the record has no value. A record catalogued elsewhere, for example with the publisher in `260 $b`, therefore shows no value for that field. It returns the copies in the order of their Koha number, oldest first.
9. `addTitle` and `addCopy` each send their write once and never retry it (`EX-010`).
10. Koha's responses to the writes are translated as follows. `POST /biblios`: 200 with a positive `id` gives 201. `POST /biblios/{id}/items`: 201 gives 201, 409 gives 409 `titles.barcode_in_use`, and 404 gives 404 `titles.not_found`. For both, no token, 401, or 403 gives 500; 429, 5xx, a connection failure, a cut-off response, or a timeout gives 503; anything else gives 502. The reads are translated as in brief 001, and 404 from `GET /biblios/{id}` gives 404 `titles.not_found`.

**Test Koha checks (`TS-013`),** each deleting the titles and copies it creates:

- After `addTitle` with every field, `getTitle` returns every field unchanged, Chinese characters included.
- `addCopy` with a barcode that another copy has returns 409, and Koha holds no second copy.
- A copy sent without an item type takes the title's material type.
- `addCopy` for a title that does not exist returns 404.
- A copy added by `addCopy` can be lent to a member that the check creates (`POST /checkouts`).

## 4. Decisions

tundx decided on 2026-12-09: the fields of part 2, step 2, with a barcode and a shelf mark for each copy; pre-printed barcode labels; material types from Koha's item types; languages from a list kept in Koha; a fixed list of four bindings; no lookup by ISBN; and editing and removing in brief 014, because one brief would be twice the size limit.

Evidence marked "test Koha" is from Koha 26.11 on 2026-12-09. Source references are to Koha `v26.11.00`.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| The languages are Koha's authorised value category `LANG`. The maintainer deletes the languages that the library does not need (`koha-config.md`, section 7). | A new category. | Koha ships `LANG` with the MARC language codes, which `041 $a` requires; test Koha holds 487 of them, including `chi`, `eng`, and `may`. Until the maintainer deletes about 480 of them by hand, staff see all 487. |
| The browser sends the title, each copy, and the photo through separate routes. | One route that saves everything. | Koha saves the title and each copy separately, so a save can stop half-way in either design. With separate routes, the title's page repairs a partial save with the same routes. |
| A copy is sent without an item type. | Reading the title first. | Test Koha: a copy sent without `item_type_id` received the title's `942 $c`. This saves one call per copy. |
| Every copy belongs to `MINIOASIS_KOHA_LIBRARY_ID`, the library of every new member (brief 003). | A new setting or a choice on the form. | Test Koha accepted a copy without a library, which nobody could lend, so the backend always sends it. |
| The backend sends `x-confirm-not-duplicate: 1`, so a second title with the same details is saved. | Letting Koha refuse duplicates. | Koha's duplicate check depends on its search index and matching rules (`C4::Search::FindDuplicateWithMatchingRules`). Test Koha saved the same record three times. The header makes every Koha behave alike. |
| The fields are written as rule 7 states and read back as MARC-in-JSON. | Koha's JSON form of a title. | Test Koha stored and returned every field of rule 7, Chinese included, but its JSON form omits the class mark, subject, language, and binding. `ncsclt` is the scheme's code in the Library of Congress list of classification scheme source codes. Brief 014 will edit the same fields. |
| The add page lists the 10 most recently added titles. | No list. | After a lost response, staff must see whether the title was saved, and "Find a book" does not exist yet. |
| The backend refuses an ISBN with a wrong check digit (tundx asked on 2026-12-24 for a comprehensive check of the ISBN and the ISSN). | Accepting it, as Minioasis did before, or only warning staff. | The check digit exists to find typing mistakes: it finds every single wrong digit, and most swaps of two neighbouring digits. A wrong ISBN makes the title hard to find. Consequence: for a book that is printed with a wrong ISBN, staff tick "This book has no ISBN" (brief 032), and the printed number is not recorded. |
| The backend checks the country or language prefix against the issued prefixes, and holds them as the fixed ranges of rule 3 (tundx asked on 2026-12-24 for a reasonably exhaustive check). | Checking only `978` and `979`. | The check digit misses about one in nine mistakes with two wrong digits, and the prefix finds some of these. The form repeats the check, as it repeats the others. Consequence: when the agency issues a new prefix, Minioasis refuses its ISBNs until the ranges in the code are extended, and staff tick "This book has no ISBN" until then. The list also refuses 39 of the 268,700 ISBNs with a correct check digit that a public catalogue holds for a sample of titles in Chinese, for example those that start with 99900. |
| The backend does not check that the number range of the publisher has been issued. | Checking it against the same list. | The agency issues publisher ranges in each of the 287 prefixes and extends them as they fill up, so an outdated copy would refuse the ISBNs of new books from countries whose books the library already holds. |
| The title's page completes brief 012, part 2, steps 1 to 6. | Waiting for "Find a book". | Brief 012 set those steps aside only because no title's page existed. Its routes are built. |

**Not included:** editing or removing a title or a copy (brief 014); searching titles (brief 010); copy status or loans on the title's page; year, price, and other fields; checking a barcode before the title is saved. No new package and no new setting.

## 5. Failure and retry

- **The title is refused or not sent.** Nothing is written, and staff save again.
- **The response to the title is lost.** Koha may hold the title, so staff look in "Recently added titles" before they save again. Until brief 014 lets staff remove a title, the maintainer removes a duplicate in Koha.
- **A copy or the photo fails after the title is saved,** or the browser closes during the save. The title stays with the copies that were saved, and staff add the rest on the title's page. A copy is never saved twice, because Koha refuses a barcode that it already holds.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
