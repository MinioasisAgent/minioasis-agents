- **Access:** Level 1
- **Last Updated:** 2026-12-12

# 028 — Membership dates, a fixed fine, and no group

- **Status:** approved
- **Size:** normal. The feature writes to Koha when staff add a patron, edit a patron, or add a patron type, so it is not small. It is not risky, because each of these actions still makes one write to Koha, as before.
- **Changes data in Koha:** yes
- **Related:** brief 003 (add a patron), brief 004 (patron types), brief 009 and brief 017 (edit a patron), brief 016 and brief 025 (the Patrons list and its advanced search), brief 020 (the summary card), brief 024 (the names and texts of the two dates). Brief 029 adds upgrade and renewal, which are the only ways to change a patron's type and dates after this brief. Brief 030 adds the deposit and the statuses.

## 1. Goal

Minioasis calculates a patron's membership dates from the patron type, and staff can no longer change a patron's type or dates by hand. The fine per day of a patron type cannot change once it is set, so that a change never alters the fines of books already on loan. The group is removed.

## 2. What staff do and see

1. **A patron type lasts 1 month or 1 year.** A month is 30 days and a year is 365 days. Both the first and the last day count. A one-month membership that starts on 12/12/2026 ends on 10/01/2027, and a one-year membership that starts on the same day ends on 11/12/2027.
2. **The Patron types page.** The column "Membership (months)" becomes "Membership" and shows "1 month", "1 year", or "Not usable". "Not usable" means that Koha holds another length for the type. Staff cannot add a patron of such a type, and the maintainer corrects the length in Koha.
3. **Add patron type.** The field "Membership (months)" becomes "Membership", a list with the choices "1 month" and "1 year". The note below the form becomes: "The name, the enrolment fee, the membership length, and the fine per day cannot be changed later, and a patron type cannot be deleted here. The maintainer does both in Koha."
4. **Change a patron type.** Fine per day is shown with the name, the enrolment fee, and the membership length, and cannot be changed. The note beside them becomes "These values cannot be changed here." The note above "Save" loses its sentence about the fine. A type whose fine per day is "Not set" is the one exception: its Fine per day field is shown empty and is required, so staff set it once.
5. **Add patron.** The fields Registration date, Expiration date, and Group are removed. When staff choose a patron type, the form shows below it the line "Membership: from today to {date} ({1 month or 1 year})", in the date format of the rest of the page. For a type that is "Not usable", the line says "This patron type has no usable membership length. Ask the maintainer." and "Add patron" stays disabled. The enrolment fee line stays as it is.
6. **The patron's page.** The summary card loses the row "Group". The Edit dialog loses Patron type, Group, Registration date, and Expiration date. The summary card still shows the patron type and both dates.
7. **The Patrons list.** The advanced search loses the field Group. Nothing else on the list changes.

## 3. The API and the rules

**Routes.**

- `listPatronTypes`: each entry gains `newMembershipEnd`, the expiration date of a patron added today with this type, or `null` when the type is "Not usable". `membershipMonths` stays, and the frontend shows "1 month" for 1, "1 year" for 12, and "Not usable" for any other value.
- `addPatronType`: `membershipMonths` must be 1 or 12.
- `setPatronTypeLimits`: the request keeps `finePerDay`, and rule 6 limits it.
- `addPatron`: the request loses `dateEnrolled`, `expiryDate`, and `groupId`.
- `updatePatron`: the request schema becomes `PatronUpdate`, which is `NewPatron` without `patronTypeId`.
- `getPatron`: `PatronRecord` loses `groupId`.
- `searchPatrons`: `PatronAdvancedSearch` loses `groupId`.
- `listPatronGroups` and the schema `PatronGroup` are removed. The codes `patrons.invalid_group`, `patrons.invalid_date_enrolled`, and `patrons.invalid_expiry_date` are removed, and `updatePatron` no longer answers `patrons.invalid_patron_type`.

**Error codes and texts.**

| Case | Status | Code | Title / detail |
| --- | --- | --- | --- |
| A membership length other than 1 or 12 months | 400 | `patron_types.invalid_membership_months` | "Invalid membership length" / "The membership length must be 1 month or 1 year." |
| A fine per day that differs from the fine the type already has | 409 | `patron_types.fine_fixed` | "Fine per day cannot be changed" / "The fine per day of a patron type cannot be changed once it is set." |
| Add patron with a type whose length is not usable | 400 | `patrons.unusable_membership_length` | "No usable membership length" / "This patron type has no usable membership length. Ask the maintainer." |

