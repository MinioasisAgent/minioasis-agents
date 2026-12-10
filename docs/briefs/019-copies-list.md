- **Access:** Level 1
- **Last Updated:** 2026-12-10

# 019 — The copies list of "Add title"

- **Status:** approved
- **Size:** risky. One save still writes to Koha in several steps (the title, each copy, then the cover photo), and this brief changes what staff see and do when the save stops after a step.
- **Changes data in Koha:** yes
- **Related:** Built after brief 015. It changes brief 013, part 2, steps 2 and 5 to 10, and part 5. The routes, rules, and texts of brief 013 that this brief does not name stay as they are.

## 1. Goal

Staff enter many copies quickly, remove several at once, and see each copy's problem on that copy's own row, so that no message is lost at the end of a long list.

## 2. What staff do and see

1. **The section "Copies ({N})"** of the add title form is a bordered area. At its top right are "Remove selected" and "Add copy". Below is a table with the columns: a tick box, #, Barcode, Shelf mark, and Status. The form starts with one empty row.
2. **"Add copy"** adds an empty row at the end and puts the keyboard focus on its Barcode. Enter in a Barcode or Shelf mark field does not save the form, as the built form of brief 013 already does, because a scanner sends Enter after each barcode.
3. **Removing.** Each row not yet saved has a tick box; the tick box in the heading selects every such row. "Remove selected ({n})" removes the selected rows from the form and is disabled while none is selected. Nothing is sent to Koha.
4. **Checks on each row** (`FE-007`): a row that staff have typed in needs a barcode ("This field is required."), and two rows may not hold the same barcode ("Copy {n} has the same barcode."). A row whose Barcode and Shelf mark are both empty is ignored. Each message appears under the field of its own row, and the row's Barcode has a red border.
5. **"Add title"** is enabled only when the title's fields and every row are valid. The save sends the title, then each copy one after another, then the cover photo, as brief 013, step 6, says.
6. **Everything was saved.** The title's page opens with the panel "Title added", as before.
7. **The title was saved, but not every copy.** The form stays open, so that the problems stay where they are:
   - A panel above the form says "The title was saved, but not every copy." and "{s} of {t} copies were saved. The rows marked in red say why. Change them and choose Save remaining copies." It has a link "Open the title's page".
   - The title's fields become read-only, because the title is never sent twice.
   - Each saved row becomes read-only and shows "Saved" in green.
   - Each refused row gets a light red background, and its Status shows the reason in red, such as "Barcode already in use. Another copy already has the barcode {barcode}.", the title and detail of the backend's answer When staff change its barcode, the red background and the reason disappear.
   - The page scrolls to the first refused row and puts the focus on its Barcode.
   - The button becomes "Save remaining copies". It sends only the rows not yet saved, and step 6 or 7 follows again. If staff remove every row that is not saved, the title's page opens, as in step 6.
8. **A copy received no answer, or Koha said its barcode is in use.** Koha may hold the copy under this title, because an earlier attempt without an answer may have saved it. After each save, if any row ended this way, the page reads the title (`getTitle`) once. Each such row whose barcode the title now holds becomes "Saved", as in step 7. A row without an answer whose barcode the title does not hold shows "No answer. The copy was not saved. Choose Save remaining copies to try again." If that read fails, the rows keep their reasons, and the panel adds "Check the copies on the title's page before you save again."
9. **The photo was not saved.** The panel of step 7, or the "Title added" panel of step 6, also says "The photo was not saved. Add it again on the title's page."
10. **Leaving with unsaved copies.** While the panel of step 7 shows rows not yet saved, choosing another page of Minioasis asks "Some copies are not saved. Leave this page?" with "Leave" and "Stay", and closing the tab makes the browser ask, as brief 017, step 8, describes.
11. **The title's page** (brief 013, step 10) shows the form "Add a copy" above the copies table instead of below it. Its result appears directly under the form, so it never moves down as the list grows. The copies table gains the column "#" and the compact rows of brief 015.

## 3. The API and the rules

No route or rule of the backend changes. The form uses `addTitle`, `addCopy`, and `putTitleCover` of briefs 013 and 012, and their answers, codes, and texts. The checks of step 4 are form checks (`FE-002`); the backend still refuses a duplicate barcode with its own rule.

## 4. Decisions

1. **The form stays open after a partial save** (tundx, 2026-12-10: "you push the error to the end of the list"). Before this brief, a refused copy disappeared from the form and was named only in a panel on the title's page, and staff typed it again in a form below the copies table, whose message appeared at the very bottom of the page. Now each problem stays on its own row.
2. **Tick boxes and "Remove selected"** replace one "Remove" button per row (tundx, 2026-12-10).
3. **Duplicates within the form are caught before the save,** because two equal barcodes in one form can only be a typing or scanning mistake, and the second copy would fail in Koha anyway.
4. **When everything is saved, the title's page opens,** as in brief 013, because staff usually want to see the result there. The approved demo showed this case only as a message.

## 5. Failure and retry

- **The title is refused or not sent:** as brief 013, part 5. Nothing is written, and staff save again.
- **The response to the title is lost:** as brief 013, part 5, with brief 010's wording once brief 010 is built.
- **A copy fails after the title is saved:** the row stays in the form (step 7), and staff fix it and save the remaining copies. A copy is never saved twice, because Koha refuses a barcode that it already holds. If the browser closes, the copies already saved stay, and staff add the rest on the title's page.
- **A copy receives no answer:** it may be saved. The page reads the title to find out (step 8), so staff neither relabel a book that is already saved nor lose a copy. Saving it again is safe, because Koha refuses a barcode that it already holds.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
