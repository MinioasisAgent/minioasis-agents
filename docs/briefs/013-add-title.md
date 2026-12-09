- **Access:** Level 1
- **Last Updated:** 2026-12-09

# 013 — Add a title and its copies

- **Status:** draft
- **Size:** risky. One save writes to Koha in several steps: the title, then each copy, then the cover photo. The save can stop after any step, so this brief states what staff see and do when it does.
- **Changes data in Koha:** yes
- **Related:** brief 012 (cover photos), which needs the title's page that this brief creates. Brief 014 will edit a title and edit or remove a copy. Brief 010, "Find a book", will add the search for titles.

## 1. Goal

Staff add a new title, with or without copies, and add copies to an existing title, so that the copies can be lent without anyone opening Koha.

A **title** is one edition of a book or other work; Koha calls it a bibliographic record. A **copy** is one physical copy of a title, with its own barcode label; Koha calls it an item.

## 2. What staff do and see

1. The sidebar gets a new group, "Catalogue", between "Circulation" and "Settings", with the entry "Add title". It opens `/titles/new`.
2. **The add title page** shows a form with these fields: Title (required), Material type (required, a list), ISBN, Class mark, Author, Publisher, Subject, Language (a list), Binding (a list), and Cover photo (optional). Below them, the section "Copies" holds one row with Barcode and Shelf mark. The button "Add another copy" adds a row and puts the keyboard focus on its Barcode. Each row has a "Remove" button.
3. Below the form, the list "Recently added titles" shows the 10 titles that Koha added last, newest first, with Title, Author, and ISBN. Each title links to its page. If the list cannot be loaded, it shows the failure with a "Try again" button, and the form still works.
4. If Koha holds no material types, the page shows "No material types are set up in Koha. Ask the maintainer." in place of the form. If the material types or the languages cannot be loaded, the page shows the failure with a "Try again" button.
5. **"Add title"** runs the form checks of brief 005 against the rules of part 3. A copy row whose Barcode and Shelf mark are both empty is ignored, so a title can be added without copies. While Minioasis saves, the button shows "Saving…" and ignores further presses.
6. **The save.** The browser sends the title. When Koha has saved it, the browser sends each copy, one after another, and then the cover photo, as brief 012, part 2, steps 2 to 4, describe.
7. **Everything was saved.** The title's page opens with the panel "Title added".
8. **The title was saved, but a copy or the photo was not.** The title's page opens with the panel "The title was saved, but some parts were not." The panel lists each copy that was not saved, with its barcode and the reason, such as "Barcode already in use", and ends with "Add them again below." If the photo was not saved, the panel says "The photo was not saved. Add it again here." The title is never sent twice.
9. **The title was not saved.** The form shows the failure as brief 003, part 2, steps 5 and 9, describe, and keeps what staff typed. After a lost response, the failure is followed by "The title may have been added. Look for it in Recently added titles. If it is not there, choose Add title again." and the list reloads.
10. **The title's page,** at `/titles/{id}`, shows the title's fields and its cover, with add, replace, and remove, as brief 012, part 2, steps 1 to 6, describe. The section "Copies" lists each copy with Barcode and Shelf mark. Below the list, the form "Add a copy" has Barcode, Shelf mark, and the button "Add copy". After a copy is added, the list reloads, the form empties, and Barcode keeps the focus. A failure is shown under the form, which keeps what staff typed. After a lost response, the list reloads, and the failure is followed by "The copy may have been added. If it is not in the list, choose Add copy again."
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

| Situation | Status | Code |
| --- | --- | --- |
| The body is not a JSON object, or a field has the wrong JSON type. | 400 | `titles.invalid_request` |
| A title field breaks rules 2 to 5. | 400 | `titles.invalid_title`, `titles.invalid_material_type`, `titles.invalid_isbn`, `titles.invalid_class_mark`, `titles.invalid_author`, `titles.invalid_publisher`, `titles.invalid_subject`, `titles.invalid_language`, `titles.invalid_binding` |
| A copy breaks rule 6. | 400 | `titles.invalid_barcode`, `titles.invalid_shelf_mark` |
| `{id}` breaks rule 1. | 400 | `titles.invalid_identifier` |
| Koha has no title `{id}`. | 404 | `titles.not_found` ("Title not found") |
| Another copy already has the barcode. | 409 | `titles.barcode_in_use` ("Barcode already in use") |
| Koha fails, times out, or cannot be reached. | As brief 001 defines | Masked, with the trace identifier |

