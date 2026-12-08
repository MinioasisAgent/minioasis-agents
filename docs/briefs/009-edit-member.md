- **Access:** Level 1
- **Last Updated:** 2026-12-08

# 009 — Edit member

- **Status:** draft
- **Size:** normal — it writes to Koha, but in one request that Koha stores as one transaction, and staff can safely repeat it.
- **Changes data in Koha:** yes
- **Related:** `docs/briefs/003-add-member.md` (the form, the field rules, the member's page, and how a failure is shown), `docs/briefs/005-instant-form-checks.md` (the form checks), `docs/briefs/006-find-member.md` (how staff reach the member's page).

## 1. Goal

Staff can correct and update a member's record in Minioasis, so that they never need Koha to change a member's name, contact details, dates, member type, group, or IC.

## 2. What staff do and see

1. **The member's page** (brief 003, part 2, step 8) gains an "Edit" button above the record. It opens the edit page at the address `/members/{id}/edit`.
2. **The edit page** shows the title "Edit member", the member's card number as text (shown as brief 003 shows it, `123` as `0123`; it cannot be changed), and the add member form of brief 003, part 2, step 1, with the same fields, order, layout, and lists, filled in with the member's record. A value that Koha does not hold leaves its field empty. A member type or group whose code is not in its list leaves that list with nothing chosen. The form does not show the enrolment fee lines, and choosing a member type does not change Expiry Date (brief 004, part 2, step 10, applies to adding only). The button is "Save changes", and a "Cancel" link goes back to the member's page without saving.
3. **Loading.** While the record and the two lists load, the page shows "Loading…" in place of the form, because a form without the member's values could be saved by mistake. An empty member type or group list is shown as brief 003, part 2, step 2, describes it, in place of the form. If the record or a list cannot be loaded, the page shows the failure as brief 003, part 2, step 9, describes it, with a "Try again" button. A member that Koha does not have shows "Member not found" and the detail of part 3.
4. **Checks before sending** are those of brief 005, parts 2 and 3, for the add member form, with "Save changes" in place of "Add member" and "Saving…" beside the button while Minioasis waits for the answer. A migrated member that lacks a required value, such as the gender or the IC, can be saved only after staff fill it in.
5. **The changes were saved.** The page goes to the member's page, which shows above the record a panel "Changes saved" and the record as Koha now holds it.
6. **A field is not valid, or another member already has that IC.** The page shows the answer as brief 003, part 2, steps 5 and 6, describe. The form keeps what staff typed.
7. **The member is gone** (404 `members.not_found`). The panel shows "Member not found" and the detail.
8. **A server failure, or no usable answer.** The panel shows the failure as brief 003, part 2, step 9, describes it, and below it: "The changes may not have been saved. Choose Save changes again: saving the same values twice is safe." The form keeps what staff typed.
9. When the sign-in has ended, the rule of `FE-004` applies, as on every page.

## 3. The API and the rules

| Method | Route | Success | Operation in `contracts/minioasis.openapi.json` |
| --- | --- | --- | --- |
| PUT | `/api/v1/members/{id}` | 204, no body | `updateMember` |

The request body is the same `NewMember` object that `addMember` takes. The `id` is the member's Koha number, valid by the rule of `getMember`. The page reads the record with `getMember` and the lists with `listMemberTypes` and `listMemberGroups` (brief 003).

The public codes, titles, and details are those of `addMember` and `getMember` in brief 003, part 3, unchanged: every `members.invalid_*` code and `members.invalid_request` (400), `members.invalid_identifier` (400), `members.not_found` (404), `members.ic_already_registered` (409), and the masked 500, 502, and 503. No new code or text.

**Koha operations,** each with its own deadline of 10 seconds (brief 001), in this order:

| Operation | Read or write |
| --- | --- |
| `GET /patron_categories` (`listPatronCategories`), as brief 003 | read |
| `GET /authorised_value_categories/Bsort1/authorised_values` (`listAuthorisedValues`), as brief 003 | read |
| `GET /patrons/{patron_id}` (`getPatron`), as brief 003 | read |
| `PUT /patrons/{patron_id}` (`updatePatron`), added to `contracts/patrons.openapi.json` as `EX-002` says | write |

**Patron data.** The request carries a member's whole record, as for an add. No log line holds a field of the request or of the record, or the text of Koha's `error` property; brief 003, part 3, "Logging", applies unchanged. The operation name in the log is `members.update`.

**Rules the backend enforces:**

1. An id that is not valid by the rule of `getMember` answers 400 `members.invalid_identifier`, and Koha is not called.
2. The body and its fields are checked exactly as brief 003, part 3, checks the add request: the same white space rule, IC normalization, order, and codes, without a call to Koha.
3. The member type and the group must be in Koha's lists, as brief 003, part 3, says, or the answer is 400 `members.invalid_member_type` or `members.invalid_group`, and nothing is written.
4. Minioasis then reads the patron. A patron that Koha does not have, or whose patron category has the category type "Staff" (`S`), answers 404 `members.not_found`, and nothing is written. So the service account can never be edited (brief 006, rule 3, uses the same test).
5. `PUT /patrons/{patron_id}` carries exactly the fields of brief 003's mapping table except `userid`: every form field, with `null` for an optional field that is absent, so that a value staff removed is removed in Koha; `preferred_name` with the first name; `extended_attributes` with exactly one entry, `type` `IC` and the normalized IC; and `library_id` with the value that the patron already has, read in rule 4. It carries no `cardnumber`, no `userid`, and no other field, so that Koha keeps them. The serializer settings that brief 003 uses for the add leave out `null` values, so they cannot make this body: the body is built so that the absent fields are sent as `null`, and an ordinary test (which CI runs) names the exact body, with its `null` fields, for a request without the optional fields.
6. The `PUT` is sent one time and is never repeated, not after a 401 and not after a timeout (`EX-010`). After a 401 on it, the cached token is discarded, as for the add.
7. Koha's answer to the `PUT` is translated as follows. Minioasis reads only the status and, for a 400 and a 404, the `error_code`:

   | Koha's answer | Status the client gets |
   | --- | --- |
   | 200 or 204 | 204 |
   | 400 with `error_code` `attribute_not_unique` | 409 `members.ic_already_registered` |
   | 404 with `error_code` `not_found` | 404 `members.not_found` |
   | A token cannot be obtained; 401; 403 | 500 |
   | 429; any 5xx; a connection failure; a response that is cut off; the deadline expires | 503 |
   | Any other answer | 502 |

   The two lists and the read of the patron are translated as brief 003, part 3, translates them for `addMember` and `getMember`.

