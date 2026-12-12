- **Access:** Level 1
- **Last Updated:** 2026-12-12

# 024 — The membership dates, red overdue loans, and address choices

- **Status:** approved
- **Size:** small. The work changes what the patron screens show and two error texts. It adds no route and changes no write to Koha: Add patron and the edit dialog save with the calls of briefs 003 and 017, unchanged.
- **Changes data in Koha:** no. Brief 003, part 8, and brief 017, part 5, still apply to a save.
- **Related:** It changes the summary card of briefs 020 and 022 (brief 020, step 1; brief 022, step 1), the list "Books on loan" of briefs 007 and 017, and the address and date fields of Add patron (brief 003) and of the edit dialog (briefs 017 and 020). It answers tundx's review of 2026-12-11, items 1, 2 (the loans list only), and 3.

## 1. Goal

Staff read a patron's registration and expiration dates at a glance, spot overdue books at once, and choose a state and a country from a list instead of typing them.

## 2. What staff do and see

Dates keep the format that each screen uses today.

**The summary card** (`/patrons/{id}`):

1. **The row "Membership" is replaced by two rows**, "Registration date" (the date enrolled in Koha) and "Expiration date" (the expiry date in Koha), in that place: after "Name" and before "Patron type". The other rows stay as brief 020, step 1, and brief 022, step 1, say.
2. **The row "Late books" is removed.** "Owes" stays after "Group", as brief 022, step 1, says. The estimate stays on the "Fines" tab as "Late books not yet returned" (brief 022, step 10).

**The list "Books on loan"** (the "Check out" tab):

3. **An overdue loan's whole row has a light red background**, not only its State cell. A loan is overdue when the backend says so, as today (brief 007). The State cell keeps "Overdue" in red. A loan that is not overdue keeps the normal background.

**Add patron and the edit dialog "Edit patron":**

4. **The two date fields are named "Registration date" and "Expiration date"** instead of "Date enrolled" and "Expiry date". They behave as before (briefs 003, 004, and 009). The message of the expiration date becomes "Expiration date must be a valid date later than Registration date." Every other screen and message that names these dates uses the same two names; the Patrons list keeps its column "Membership" (brief 016).
5. **The two address lines are labelled "Address 1" and "Address 2"**, each with a visible label above its field, in both forms. The heading "Address" above the first line is removed.
6. **"State" is a list**, which scrolls when it does not fit, with an empty choice "—" first and then the sixteen values of rule 1 in this order: Johor, Kedah, Kelantan, Kuala Lumpur, Labuan, Melaka, Negeri Sembilan, Pahang, Perak, Perlis, Pulau Pinang, Putrajaya, Sabah, Sarawak, Selangor, Terengganu. Add patron starts with "—".
7. **"Country" is a list** with the empty choice "—" and "Malaysia". Add patron starts with "Malaysia" chosen; staff may choose "—" to leave the country out.
8. **A stored value that is not in the list is kept.** When the edit dialog opens for a patron whose state or country in Koha is not one of the listed values, such as a migrated "Selangor Darul Ehsan" or "Singapore", that value is chosen and shown as an extra choice at the top of the list, after "—". Saving without touching the field sends the same value, so nothing is erased. Once staff choose another value, the extra choice stays in the list until the dialog closes.
9. **Choosing a value** follows the field rules of brief 005 and `FE-007`, like every other field: a changed field is tinted, and "Save changes" saves it. Neither list has a check of its own, because every choice is valid.

## 3. The API and the rules

No route, field, or error code changes. Two error texts of the backend, which staff see under the date fields, change:

| Code | Title | Detail |
| --- | --- | --- |
| `patrons.invalid_date_enrolled` | Invalid registration date | Registration date must be a valid date. |
| `patrons.invalid_expiry_date` | Invalid expiration date | Expiration date must be a valid date later than Registration date. |

The codes and the JSON field names (`dateEnrolled`, `expiryDate`) keep their names, because a code and a field name are one-way (`CLAUDE.md`, section 4). The fields `state` and `country` keep the checks of brief 003, part 3. **Patron data** is handled as brief 009 says; nothing new is logged.

**Rules** (numbered, never renumbered):

1. **The frontend offers these values and no others** for State: the sixteen of step 6, written exactly as there. For Country: "Malaysia". The extra choice of step 8 is the only exception. The frontend test checks the two lists.
2. **The backend accepts any text** in `state` and `country` that brief 003, part 3, accepts, as today. The existing tests stay.

## 4. Decisions

1. **Keep "Owes" and remove "Late books"** (tundx, 2026-12-12, decision card). Reason: staff should still see the amount owed whenever they open a patron, as tundx asked for brief 022; the red rows of step 3 already show which books are late. Consequence: brief 022, step 1, loses its second row; the Fines tab is unchanged.
2. **"Registration date" and "Expiration date" on every screen** (tundx, 2026-12-12, decision card). Reason: one date has one name everywhere, so that staff never wonder whether two names mean two dates. Consequence: the labels of briefs 003, 009, 017, and 020 change, and so do two backend error texts (part 3). The Patrons list column "Membership" stays, because tundx's review named only the patron's page.
3. **The value lists live in the frontend, and the backend keeps accepting any text** (my decision, stated to tundx on 2026-12-11). Reason: the lists help staff type the same spelling every time; they are not a library rule whose breach does harm. A hand-made request could store another state, which harms nothing, while a backend check would need an exception for migrated patrons (step 8). Consequence: a later change of the lists, such as adding a country, is a frontend change only.
4. **The state names are the short official names**, with the three federal territories by their own names (Kuala Lumpur, Labuan, Putrajaya), in alphabetical order. Reason: these are the names that Malaysian addresses use, and they are stored in Koha as written, so they are fixed here (a one-way decision about stored data).
5. **Add patron chooses "Malaysia" in advance** (stated to tundx on 2026-12-11). Reason: it is the only country Minioasis supports for now. Consequence: a new patron gets the country "Malaysia" in Koha unless staff choose "—".
6. **The labels "Address 1" and "Address 2"** are my reading of tundx's request to add the title "Address 1" next to "Address" (stated to tundx on 2026-12-11).
7. **No new package.** The lists use the select of the existing forms (`FE-001`).

Out of scope: the other items of tundx's review of 2026-12-11 (the title search of the Reservations tab, the catalogue, automatic column widths, and advanced search), which have their own briefs.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
