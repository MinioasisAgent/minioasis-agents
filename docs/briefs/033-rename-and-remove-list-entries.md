- **Access:** Level 1
- **Last Updated:** 2026-12-27

# 033 — Catalogue lists: series, tags, rename, and removal

- **Status:** built
- **Size:** normal. The feature writes to Koha, so it is not small. It is not risky, because a rename and a removal are each one Koha write that either records the change or records nothing.
- **Changes data in Koha:** yes
- **Changed on 2026-12-27:** staff confirm the removal of an entry by typing "confirm" (brief 014, part 2, step 7) (part 2, step 3).
- **Related:** It changes the page "Catalogue lists" of brief 026, and is built after brief 032, which makes titles and copies hold the entry's number.

## 1. Goal

Staff keep all four catalogue lists on one page: they rename an entry, and every title and copy shows the new name at once; they remove an entry that no title or copy uses.

## 2. What staff do and see

1. **The page "Catalogue lists"** (`/catalogue-lists`) shows four sections in two rows: "Publishers" and "Sources", then "Series" and "Tags". Series and Tags work as brief 026, steps 2 to 4, describe for Publishers, with "Total: 42 series" and "Total: 42 tags".
2. **Rename.** Each row gains the button "Rename" before "Remove". It turns the name into a field with "Save" and "Cancel", and Enter saves. "Save" is enabled when the name has 1 to 255 characters and differs from the old name (`FE-007`). After a save, the table reloads. A name that another entry of the list holds shows "{name} is already in the list." under the field. An entry that is gone shows "This entry was already removed." and the table reloads. After a server failure or no usable response, the failure is followed by "The name may have been changed. Look for it in the list." and the table reloads.
3. **Remove** asks "Remove {name} from the list?" with "Remove" and "Cancel", and staff confirm by typing as brief 014, part 2, step 7, says. An entry that a title or copy still uses is not removed, and the page shows "Titles or copies still use {name}. Change them first." under the table. Otherwise it works as brief 026, step 4, describes.

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| PUT | `/api/v1/publishers/{id}` | 200, the entry | `renamePublisher` (new) |
| PUT | `/api/v1/sources/{id}` | 200, the entry | `renameSource` (new) |
| PUT | `/api/v1/series/{id}` | 200, the entry | `renameSeries` (new) |
| PUT | `/api/v1/tags/{id}` | 200, the entry | `renameTag` (new) |
| DELETE | `/api/v1/series/{id}` | 204 | `deleteSeries` (new) |
| DELETE | `/api/v1/tags/{id}` | 204 | `deleteTag` (new) |

The rename operations receive `NewCatalogueEntry` and return `CatalogueEntry` (brief 026). `deletePublisher` and `deleteSource` keep their routes and gain rule 3.

| Situation | Status | Code | Title / detail |
| --- | --- | --- | --- |
| Rule 1 | 400 | `catalogue_lists.invalid_name` | As brief 026 |
| Rule 2 | 409 | `catalogue_lists.name_in_use` | As brief 026 |
| Rule 3 | 409 | `catalogue_lists.in_use` | "Entry in use" / "Titles or copies still use {name}. Change them first." (new) |
| The entry is gone, or `{id}` is invalid. | 404 or 400 | As brief 026 | As brief 026 |
| Koha fails, times out, or cannot be reached. | as brief 001 | masked | |

**Koha calls,** each with the deadline of brief 001:

- Rename: `GET /acquisitions/vendors/{id}` (read), which checks that the entry is of this list; `GET /acquisitions/vendors` with `q` for the type and the exact name (read); then `PUT /acquisitions/vendors/{id}` with `name` only (write).
- Remove: `GET /acquisitions/vendors/{id}` (read); the use check of rule 3 (read); then `DELETE /acquisitions/vendors/{id}` (write).
- The use check reads one record with `_per_page=1`: for a publisher, `GET /biblios` with `q` `{"publisher": number}`; for a series, the same with `series_title`; for a tag, the same with `collection_title` matching the `-regexp` of brief 032 with the one number (brief 032, decision 4); for a source, `GET /items` with `q` `{"acquisition_source": number}`.

No patron data is involved. Logs may contain an entry's number.

**Rules the backend enforces** (each has a test):

1. A new name has 1 to 255 characters after the backend trims white space as brief 003, part 3, defines it.
2. A new name that equals the name of another entry of the same list, without regard to letter case, is refused with 409, and nothing is written. A rename to the entry's own name in another letter case is allowed.
3. A removal is refused with 409 `catalogue_lists.in_use`, and nothing is deleted, when the use check finds a record.
4. Each write is sent once and never retried (`EX-010`).

**Test Koha checks (`TS-013`),** each deleting what it creates: a series renamed after a title used it gives the new name in `getTitle`; removing that series gives 409 until the title no longer uses it, and then 204; a source used by a copy gives 409. The same check for a tag runs once `collection_title` is mapped (brief 032, decision 4), and says "not proven" while it is not.

## 4. Decisions

tundx decided on 2026-12-13, by decision card: a rename shows on every title at once, and an entry that titles use cannot be removed. tundx asked in the thread for a page on which the lists are changed.

Evidence marked "test Koha" is from Koha 26.11 on 2026-12-13.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. A rename writes only the vendor's name. | Rewriting every title that uses the entry. | Since brief 032, titles and copies hold the entry's number, so one write renames the entry everywhere. Test Koha: `PUT /acquisitions/vendors/{id}` with `name` alone changed the name and kept the type. |
| 2. The use check reads before the delete. | Letting Koha refuse. | Koha deletes a vendor that a title names, because the title holds only text. With one member of staff, a title saved with the entry between the check and the delete is unlikely. If it happens, the title shows the number "(not in the list)", and staff choose another entry for it. |
| 3. The message does not count the titles. | "12 titles still use it." | Koha's list of titles sends no total (brief 010), so counting would read every matching title. Staff can find them with the advanced search of brief 032, step 8. |
| 4. Removing a publisher or source that is in use is now refused. | Brief 026, decision 2: titles and copies keep a removed name. | After brief 032 they hold the number, and a removed number has no name to show. The question of brief 026, step 4, changes to match. |

**Not included:** merging two entries; removing an entry from every title at once; a count of the titles that use an entry.

## 5. Failure and retry

- **A rename receives no usable response.** Koha may hold the new name. The table reloads and shows the name that Koha holds, and staff may rename again.
- **A removal receives no usable response.** The table reloads. Removing again gives "This entry was already removed." when the first removal succeeded.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
