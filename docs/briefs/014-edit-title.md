- **Access:** Level 1
- **Last Updated:** 2026-12-27

# 014 — Edit a title, and edit or remove a copy

- **Status:** built
- **Size:** risky. Saving a title can write to Koha in several steps, because a new material type is also written to each copy, and removing a title deletes it from Koha for good.
- **Changes data in Koha:** yes
- **Changed on 2026-12-27:** removing a copy or a title, and the other actions that cannot be undone, ask staff to type "confirm" (part 2, steps 5 to 7; decisions).
- **Related:** brief 013 (the title's page, the title form, its fields, and its rules), which is built first.

## 1. Goal

Staff correct a title's details without touching its copies, correct or remove a single copy, and remove a title that has no copies, so that nobody opens Koha for these changes.

## 2. What staff do and see

1. **Edit a title.** The title's page (brief 013, step 10) has an "Edit" button. It opens `/titles/{id}/edit`, which shows the title fields of brief 013, step 2, filled in with the title's values, without Cover photo and without Copies. A language, binding, or material type that the title holds but that is not in its list is shown as an extra choice, "{code} (not in the list)", and is selected (rule 3). The button is "Save changes", and a "Cancel" link returns to the title's page. The page shows "Loading…" until the title and both lists have loaded, so that staff cannot save an empty form. A load failure and a missing title are shown as on the title's page (brief 013, step 11).
2. "Save changes" runs the form checks of brief 013, step 5. While Minioasis saves, the button shows "Saving…" and ignores further presses. On success, the title's page opens with the panel "Changes saved".
3. A refusal is shown as brief 003, part 2, steps 5 and 9, describe, and the form keeps what staff typed. After a server failure (500, 502, or 503) or no usable response, the failure is followed by "The changes may not have been saved. Choose Save changes again: saving the same values twice is safe."
4. **Edit a copy.** Each row of "Copies" on the title's page has "Edit" and "Remove" buttons. "Edit" turns the row into Barcode and Shelf mark fields with "Save" and "Cancel". An empty Barcode shows "Scan or type a barcode." After a save, the list reloads. A refusal, such as "Barcode already in use", is shown under the row, which keeps what staff typed. After a server failure or no usable response, the failure is followed by "The change may not have been saved. Choose Save again."
5. **Remove a copy.** "Remove" asks "Remove the copy with barcode {barcode}?" with "Remove" and "Cancel", and staff confirm by typing as step 7 says. After a removal, the list reloads and shows the panel "Copy removed". A refusal is shown above the list, for example "This copy is on loan. Return it first." After a server failure or no usable response, the list reloads, and the failure is followed by "The copy may have been removed. If it is still in the list, choose Remove again."
6. **Remove a title.** The title's page has a "Remove title" button. It asks "Remove this title from the catalogue? This cannot be undone." with "Remove" and "Cancel", and staff confirm by typing as step 7 says. After a removal, the add title page opens with the panel "Title removed". If the title still has copies, the page shows "Remove its copies first." After a server failure or no usable response, the failure is followed by "The title may have been removed. Reload the page to see."
7. **Confirm by typing** (tundx, 2026-12-27). Every action in the list below asks its question in a dialog that also holds a text field, with the line "Type confirm to continue." above it. The field is empty each time the dialog opens. The button that carries out the action stays disabled until the field holds the word "confirm"; capital letters and spaces before or after the word do not matter. Enter in the field presses that button once it is enabled. "Cancel" and the Escape key close the dialog and change nothing. No other warning comes before or after the dialog. The actions are: remove a copy (step 5), remove a title (step 6), remove a cover photo (brief 012, part 2, step 6), remove a patron's portrait (brief 018, part 2, step 6), remove an entry from a catalogue list (brief 033, step 3), waive a charge (brief 022, part 2, step 5), and cancel a reservation (brief 023, part 2, step 4). Every other question, such as Withdraw, Mark lost, Found, Put back, Pay, and Set aside, keeps its two buttons without a text field.

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| PUT | `/api/v1/titles/{id}` | 204 | `updateTitle` |
| DELETE | `/api/v1/titles/{id}` | 204 | `deleteTitle` |
| PUT | `/api/v1/titles/{id}/copies/{copyId}` | 204 | `updateCopy` |
| DELETE | `/api/v1/titles/{id}/copies/{copyId}` | 204 | `deleteCopy` |

`updateTitle` takes the body `NewTitle` of `addTitle`, and `updateCopy` takes `NewCopy` of `addCopy`. They return the error codes of those operations, with the same titles and details (brief 013, part 3). `copyId` is the copy's Koha item number and follows the rule of `{id}`. The new codes are:

| Situation | Status | Code | Title | Detail |
| --- | --- | --- | --- | --- |
| `copyId` is invalid. | 400 | `titles.invalid_copy_identifier` | Invalid copy identifier | The copy identifier must be a valid positive identifier. |
| The title has no copy `copyId`. | 404 | `titles.copy_not_found` | Copy not found | No copy was found with identifier {copyId}. |
| The title still has copies. | 409 | `titles.has_copies` | Title has copies | Remove its copies first. |
| The copy is on loan. | 409 | `titles.copy_on_loan` | Copy on loan | This copy is on loan. Return it first. |
| The copy is reserved or waiting for a reader. | 409 | `titles.copy_reserved` | Copy reserved | This copy is reserved for a reader. Ask the maintainer. |
| Koha refuses the removal for another reason. | 409 | `titles.copy_not_removed` | Copy not removed | Koha did not remove this copy. Ask the maintainer. |

**Koha calls,** each with the deadline of brief 001. "The two lists" are those of brief 013, part 3.

- `updateTitle`: the two lists (read); `GET /biblios/{id}` as MARC-in-JSON (read); `PUT /biblios/{id}` as MARC-in-JSON (write); then `GET /biblios/{id}/items?_per_page=-1` (read) and `PUT /biblios/{id}/items/{item_id}` with `{"item_type_id": <code>}` for each copy whose `item_type_id` differs (write).
- `updateCopy`: `PUT /biblios/{id}/items/{copyId}` with `external_id` and `callnumber` only (write).
- `deleteCopy`: `GET /items/{copyId}` (read), then `DELETE /items/{copyId}` (write).
- `deleteTitle`: `DELETE /biblios/{id}` (write), then the cover's `DELETE` in the storage (brief 012, rule 4).

The MARC-in-JSON calls are made as brief 013 describes. No patron data is involved.

**Rules the backend enforces** (each has a test):

1. `{id}` and `copyId` follow the rule of `getItem` (brief 001). Otherwise the backend returns 400 without calling Koha.
2. The bodies are validated exactly as in `addTitle` and `addCopy` (brief 013, rules 2 to 6), before any write, with two exceptions. First, `updateTitle` accepts a material type, language, or binding that is not in its list when it equals the value that the record holds now. Second, it accepts an ISBN that fails brief 013, rule 3, or an ISSN that fails brief 048, rule 1, when the text, after trimming, equals the value that the record holds now in the same place, also trimmed; it then writes the trimmed value, without removing its hyphens or changing it in another way (decided on 2026-12-24). A title from the data migration can therefore be saved without losing such a value. The form follows the same exceptions: it shows no message under an ISBN or ISSN that staff have not changed.
3. `updateTitle` changes only the places that brief 013, rule 7, names, in the record that Koha returned, and sends every other field and subfield back unchanged. For each place, it changes the first occurrence that brief 013, rule 8, reads. A value replaces the subfield, or adds it to the field when the subfield is missing. An empty value removes the subfield, and the field too when no subfield is left. A value for a missing field adds the field with the indicators of brief 013, rule 7. `084 $2 ncsclt` is written and removed together with `084 $a`. A test asserts the record that is sent for a record with unmanaged fields, such as `245 $b` and `500`.
4. After the title is saved, every copy whose `item_type_id` differs from the title's material type is set to it, one copy after another. A failure stops the remaining copies and is returned as brief 013, rule 10, translates it. Saving the same values again sets the copies that were missed.
5. `updateCopy` sends only `external_id` and `callnumber` (`null` for an empty shelf mark), so Koha keeps every other value of the copy. Koha's 409 gives 409 `titles.barcode_in_use`. Koha's 404 gives 404 `titles.copy_not_found`, because the copy is not one of the title's.
6. `deleteCopy` returns 404 `titles.copy_not_found` when `GET /items/{copyId}` returns 404 or a `biblio_id` other than `{id}`. Koha's 409 on the delete is translated by its `error_code`: `checked_out` gives `titles.copy_on_loan`; `found_hold`, `last_item_for_hold`, and `item_has_holds` give `titles.copy_reserved`; any other gives `titles.copy_not_removed`.
7. `deleteTitle` translates Koha's 409 to 409 `titles.has_copies`, and Koha's 404 to 404 `titles.not_found`. After Koha's 204, the backend deletes the cover. A failure of the storage is logged and does not change the response, because an unused cover does no harm (brief 012, decision 7).
8. Each write is sent once and never retried (`EX-010`). Other Koha responses are translated as in brief 013, rule 10.

**Test Koha checks (`TS-013`),** each deleting what it creates:

- Rule 3: after `updateTitle` on a record that also holds `245 $b` and `500`, both are unchanged, and every managed field holds the new value or is gone.
- Rule 4: after a change of material type, every copy has the new item type.
- Rule 5: `updateCopy` keeps the copy's item type and library; another copy's barcode gives 409.
- Rule 6: deleting a copy that is on loan gives 409 `titles.copy_on_loan`, and the copy remains.
- Rule 7: deleting a title with a copy gives 409, and both remain; deleting it without copies gives 204, and `getTitle` then gives 404.

## 4. Decisions

tundx decided on 2026-12-09: staff edit a title independently of its copies, and edit or remove each copy; staff may remove a title once it has no copies; removing a copy deletes it from Koha; and a new material type is written to the title's copies as well.

Evidence marked "test Koha" is from Koha 26.11 on 2026-12-09. Source references are to Koha `v26.11.00`.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| `updateTitle` reads the record and changes only its own fields. | Sending a new record built from the form. | Koha's `PUT /biblios/{id}` replaces the whole record. Test Koha: after the read, change, and write, an unmanaged `500` field was kept. A record from the data migration keeps every field that Minioasis does not show. |
| A copy is updated with only two fields. | Sending the whole copy. | Test Koha: a `PUT` with only `external_id` and `callnumber` kept the item type and both libraries (`Koha/REST/V1/Biblios.pm`, `update_item`, uses `set_from_api`). |
| Koha decides whether a copy may be removed. | Checks in Minioasis. | `Koha::Item->safe_to_delete` refuses a copy that is on loan, waiting for a reader, or needed by a reservation, with the codes of rule 6 (`Koha/REST/V1/Items.pm`, `delete`). Test Koha gave 409 `checked_out` for a copy on loan and `item_has_holds` for a reserved copy. Koha's contract names these codes `book_on_loan` and `book_reserved`, which is wrong (`EX-001`). Koha moves a deleted copy to its table of deleted items, so its past loans stay in Koha. |
| Koha refuses to remove a title with copies. | Removing its copies too. | Test Koha: `DELETE /biblios/{id}` gave 409 "This Biblio has items attached". Staff must remove each copy first, so that a title is never removed by accident with its copies. |
| Every save of a title sets the item type of each copy that differs, not only after a change of material type. | Updating copies only when the type changes. | A save that stopped part-way is completed by saving again with the same values. |
| The last save wins. | Detecting edits made at the same time. | One staff member works at a time. |
| Staff confirm the actions of step 7 by typing "confirm" (tundx, 2026-12-27). | A question with two buttons. | These actions cannot be undone by staff, and a single misplaced click on a question is easy. Typing a word makes the choice deliberate. Withdraw, Mark lost, Found, and Put back can be undone by staff, and Pay and Set aside are routine, so they keep the quicker question. The change is in the frontend only; the API does not change, so a hand-made request still removes without the word. |
| Staff may repeat every save and removal. | Asking staff to check first. | Saving the same values sets them again. A second removal gives 404, which the page shows as the title or copy being gone. |

**Not included:** editing a copy's material type or library; withdrawing or marking a copy lost; moving a copy to another title; removing a title together with its copies; a history of changes. No new package and no new setting.

## 5. Failure and retry

- **A title save stops before the copies are updated, or part-way through them.** The title holds the new values, and some copies keep the old type. Staff save again, and the backend updates the copies that were missed (rule 4).
- **A response is lost.** Koha may or may not hold the change. Saving or removing again is safe.
- **The cover cannot be deleted after the title is removed.** The cover stays unused in the storage, and staff see "Title removed".

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