Each 400 code has a title and detail that name the field and its rule, in the style of brief 003, such as "Invalid class mark" and "The class mark must be three digits, optionally followed by a point and up to 8 digits."

**Koha calls,** each with the deadline of brief 001. "The two lists" are `GET /item_types` and `GET /authorised_value_categories/LANG/authorised_values?_per_page=-1`.

- `listMaterialTypes` and `listLanguages`: one list each (read).
- `addTitle`: the two lists (read), then `POST /biblios` (write) with the content type `application/marc-in-json`, the header `x-confirm-not-duplicate: 1`, and the record of rule 7.
- `listRecentTitles`: `GET /biblios?_order_by=-biblio_id&_per_page=10` (read).
- `getTitle`: `GET /biblios/{id}` with `Accept: application/marc-in-json`, `GET /biblios/{id}/items`, and the two lists, for the descriptions (all read).
- `addCopy`: `POST /biblios/{id}/items` (write) with `external_id` (the barcode), `callnumber` (the shelf mark, or `null`), and `home_library_id` and `holding_library_id` set to `MINIOASIS_KOHA_LIBRARY_ID`.

No patron data is involved. Logs may contain a title's id and a barcode.

**Rules the backend enforces** (each has a test):

1. `{id}` follows the rule of `getItem` (brief 001). Otherwise the backend returns 400 without calling Koha.
2. The backend trims white space, as brief 003, part 3, defines it, from every text field. Title must then have 1 to 255 characters. Author, publisher, and subject are optional, with at most 255 characters each. An empty optional field is not sent to Koha.
3. ISBN is optional. The backend removes spaces and hyphens, and stores what remains: 13 digits, or 9 digits followed by a digit or `X` (an `x` becomes `X`). The backend does not test the check digit, because some printed ISBNs are wrong and staff must still enter them.
4. Class mark is optional. When given, it is three ASCII digits, optionally followed by a point and 1 to 8 ASCII digits, such as `857` or `851.486`. This is the syntax of the New Classification Scheme for Chinese Libraries. The backend does not check that the class exists.
5. Material type is required and must be a code in `GET /item_types`. Language is optional and must be a code in Koha's category `LANG`. Binding is optional and is one of `paperback`, `hardcover`, `thread-bound`, and `spiral`.
6. A barcode has 1 to 32 characters after trimming. A shelf mark is optional, with at most 255 characters. The backend leaves the letter case of a barcode to Koha, as brief 008 does.
7. `addTitle` sends a MARC 21 record with the leader `00000nam a22000007a 4500` and only these fields, each present only when it has a value: `020 __ $a` ISBN and `$q` binding, in one field; `041 __ $a` language; `084 __ $a` class mark and `$2 ncsclt`; `100 1_ $a` author; `245 10 $a` title; `264 _1 $b` publisher; `653 __ $a` subject; `942 __ $c` material type. A test asserts the exact record.
8. `getTitle` reads each field from the place where rule 7 writes it, and returns `null` where the record has no value. It returns the copies in the order of their Koha number, oldest first.
9. `addTitle` and `addCopy` each send their write once and never retry it (`EX-010`).
10. Koha's responses to the writes are translated as follows. `POST /biblios`: 200 with a positive `id` gives 201. `POST /biblios/{id}/items`: 201 gives 201, 409 gives 409 `titles.barcode_in_use`, and 404 gives 404 `titles.not_found`. For both, no token, 401, or 403 gives 500; 429, 5xx, a connection failure, a cut-off response, or a timeout gives 503; anything else gives 502. The reads are translated as in brief 001, and 404 from `GET /biblios/{id}` gives 404 `titles.not_found`.