**Koha operations.** Unchanged from briefs 003, 004, and 009, except for what rule 4 adds to the edit. `updatePatron` already reads the patron from Koha before it writes.

**The library's date.** "Today" is the calendar date in the time zone that the new required setting `MINIOASIS_TIME_ZONE` names, as an IANA time zone name such as `Asia/Kuala_Lumpur`. The backend refuses to start without a valid value. `docs/running.md` and `docs/deploying.md` list the setting.

**Patron data.** As in brief 009. Nothing new is returned or logged.

**Rules the backend enforces:**

1. `addPatron` sends Koha `date_enrolled` as today and `expiry_date` as today plus 29 days for a type of 1 month, or today plus 364 days for a type of 12 months.
2. `addPatron` answers `patrons.unusable_membership_length` and writes nothing when the patron type's `enrolment_period` in Koha is neither 1 nor 12.
3. `addPatron` sends no `statistics_1`.
4. `updatePatron` sends Koha the patron's stored `category_id`, `date_enrolled`, `expiry_date`, and `statistics_1` unchanged, as it read them. It keeps every patron attribute other than `IC` unchanged. Brief 029 and brief 030 store their own values in patron attributes.
5. `listPatronTypes` sets `newMembershipEnd` by rule 1, and to `null` for a type whose `enrolment_period` is neither 1 nor 12.
6. `setPatronTypeLimits` answers `patron_types.fine_fixed` and writes nothing when Koha holds a usable fine for the type (brief 004, part 3) and `finePerDay` differs from it, compared in cents. When the fine is "Not set", any valid fine is accepted.
7. `addPatronType` accepts `membershipMonths` 1 or 12 only.

## 4. Decisions

1. **A membership is 30 or 365 days, with both ends included** (tundx, 2026-12-12). Reason: Koha counts only whole calendar months or a fixed end date (`Koha/Patron/Category.pm`, `get_expiry_date`, at `v26.11.00`), and tundx wants fixed lengths. Koha treats the expiration date as a day on which the patron can still borrow (`Koha/Patron.pm`, `is_expired`: a patron is expired only when the expiration date is before today), which matches "both ends included". Consequence: Minioasis, not Koha, calculates the expiration date.
2. **The only lengths are 1 month and 1 year** (tundx, 2026-12-12, decision card). Reason: tundx's upgrade rules (brief 029) are written for monthly and yearly types. Consequence: the length stays in Koha's `enrolment_period` as 1 or 12, and no new storage is needed.
3. **The type and the dates cannot be edited after the add** (tundx, 2026-12-12). Reason: the dates follow from the type, and only an upgrade or a renewal (brief 029) may change them. Consequence: the edit sends Koha's stored values back unchanged (rule 4), because it sends every field of the record (brief 009). Migrated patrons keep their imported dates.
4. **The fine per day is fixed once set** (tundx, 2026-12-12). Reason: Koha charges the rate that the patron type has on the day a book is returned (`C4/Overdues.pm`, `CalcFine`, with the rules read at the return), so a change would alter the fines of every book already on loan. Koha cannot lock the rule, so the maintainer must not change it in Koha (`koha-config.md`, section 12). Consequence: a different rate needs a new patron type.
5. **The group is removed** (tundx, 2026-12-12). Minioasis neither shows nor writes `statistics_1`. The values already stored in Koha stay unchanged and unused, and the maintainer may delete the values of `Bsort1` after the transfer.
6. **The backend calculates the dates; the frontend only shows them.** Reason: the dates are a library rule, which belongs in the backend (`AR-001`). `newMembershipEnd` lets the form show the date before the add without a calculation of its own. If the form stays open past midnight, the shown date is one day early, and the patron's page shows the stored date after the add.
7. **The time zone is a setting.** Reason: the backend needs today's date in the library, and its container may run in UTC. Alternatives: the container's `TZ` variable, which also changes the times in the logs, or the time zone of Koha's date-times, which Minioasis receives only with a loan.

## 5. Failure and retry

Each action still makes one write to Koha, so the failure handling of briefs 003, 004, and 009 applies unchanged. A refusal by rule 2, 6, or 7 writes nothing, and staff may repeat any of these actions.

## Acceptance
