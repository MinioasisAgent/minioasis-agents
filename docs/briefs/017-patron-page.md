- **Access:** Level 1
- **Last Updated:** 2026-12-10

# 017 — The patron's page, edited in place

- **Status:** draft
- **Size:** normal. The page writes to Koha, so it is not small. It is not risky, because it reuses the single Koha call of brief 009 to save and the single call of brief 007 to check out, and staff may repeat either.
- **Changes data in Koha:** yes
- **Related:** Built after briefs 015, 018, and 016. It replaces the patron's page of brief 003, step 8, and the edit page of brief 009, and it rearranges "Check out" and "Books on loan" of brief 007. Each save keeps the rules of brief 009; each check-out keeps the rules of brief 007.

## 1. Goal

Staff see a patron's details, change them in place, and check out books on one compact page, without opening a separate edit page.

## 2. What staff do and see

1. **The top of the page** at `/patrons/{id}` shows the portrait (brief 018) at the left. Beside it are the patron's name as the page title (last name, first name, Chinese name), and one line with the card number (`123` shown as `0123`), the status as a dot and "Active" or "Expired", "Membership {date enrolled} to {expiry date}", and "{N} books on loan". At the right are "Discard changes" and "Save changes", with the line of `FE-007` below them.
2. **The details** are the fields of brief 009's form, always open for editing, in a bordered area with as many columns as fit (brief 015, step 2): First name, Last name, Chinese name, Gender, IC, Mobile, Email, Patron type, Group, Date enrolled, Expiry date, the two address lines, City, State, Postcode, Country, and Note. The address lines and Note span two columns. The card number is not a field.
3. **Changing a field** tints it light blue and checks it at once, with the checks of brief 005 (`FE-007`). Once any field has changed, every invalid field shows its message, so a migrated patron with a missing IC shows "This field is required." as soon as staff change something. Choosing a patron type does not change Expiry date (brief 009).
4. **"Save changes"** is enabled only when at least one field has changed and every field is valid. The line says "No changes to save.", "Correct the fields marked in red to save.", or "{N} changes are ready to save.". "Discard changes" is enabled when a field has changed, and restores the saved values.
5. **While saving,** the line says "Saving…", the fields keep their values, and a further press sends nothing.
6. **Saved:** the line says "Changes saved.", the tints disappear, and the page shows the values that Koha returned.
7. **Refused** (an invalid field, or an IC that another patron has): shown as brief 003, part 2, steps 5 and 6, next to the field. **Patron deleted:** the page shows "Patron not found". **Server failure or no response:** shown as brief 009, step 8. In each case the fields keep what staff typed.
8. **Leaving with unsaved changes.** When a field has changed and staff choose another page or close the tab, the browser asks "You have unsaved changes. Leave this page?". "Leave" discards them; "Stay" keeps them.
9. **Before the record arrives,** the fields are empty and both buttons are disabled (`FE-007` shows no "Loading…" message). A missing patron, a load failure, and the service account are shown as brief 009, step 3, says.
10. **Below the details,** a bordered area has one tab, "Check out", which holds the barcode form of brief 007 with brief 015's wording. Other tabs, such as renewing or paying a fine, come with their own briefs.
11. **"Books on loan ({N})"** follows the form, with the columns #, Cover, Title, Barcode, Checked out, Due date, and State, compact as brief 015 says. The loan limit bounds it, so it is shown whole (`FE-008`).
12. The old address `/patrons/{id}/edit` opens `/patrons/{id}`.

## 3. The API and the rules

No route changes. The page uses `getPatron`, `updatePatron`, `listPatronTypes`, `listPatronGroups`, `listPatronLoans`, and `checkOutBook` with the names of brief 015, and the portrait routes of brief 018. Brief 009's and brief 007's rules, codes, and texts apply unchanged. **Patron data** is handled as brief 009 says.

## 4. Decisions

1. **The details are edited in place** (tundx, 2026-12-10). Reason: one page for viewing and editing saves a click and a page load for every change. Consequence: brief 009's separate edit page is removed.
2. **Save is enabled only for a valid change** (tundx, 2026-12-10, decision card, `FE-007`).
3. **A warning before unsaved changes are lost.** Reason: because the fields are always open, staff can change one and then go to another page by habit. The browser's own question is used, so no new component is needed.
4. **One tab for now.** Only check-out exists as a feature. The tab area is where later briefs add renewal, reporting a loss, and fines, as the old system showed.

Out of scope: renewing, reporting a loss, fines, and the loan history.

## 5. Failure and retry

A save is one `PUT` of the whole record (brief 009). If Koha fails or does not answer, the record may or may not be saved. Staff choose "Save changes" again, which is safe because saving the same values twice gives the same record. A check-out keeps brief 007, part 5.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