**Rules that have a test Koha check (`TS-013`)** — each check creates its own members in the free member type, as brief 003's checks do, and deletes them at the end:

- Rule 5: after an edit that changes every field and removes every optional field, the read of the member returns the new values, `null` for each removed field, the same card number, the new IC, and a `preferred_name` equal to the new first name.
- Rule 7: an edit that gives a member the IC of another member answers 409, and the member's record, its first name included, is unchanged.
- Rule 4: an edit of a Koha number that no patron has answers 404, and of the service account answers 404.

## 4. Decisions

| Decision | Instead of | Why, and the consequence |
| --- | --- | --- |
| A change of member type charges no enrolment fee. Koha's preference `FeeOnChangePatronCategory` must be off, and `koha-config.md` requires it. | Charge the new type's fee and record it as paid, as the add does. Or forbid a change of type. | tundx, 2026-12-08, on a question card. Test Koha, 26.11, 2026-12-08: with the preference on, as it is in the test Koha today, moving a member from `FREE` to `SPIKE` (fee 30) left the member owing 30, which nobody would see in Minioasis (Koha's source at `v26.11.00`, `Koha/Patron.pm`, `store`). The consequence is that the maintainer turns the preference off in both Kohas before transfer; until then a change to a type with a fee leaves the member owing it. |
| One `PUT` that carries the record and the IC together. | `PUT` the record, then change the IC with its own route. | Test Koha, 26.11, 2026-12-08: a `PUT` whose IC belonged to another member answered 400 `attribute_not_unique`, and the first name sent in the same request was not stored. Koha's source at `v26.11.00`, `Koha/REST/V1/Patrons.pm`, `update`: the attributes and the record are stored in one database transaction. So an edit is saved whole or not at all, and there is no half-way state. |
| Every form field is sent, absent ones as `null`. | Send only the changed fields. | Koha's `update` sets only the fields that the body names (`set_from_api`). Test Koha, 26.11, 2026-12-08: `null` removed the email, the Chinese name, and the six address fields; the card number and `userid`, which were not sent, were kept. A Note sent as `null` is stored as `""`, which `getMember` already shows as absent (brief 003). |
| `preferred_name` is sent with the first name. | Leave it to Koha. | Koha copies the first name into `preferred_name` only when `preferred_name` is empty, which is true at the add and never afterwards (Koha's source at `v26.11.00`, `Koha/Patron.pm`, `store`). Test Koha, 26.11, 2026-12-08: after a `PUT` that changed only `firstname`, `preferred_name` still held the old first name; sent with the new one, it followed. Minioasis has no preferred name of its own, so both fields hold the first name. |
| Staff may repeat a save after a failure. | Tell staff to check first. | The `PUT` sets the same values again. Test Koha, 26.11, 2026-12-08: the same `PUT` sent twice answered 200 both times, and a member's own IC did not count as taken. |
| The IC entry replaces all of the member's patron attributes. | Change only the IC attribute. | Koha's `update` replaces the whole list of attributes when the body has one (`Koha/REST/V1/Patrons.pm`, `update`). `koha-config.md` names `IC` as the only attribute type, so nothing else is lost. If the maintainer adds another attribute type later, an edit would remove its values, and this decision must be revisited. |
| The patron is read before the write, to refuse a Staff category (rule 4) and to keep its library. | Write without reading. | Staff can type the service account's number in the address bar. An edit would move the service account into a member type, so it would appear in Find member and as a member. The read costs one call. |
| Concurrent edits: the last save wins. | Detect a record changed since it was loaded. | One staff member works at a time (`CLAUDE.md`, section 2). |
| The success answer is 204 without a body, and the page reads the record again. | Return the record. | `setMemberTypeLimits` (brief 004) answers the same way, and the member's page already reads the record. |
| The edit page shows "Loading…" until the record and the lists arrive. | Show the empty form at once, as the add page does. | An empty form that staff save by mistake would erase the member's record. |

**Left out:** changing the card number; renewing a membership with a renewal fee (staff can change Expiry Date by hand); deleting a member; editing from the Find member list; a history of changes. No new package.

## 5. Failure and retry

- **The write is one Koha transaction,** so Koha holds either the whole edit or none of it (part 4).
- **Any failure before the `PUT`** (a field, a list, the read of the patron) writes nothing.
- **The answer to the `PUT` is lost** (a connection failure, a cut-off response, the deadline, or a 5xx after Koha's commit). Koha may or may not hold the edit. Staff see part 2, step 8, and choose "Save changes" again, which sets the same values (part 4). Nothing can be applied twice, and no fee is involved.
- **The member was deleted in Koha meanwhile.** The answer is 404, and nothing is written.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
