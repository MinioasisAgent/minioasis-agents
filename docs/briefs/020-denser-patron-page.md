- **Access:** Level 1
- **Last Updated:** 2026-12-11

# 020 — A denser patron page, larger photos, and resizable columns

- **Status:** approved
- **Size:** small. The work changes only what the screens show. It adds no route and no new write to Koha: the edit card saves with the call of brief 017, unchanged.
- **Changes data in Koha:** no. Brief 017, part 5, still applies to a save.
- **Related:** It changes the top of the patron's page of brief 017 (steps 1, 2, 8, and 9), the photo sizes of briefs 012, 013, 016, 018, and 010, and every table of Minioasis. It changes the rule `FE-008` and adds the rule `FE-009`.

## 1. Goal

Staff see a patron's essential details, the check-out form, and the books on loan within the first screen, recognise patrons and books by larger photos, and set the width of every table column as they would in a spreadsheet.

## 2. What staff do and see

**The patron's page** (`/patrons/{id}`), after tundx's reference, the patron page of the old system:

1. **The summary card** is a bordered area at the top of the page. At its left is the portrait, 180 × 240 pixels, with the buttons of brief 018, step 6, below or beside it. In the middle is a list of labels and values, one per row: "Status" (the dot and "Active" or "Expired" of brief 017), "Card" (`123` shown as `0123`), "Name" (last name, first name, Chinese name), "Membership" ("{date enrolled} to {expiry date}"), "Patron type", and "Group". At the right is "Note", which shows the whole note as read-only text, or "—" when there is none. At the top right is the button "Edit" with a pencil icon. The page title stays the patron's name.
2. **"Edit"** opens a dialog over the page, titled "Edit patron". It does not open a new page. The dialog holds the fields of brief 017, step 2, in as many columns as fit, and "Save changes" and "Cancel" at its bottom, with the line of `FE-007` beside them. Changing a field, the line, and the button follow brief 017, steps 3 and 4.
3. **Saving** follows brief 017, steps 5 to 7, inside the dialog. On success, the dialog closes, and the summary card shows the values that Koha now holds, with the line "Changes saved." under "Edit" until staff edit again. A refusal, a server failure, or no response keeps the dialog open with what staff typed, and shows the message there.
4. **Closing the dialog.** "Cancel", the Escape key, and the dialog's close button discard the changes and close the dialog. When a field has changed, they first ask "Discard your changes?" with "Discard" and "Keep editing". A click outside the dialog does nothing. While a save runs, the dialog cannot be closed. When staff close or reload the browser tab with the dialog open and a field changed, the browser asks with its own wording, as brief 017, step 8, says.
5. **Before the record arrives,** the summary card shows its labels without values, and "Edit" is disabled. A missing patron, a load failure, and the service account are shown as brief 017, step 9, says.
6. **Below the summary card** follow the "Check out" tab and "Books on loan ({N})" of brief 017, steps 10 and 11, unchanged except for the thumbnails (step 8 below).

**Photos:**

7. **Large photos are 180 × 240 pixels:** the portrait on the patron's page (step 1), the portrait preview of Add patron (brief 018, step 1), and the cover preview of Add title (brief 013). The cover on the title's page keeps its 240 × 320 pixels. A cover keeps its own shape inside its box; a portrait fills its box, because it is already cut to 3:4.
8. **Every thumbnail in a table is 90 × 120 pixels:** the Patrons list, the Titles list, Books on loan, and Recent returns. The tiles "No portrait", "No cover photo", and "Unavailable" have the same size. A larger row means that fewer rows fit on one page; the page size still follows the window (`FE-008`).

**Every table:**

9. **Each column header has a handle on its right border.** Dragging the handle changes the width of that column only; the other columns keep their widths. The narrowest width is 40 pixels. If the columns together are wider than the table's area, the table scrolls sideways. The rows keep their height: text that no longer fits is cut with "…", and pointing at a cut text shows it whole.
10. **Double-clicking a handle** returns that column to its normal width.
11. **The widths are remembered** in this browser for each table, so they stay after a reload and on the next day. Another browser or computer starts with the normal widths.
12. **This applies to every table:** Patrons, Titles, Patron types, Books on loan, Recent returns, and the copies tables of Add title, the title's page, and Edit title. A table added later follows `FE-009`.

## 3. The API and the rules

No route, field, error code, or text from the backend changes. The patron's page uses the calls of brief 017 and brief 018. **Patron data** is handled as brief 009 says. The column widths are stored only in the browser, and contain no patron data.

**Rules the backend enforces:** none. The feature changes no backend code.

## 4. Decisions

1. **A summary card with an "Edit" button that opens a dialog** (tundx, 2026-12-11, decision card: "the form should open a card instead of directing users to a new page"). Reason: staff look up patrons and check out books far more often than they change details, so the always-open form of brief 017 used half the screen for a rare task. Consequence: brief 017, decision 1, is replaced; the details are edited in a dialog on the same page, not in place. Brief 017's in-app leave dialog is no longer needed for the details, because the edit dialog itself asks before it discards changes.
2. **The summary shows the six facts of the old system** plus the note. IC, mobile, email, and the address are in the edit dialog only. Reason: tundx named the old page as the reference.
3. **Thumbnails 90 × 120 and large photos 180 × 240** (tundx, 2026-12-11, decision cards). Consequence: `FE-008` no longer limits a thumbnail to 40 pixels; it now names 120 pixels. About 6 patrons fit on one page of a 16-inch screen instead of 11. The stored thumbnails (120 × 160 for a portrait, at most 240 pixels on the longer side for a cover) are large enough, so no stored photo changes.
4. **Column widths are remembered in the browser** (tundx, 2026-12-11, decision card). Reason: one staff member works on one desktop, so widths set once should stay set. Consequence: the widths are kept in the browser's local storage under one key per table. Nothing is sent to the backend.
5. **Only the width changes** (tundx, 2026-12-11). Columns cannot be moved, hidden, or sorted by dragging.
6. **No new package.** The handles are written with React and Tailwind CSS (`FE-001`).
7. **`FE-009` is a new rule,** so that every later table gets the same handles without its own brief having to say so.

Out of scope: the other tabs of the old page (check in, renew, report a loss, pay a fine), which come with their own briefs, and resizing a column with the keyboard.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
