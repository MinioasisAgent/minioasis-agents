- **Access:** Level 1
- **Last Updated:** 2026-12-25

# 026 — Catalogue lists, the source of a copy, and the cover photo layout

- **Status:** built
- **Size:** normal. The feature writes to Koha, so it is not small. It is not risky, because each write is one Koha call that either records the change or records nothing, and staff can repeat it.
- **Changes data in Koha:** yes
- **Related:** It changes briefs 013, 014, and 019: the Publisher field, the copy rows, and the layout of the cover photo. Brief 027 adds a copy's status and checkouts to the same copies table, and is built after this brief.

## 1. Goal

Staff choose a title's publisher and a copy's source from lists that they keep themselves in Minioasis, so that the same publisher is always spelled the same way and staff can see where each copy came from. A copy's **source** is where the library got it, such as a bookshop or a donor.

## 2. What staff do and see

1. **The page "Catalogue lists".** The sidebar group "Settings" gets the entry "Catalogue lists" below "Patron types". It opens `/catalogue-lists`, which shows two sections side by side: "Publishers" and "Sources".
2. **Each section** has a search field, labelled "Name", and below it a table with the columns #, Name, and a "Remove" button on each row. The table holds the entries whose name contains every word of the typed text, in alphabetical order, one page at a time as `FE-008` says, with the total, such as "Total: 42 publishers". Above the table, a text field and the button "Add" add an entry.
3. **Add.** "Add" is enabled when the new name has 1 to 255 characters (`FE-007`). After the entry is added, the field empties, keeps the focus, and the table reloads. A name that the list already holds shows "{name} is already in the list." under the field. After a server failure or no usable response, the failure is followed by "The name may have been added. Look for it in the list." and the table reloads.
4. **Remove.** "Remove" asks "Remove {name} from the list? Titles and copies that already use it keep it." with "Remove" and "Cancel". After a removal, the table reloads. An entry that is already gone gives "This entry was already removed." and the table reloads.
5. **Choosing from a list.** On Add title and Edit title, Publisher becomes a box that opens a list. The list shows the entries whose name contains every word that staff type, without regard to letter case, in alphabetical order. It first shows at most 50 entries. When staff scroll near its end, with the mouse or the arrow keys, it adds the next 50 below them, until every matching entry is shown (decision 7). While the next entries load, the list ends with "Loading…". Typing starts again with the first 50 matching entries. Staff must choose an entry; text that is not an entry is not kept. Clearing the box leaves the field empty. When the list has no entries, it says "No publishers yet. Add them in Catalogue lists." Source works the same way. When a search fails, the table or the list shows the failure as brief 003, part 2, step 9, describes, with a "Try again" button. When only the next entries of the box's list fail to load, the entries already shown stay, and the failure and "Try again" stand below them.
6. **A value that is not in the list.** On Edit title and on a copy's edit row, a publisher or source that the record holds but that is not in its list is shown as the choice "{name} (not in the list)", and is selected, as brief 014, step 1, shows for a material type. The page searches the list for the value, cut to 100 characters, and marks the value when no returned entry has that name, without regard to letter case.
7. **Copies on Add title.** The copies table of brief 019 gains the column "Source" between "Shelf mark" and "Status". A new row starts with the source of the row above it, because copies that are added together usually come from the same place. A row that holds only a source, with Barcode and Shelf mark both empty, is still ignored (brief 019, step 4).
8. **Copies on the title's page.** The copies table of brief 013, step 10, gains the column "Source" after "Shelf mark". The form "Add a copy" and a copy's edit row (brief 014, step 4) gain the Source box. After a copy is added, the form keeps the chosen source, so that staff can scan the next copy at once.
9. **The cover photo on Add title** stands in its own column at the left of the title's fields, as the portrait stands on Add patron (brief 018). The column shows the photo box of 180 × 240 pixels at the top, and the photo's buttons and messages under it. The title's fields fill the rest of the width. The copies section stays below, across the full width.

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| POST | `/api/v1/publishers/search` | 200 | `searchPublishers` (new) |
| POST | `/api/v1/publishers` | 201, the new entry | `addPublisher` (new) |
| DELETE | `/api/v1/publishers/{id}` | 204 | `deletePublisher` (new) |
| POST | `/api/v1/sources/search` | 200 | `searchSources` (new) |
| POST | `/api/v1/sources` | 201, the new entry | `addSource` (new) |
| DELETE | `/api/v1/sources/{id}` | 204 | `deleteSource` (new) |