**Test Koha checks (`TS-013`),** each deleting the titles and copies it creates:

- After `addTitle` with every field, `getTitle` returns every field unchanged, Chinese characters included.
- `addCopy` with a barcode that another copy has returns 409, and Koha holds no second copy.
- A copy sent without an item type takes the title's material type.
- `addCopy` for a title that does not exist returns 404.

## 4. Decisions

Evidence marked "test Koha" is from Koha 26.11 on 2026-12-09. Source references are to Koha `v26.11.00`.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| Editing and removing titles and copies are brief 014. | One brief. | tundx decided on 2026-12-09, because one brief would be twice the size limit. |
| The fields of part 2, step 2, and a barcode and a shelf mark for a copy. | Fewer fields; the old system's full form. | tundx decided on 2026-12-09. The class mark is checked for syntax only (rule 4). |
| Staff scan a pre-printed barcode label. | Koha numbering new copies. | tundx decided on 2026-12-09. Minioasis always sends a barcode, so Koha's `autoBarcode` never applies (`Koha/REST/V1/Biblios.pm`, `add_item`). |
| Staff choose the material type from Koha's item types. | One fixed type in a setting. | tundx decided on 2026-12-09. The backend checks the code, because test Koha accepted a copy with the unknown item type `NOPE`. |
| The languages are Koha's authorised value category `LANG`. The maintainer deletes the languages that the library does not need (`koha-config.md`, section 7). | A fixed list; a new category. | tundx decided on 2026-12-09 that the maintainer keeps the list in Koha. Koha ships `LANG` with the MARC language codes, which `041 $a` requires; test Koha holds 487 of them, including `chi`, `eng`, and `may`. |
| Binding is a fixed list of four. No lookup by ISBN. | Free text; filling the form from Google Books. | tundx decided both on 2026-12-09. |
| The browser sends the title, each copy, and the photo through separate routes. | One route that saves everything. | Koha saves the title and each copy separately, so a save can stop half-way in either design. With separate routes, the title's page repairs a partial save with the same routes. |
| A copy is sent without an item type. | Reading the title first. | Test Koha: a copy sent without `item_type_id` received the title's `942 $c`. This saves one call per copy. |
| Every copy belongs to `MINIOASIS_KOHA_LIBRARY_ID`, the library of every new member (brief 003). | A new setting or a choice on the form. | Test Koha accepted a copy without a library, which nobody could lend, so the backend always sends it. |
| The backend sends `x-confirm-not-duplicate: 1`, so a second title with the same details is saved. | Letting Koha refuse duplicates. | Koha's duplicate check depends on its search index and matching rules (`C4::Search::FindDuplicateWithMatchingRules`). Test Koha saved the same record three times. The header makes every Koha behave alike. |
| The fields are written as rule 7 states and read back as MARC-in-JSON. | Koha's JSON form of a title. | Test Koha stored and returned every field of rule 7, Chinese included, but its JSON form omits the class mark, subject, language, and binding. `ncsclt` is the MARC code of the scheme. Brief 014 will edit the same fields. |
| The add page lists the 10 most recently added titles. | No list. | After a lost response, staff must see whether the title was saved, and "Find a book" does not exist yet. |
| The title's page completes brief 012, part 2, steps 1 to 6. | Waiting for "Find a book". | Brief 012 set those steps aside only because no title's page existed. Its routes are built. |

**Not included:** editing or removing a title or a copy (brief 014); searching titles (brief 010); copy status or loans on the title's page; year, price, and other fields; checking a barcode before the title is saved. No new package and no new setting.

## 5. Failure and retry

- **The title is refused or not sent.** Nothing is written, and staff save again.
- **The response to the title is lost.** Koha may hold the title, so staff look in "Recently added titles" before they save again. Until brief 014 lets staff remove a title, the maintainer removes a duplicate in Koha.
- **A copy or the photo fails after the title is saved,** or the browser closes during the save. The title stays with the copies that were saved, and staff add the rest on the title's page. A copy is never saved twice, because Koha refuses a barcode that it already holds.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
