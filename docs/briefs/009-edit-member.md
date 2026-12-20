- **Access:** Level 1
- **Last Updated:** 2026-12-19

# 009 — Edit member

- **Status:** built
- **Size:** normal. The feature writes to Koha in a single request, which Koha saves completely or not at all. Repeating a save is safe.
- **Changes data in Koha:** yes
- **Related:** brief 003 (the member form, field rules, member's page, and failure display), brief 005 (form checks), brief 006 (find member).

## 1. Goal

Staff can update a member's record in Minioasis instead of in Koha.

## 2. What staff do and see

1. The member's page (brief 003, step 8) has an "Edit" button. It opens `/members/{id}/edit`.
2. The edit page shows the title "Edit member", the card number as read-only text (`123` shown as `0123`), and the add member form of brief 003, filled in with the member's record. Differences from the add form:
   - A field that Koha holds no value for is empty. A member type or group that is not in its list is left unselected.
   - The enrolment fee lines are not shown.
   - Choosing a member type does not change Expiry Date.
   - The button is "Save changes". A "Cancel" link returns to the member's page.
3. The page shows "Loading…" until the record and both lists have loaded, so that staff cannot save an empty form. Empty lists, load failures, and a missing member are shown as on the add page and the member's page (brief 003, steps 2, 8, and 9).
4. "Save changes" runs the form checks of brief 005, and "Saving…" appears while Minioasis waits. A migrated member with a missing required value, such as the IC, can be saved only after staff fill it in.
5. **Saved:** the member's page opens with the panel "Changes saved".
6. **Invalid field or IC already used:** shown as brief 003, steps 5 and 6. The form keeps what staff typed.
7. **Member deleted:** the panel shows "Member not found".
8. **Server failure or no response:** shown as brief 003, step 9, followed by "The changes may not have been saved. Choose Save changes again: saving the same values twice is safe." The form keeps what staff typed.

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| PUT | `/api/v1/members/{id}` | 204, no body | `updateMember` |

The body is the `NewMember` schema of `addMember`. The `id` is the Koha patron number, validated as in `getMember`. The error codes and messages are those of `addMember` and `getMember`; there are no new ones.

**Koha calls,** in order, each with a 10-second timeout:

1. `GET /patron_categories` (read)
2. `GET /authorised_value_categories/Bsort1/authorised_values` (read)
3. `GET /patrons/{patron_id}` (read)
4. `PUT /patrons/{patron_id}` (`updatePatron`, write; the coder adds it to `contracts/patrons.openapi.json` under `EX-002`)

**Logging:** as brief 003. No field of the request or record is logged. The log line of a failure names the route of the request, as brief 001, behavior 22, says.

**Rules the backend enforces:**

1. An invalid `id` gets 400 `members.invalid_identifier`, without calling Koha.
2. The body is validated exactly as an add request (brief 003, part 3), without calling Koha.
3. A member type or group that is not in Koha's lists gets 400 `members.invalid_member_type` or `members.invalid_group`.
4. If Koha has no such patron, or the patron's category type is "Staff" (`S`), the response is 404 `members.not_found`. The service account therefore cannot be edited.
5. The `PUT` body contains exactly:
   - every field of brief 003's mapping table except `userid`, with empty optional fields sent as `null` so that Koha clears them;
   - `preferred_name`, equal to the first name;
   - `extended_attributes` with one entry: `type` `IC`, `value` the normalized IC;
   - `library_id`, the patron's current library from rule 4.

   No other field is sent, so Koha keeps the card number and `userid`. The add request's serializer drops `null` values, so it cannot be reused for this body. A unit test asserts the exact body, including the `null` fields.
6. The `PUT` is sent once and never retried (`EX-010`). After a 401, the cached token is discarded.
7. Koha's response to the `PUT` is translated as follows:

   | Koha's response | Response to the client |
   | --- | --- |
   | 200 or 204 | 204 |
   | 400 with `error_code` `attribute_not_unique` | 409 `members.ic_already_registered` |
   | 404 with `error_code` `not_found` | 404 `members.not_found` |
   | No token, 401, or 403 | 500 |
   | 429, 5xx, connection failure, cut-off response, or timeout | 503 |
   | Anything else | 502 |

   The three reads are translated as in brief 003.

**Test Koha checks (`TS-013`),** each using members it creates in the free member type and deletes afterwards:

- Rule 5: after an edit that changes every field and empties every optional field, a read returns the new values, `null` for the emptied fields, the same card number, the new IC, and `preferred_name` equal to the new first name.
- Rule 7: giving a member another member's IC returns 409, and the record is unchanged.
- Rule 4: editing a patron number that does not exist, or the service account, returns 404.

## 4. Decisions

Evidence marked "test Koha" is from Koha 26.11 on 2026-12-08. Source references are to Koha `v26.11.00`.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| Changing the member type charges no fee. Koha's preference `FeeOnChangePatronCategory` must be off (`koha-config.md`, section 6). | Charging the new type's fee; forbidding a type change. | tundx decided on 2026-12-08. Test Koha, with the preference on: changing a member from `FREE` to `SPIKE` left the member owing 30, which Minioasis would not show (`Koha/Patron.pm`, `store`). tundx must turn the preference off in both Kohas before transfer. |
| The record and the IC are saved in one `PUT`. | A separate request for the IC. | Koha saves both in one database transaction (`Koha/REST/V1/Patrons.pm`, `update`). Test Koha: a `PUT` with another member's IC returned 400 and saved nothing. An edit is therefore never half-saved. |
| Every field is sent; empty ones as `null`. | Sending only changed fields. | Koha changes only the fields in the body. Test Koha: `null` cleared the email, Chinese name, and address; unsent fields kept their values. A Note sent as `null` is stored as `""`, which `getMember` shows as empty. |
| `preferred_name` is sent as the first name. | Leaving it to Koha. | Koha copies the first name into `preferred_name` only when it is empty, which is true only at the add (`Koha/Patron.pm`, `store`). Test Koha: after changing only `firstname`, `preferred_name` kept the old name. |
| Staff may repeat a failed save. | Asking staff to check first. | The repeat sets the same values. Test Koha: the same `PUT` twice returned 200 both times, and the member's own IC was not treated as taken. |
| The IC entry replaces all of the member's patron attributes. | Updating only the IC attribute. | Koha replaces the whole attribute list when the body has one. `IC` is the only attribute type (`koha-config.md`). If another type is added later, this must be revisited. |
| The backend reads the patron before writing. | Writing without a read. | Staff could type the service account's number in the address bar. Without the check, an edit would turn the service account into a member. The read also provides the library. It costs one extra call. |
| The last save wins. | Detecting concurrent edits. | One staff member works at a time. |
| Success is 204 with no body. | Returning the record. | The member's page reads the record anyway, as after `setMemberTypeLimits` (brief 004). |

**Not included:** changing the card number, renewal with a fee (staff can edit Expiry Date), deleting a member, editing from the Find member list, change history. No new package.

## 5. Failure and retry

- Koha saves an edit completely or not at all.
- A failure before the `PUT` writes nothing.
- If the response to the `PUT` is lost, Koha may or may not hold the changes. Staff choose "Save changes" again, which sets the same values. No fee is involved.
- If the member was deleted in the meantime, the response is 404 and nothing is written.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