The search operations receive `CatalogueListSearch`, with `text`, `page`, and `pageSize`, and return `CatalogueListPage`, with `total` and `entries`. The add operations receive `NewCatalogueEntry`, with `name`. An entry, `CatalogueEntry`, holds `id` (Koha's vendor number, as a decimal string) and `name`. `NewCopy` and `Copy` gain `source`, a string or `null`. `addTitle`, `updateTitle`, `addCopy`, and `updateCopy` keep their routes. The build commits these shapes to `contracts/minioasis.openapi.json` first, as brief 015, decision 6, describes.

| Situation | Status | Code | Title / detail |
| --- | --- | --- | --- |
| The body is not a JSON object, or a field is missing or has the wrong type. | 400 | `invalid_request` | "Invalid request" / "The request is not in the form that Minioasis expects." |
| Rule 1, search text | 400 | `catalogue_lists.invalid_search` | "Invalid search" / "Type at most 100 characters." |
| Rule 1, page | 400 | `catalogue_lists.invalid_page` | "Invalid page" / "The page must be at least 1, and the page size from 1 to 100." |
| Rule 2 | 400 | `catalogue_lists.invalid_name` | "Invalid name" / "The name must have from 1 to 255 characters." |
| Rule 3 | 409 | `catalogue_lists.name_in_use` | "Name already in the list" / "{name} is already in the list." |
| `{id}` is invalid. | 400 | `catalogue_lists.invalid_identifier` | "Invalid identifier" / "The identifier must be a valid positive identifier." |
| Rule 4 | 404 | `catalogue_lists.not_found` | "Entry not found" / "This entry was already removed." |
| Rule 5, publisher | 400 | `titles.invalid_publisher` | "Invalid publisher" / "Choose a publisher from the list." (new detail) |
| Rule 5, source | 400 | `titles.invalid_source` | "Invalid source" / "Choose a source from the list." (new) |
| Koha fails, times out, or cannot be reached. | as brief 001 | masked | |

**Koha calls,** each with the deadline of brief 001. A publisher is a Koha vendor whose `type` is `Publisher`, and a source is a Koha vendor whose `type` is `Source` (decision 1). "The list" below means the vendors of that type.

- Search: `GET /acquisitions/vendors` with `q` (the type, and `name` with `-like` for each word), `_page`, `_per_page`, and `_order_by=name` (read). The total is Koha's `X-Total-Count`.
- Add: `GET /acquisitions/vendors` with `q` for the type and the exact name (read), then `POST /acquisitions/vendors` with `name` and `type` only (write).
- Remove: `GET /acquisitions/vendors/{id}` (read), then `DELETE /acquisitions/vendors/{id}` (write).
- `addTitle` and `updateTitle`: in addition to brief 013 and 014, the exact-name read of the publisher list when a publisher is given.
- `addCopy`: the exact-name read of the source list when a source is given; the write also sends `acquisition_source`.
- `updateCopy`: `GET /items/{copyId}` (read) when a source is given, then the exact-name read of the source list when the source differs from the copy's; the write also sends `acquisition_source` (`null` for no source).
- `getTitle`: each copy's `source` is the item's `acquisition_source`.

No patron data is involved. Logs may contain an entry's id.

**Rules the backend enforces** (each has a test):

1. `text`, `page`, and `pageSize` follow brief 010, rules 1 and 2, with one difference: a word matches when the entry's name contains it, without regard to letter case.
2. A name has 1 to 255 characters after the backend trims white space as brief 003, part 3, defines it.
3. A name that equals the name of an entry of the same list, without regard to letter case, is refused with 409, and nothing is written. A publisher and a source may have the same name.
4. Remove returns 404 `catalogue_lists.not_found` when Koha has no vendor `{id}`, or when the vendor's `type` is not this list's type, and then deletes nothing. Koha's 404 on the delete gives the same answer.
5. A publisher or a source is optional. A missing value, `null`, and a value that is empty after trimming all mean none, as for a shelf mark. `updateCopy` without a source therefore clears the copy's source in Koha. When given, it is trimmed and must equal the name of an entry of its list, without regard to letter case. The backend then writes the entry's name as Koha holds it. One exception, as brief 014, rule 2, makes for a material type: `updateTitle` accepts the publisher, and `updateCopy` accepts the source, that the record holds now.
6. Removing an entry changes no title and no copy (decision 2).
7. Each write is sent once and never retried (`EX-010`). Koha's answers to the writes are translated as brief 013, rule 10, translates them.

**Test Koha checks (`TS-013`),** each deleting what it creates:

- Rules 1 and 3: two publishers and one source, then a search that finds one publisher only, a total that counts only publishers, and a second add with the same name in another letter case that gives 409.
- Rule 4: removing a publisher through the source routes gives 404, and the publisher remains.
- Rule 5: `addCopy` with a source, then `getTitle`, returns the source as the list spells it; `updateCopy` keeps a source that is no longer in the list, and `updateCopy` without a source clears it.

## 4. Decisions

tundx decided on 2026-12-11: Publisher and Source are chosen from scrollable lists that staff configure on a settings page; Koha must be the single source of truth; the lists are kept in Koha's vendor list; the source belongs to each copy; and the cover photo of Add title is laid out like the portrait of Add patron.

Evidence marked "test Koha" is from Koha 26.11 on 2026-12-11.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. Each entry is a Koha vendor, marked by its `type`. | Koha's authorised values, or a list stored by Minioasis. | Koha's REST API can only read authorised values, so staff could not edit those lists in Minioasis. A list in Minioasis would break the rule that Koha holds every library record. Test Koha: `POST`, `GET` with `q` on `type` and `name`, and `DELETE` of `/acquisitions/vendors` all worked, and `X-Total-Count` counted only the filtered vendors. The maintainer sees the entries in Koha under Acquisitions, Vendors. |
| 2. A title or copy stores the name, not the vendor's number. | Storing the vendor's number. | The publisher is text in MARC `264 $b` (brief 013, rule 7), and Koha describes the item's `acquisition_source` as text, "not really a vendor id". Removing an entry therefore changes no record. There is no rename: staff remove an entry and add the new name. |
| 3. The source is the item's `acquisition_source`. | A new field. | It is Koha's field for where a copy came from (MARC `952 $e`). The old system also kept the source on each copy. Test Koha: `POST /biblios/{id}/items` stored a source with Chinese characters, and `PUT` with `null` cleared it. |
| 4. The backend checks rules 3 and 5. | Leaving the lists to the browser. | Test Koha accepted two vendors with the same name and a name of 300 characters. The library's rules belong to the backend (`AR-001`). Two adds of the same name at the same moment can still create two entries, which is harmless with one member of staff; removing one of them fixes it. |
| 5. The lists are searched in Koha, one page at a time. | Loading a whole list into the browser. | A list has no fixed upper limit, so `FE-008` applies to the page of step 2. The box of step 5 uses the same search, so one route serves both. |
| 6. The box is the combobox of Base UI, which the frontend already uses. | A new package. | No new package is needed. |
| 7. The box loads further entries as staff scroll (tundx asked on 2026-12-25). | Stopping at 50 entries with "Type more to narrow the list.", as this brief said before. | Staff can browse a whole list without knowing a name. The box asks for page 2, 3, and so on of the existing search, so the API and the backend do not change. It still never loads a whole list at once, as `FE-008` requires. A box has no room for "Previous" and "Next", so scrolling takes their place. The tables of the page "Catalogue lists" keep their pages. |

**Not included:** renaming an entry; other fields of a vendor; the data migration's publishers, which the maintainer adds to the list when migrating; a source for a whole title; showing the source in the titles list.

## 5. Failure and retry

- **An add receives no usable response.** Koha may hold the entry. The table reloads, and a second add of the same name gives "{name} is already in the list.", so staff cannot create a duplicate by repeating it.
- **A removal receives no usable response.** The table reloads. Removing again gives "This entry was already removed." when the first removal succeeded.
- **A title or copy save fails.** It fails as briefs 013, 014, and 019 describe; the publisher and source add only one read before the write.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
