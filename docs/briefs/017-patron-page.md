- **Access:** Level 1
- **Last Updated:** 2026-12-27

# 017 — The patron's page, edited in place

- **Status:** built
- **Size:** normal. The page writes to Koha, so it is not small. It is not risky, because it reuses the single Koha call of brief 009 to save and the single call of brief 007 to check out, and staff may repeat either.
- **Changes data in Koha:** yes
- **Changed on 2026-12-27:** the tab area gains the tab "Check in" (part 2, step 13; tundx, 2026-12-27). The frontend reuses the existing route `POST /api/v1/returns`, so the API and the backend do not change.
- **Related:** Built after briefs 015, 018, and 016. It replaces the patron's page of brief 003, step 8, and the edit page of brief 009, and it rearranges "Check out" and "Books on loan" of brief 007. Each save keeps the rules of brief 009, and each check-out keeps the rules of brief 007.

## 1. Goal

Staff see a patron's details, change them in place, and check out books on one compact page, without opening a separate edit page.

## 2. What staff do and see

1. **The top of the page** at `/patrons/{id}` shows the portrait (brief 018) at the left. Beside it are the patron's name as the page title (last name, first name, Chinese name), and one line with the card number (`123` shown as `0123`), the status as a dot and "Active" or "Expired", "Membership {date enrolled} to {expiry date}", and "{N} books on loan". At the right are "Discard changes" and "Save changes", with the line of `FE-007` below them.
2. **The details** are the fields of brief 009's form, always open for editing, in a bordered area with as many columns as fit (brief 015, step 2): First name, Last name, Chinese name, Gender, IC, Mobile, Email, Patron type, Group, Date enrolled, Expiry date, the two address lines, City, State, Postcode, Country, and Note. The address lines and Note span two columns. The card number is not a field.
3. **Changing a field** tints it light blue and checks it at once, with the checks of brief 005 (`FE-007`). Once any field has changed, every invalid field shows its message, so a migrated patron with a missing IC shows "This field is required." as soon as staff change something. Choosing a patron type does not change Expiry date, and changing Date enrolled sets Expiry date as brief 009 does today. Enter in a field does not save; only "Save changes" saves, so that a barcode scanned into the wrong field never reaches Koha.
4. **"Save changes"** is enabled only when at least one field has changed and every field is valid. The line says "No changes to save.", "Correct the fields marked in red to save.", "1 change is ready to save.", or "{N} changes are ready to save." "Discard changes" is enabled when a field has changed, and restores the saved values.
5. **While saving,** the line says "Saving…", the fields keep their values, and a further press sends nothing.
6. **Saved.** Koha answers without the record, so the page reads the patron again. The line says "Changes saved.", the tints disappear, and the fields show the values that Koha now holds. If that read fails, the line still says "Changes saved.", and the page shows the failure as brief 003, part 2, step 9, describes, with "Try again" to read the patron again.
7. **Refused.** An invalid field, or an IC that another patron has, is shown as brief 003, part 2, steps 5 and 6, describe, next to the field. If the patron was deleted, the page shows "Patron not found". A server failure or no response is shown as brief 009, step 8, describes. In each case the fields keep what staff typed.
8. **Leaving with unsaved changes.** When a field has changed and staff choose another page of Minioasis, a dialog asks "You have unsaved changes. Leave this page?" with "Leave", which discards them, and "Stay", which keeps them. When staff close or reload the tab, the browser asks with its own fixed wording, which a page cannot set.
9. **Before the record arrives,** the fields are empty and both buttons are disabled. No "Loading…" message is shown (`FE-007`). A missing patron, a load failure, and the service account are shown as brief 009, step 3, says.
10. **Below the details,** a bordered area has one tab, "Check out", which holds the barcode form of brief 007 with brief 015's wording. Other tabs, such as renewing or paying a fine, come with their own briefs.
11. **"Books on loan ({N})"** follows the form, with the columns #, Cover, Title, Barcode, Checkout date, Due date, and State, compact as brief 015 says. The loan limit bounds it, so it is shown whole (`FE-008`).
12. The address `/patrons/{id}/edit` no longer exists and shows the "Not found" page, as brief 015, decision 2, says for old addresses.
13. **A "Check in" tab** sits right after "Check out", so the tabs read "Check out", "Check in", "Renew", "Fines", and "Reservations". It holds the form of the home page's card "Check in" (brief 043, part 2, step 2, and brief 047, part 2, steps 1 to 4): the barcode field with the placeholder "Scan a barcode", the button, the box "Damaged", the answer panel in its colours (brief 044), and the home page's sentences after a server failure, which point to Recent check-ins on the page Check in. When the tab is chosen, the cursor is in its barcode field. The tab checks in any book on loan, including a book lent to another patron, exactly as the page Check in does (tundx, 2026-12-27), because the book is back at the desk whoever borrowed it; the answer panel names the borrower. After every answer that may have changed a loan, that is, a check-in or a server failure, the page loads again "Books on loan", the summary card with the status and "Owes", and the label of the tab "Fines".

## 3. The API and the rules

No route is added. One field is added: the answer of `getPatron`, the schema `PatronRecord`, gains `expired`, a boolean that is Koha's own `expired` value of the patron, as brief 006, rule 5, defines it for the search. The page shows the status from it and reads it again after each save, so the status follows a new expiry date. The page also uses `updatePatron`, `listPatronTypes`, `listPatronGroups`, `listPatronLoans`, and `checkOutBook` with the names of brief 015, and the portrait routes of brief 018. Brief 009's and brief 007's rules, codes, and texts apply unchanged. **Patron data** is handled as brief 009 says.

**Rule the backend enforces:**

1. `getPatron` returns `expired` exactly as Koha reports it, and never computes it from the expiry date.

## 4. Decisions

1. **The details are edited in place** (tundx, 2026-12-10). Reason: one page for viewing and editing saves a click and a page load for every change. Consequence: brief 009's separate edit page is removed.
2. **Save is enabled only for a valid change** (tundx, 2026-12-10, decision card, `FE-007`).
3. **A warning before unsaved changes are lost.** Reason: because the fields are always open, staff can change one and then go to another page by habit. Inside Minioasis, the existing dialog component asks. If the router must change so that a change of page can be stopped, the coder makes that change, which is Level 1.
4. **One tab for now.** Only check-out exists as a feature. The tab area is where later briefs add renewal, reporting a loss, and fines, as the old system showed.

Out of scope: renewing, reporting a loss, fines, and the loan history.

## 5. Failure and retry

A save is one `PUT` of the whole record (brief 009). If Koha fails or does not answer, the record may or may not be saved. Staff choose "Save changes" again, which is safe because saving the same values twice gives the same record. A check-out keeps brief 007, part 5.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
