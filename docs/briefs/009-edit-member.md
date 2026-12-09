- **Access:** Level 1
- **Last Updated:** 2026-12-09

# 009 — Edit member

- **Status:** draft
- **Size:** normal. The feature writes to Koha, but each save is a single request that Koha stores in one database transaction, and repeating a save is safe.
- **Changes data in Koha:** yes
- **Related briefs:**
  - `docs/briefs/003-add-member.md` defines the member form, the validation rules for each field, the member's page, and how failures are displayed.
  - `docs/briefs/005-instant-form-checks.md` defines the validation that the form performs before it sends a request.
  - `docs/briefs/006-find-member.md` defines how staff find a member and open the member's page.

## 1. Goal

Staff can correct and update a member's record in Minioasis. As a result, staff never need to use Koha to change a member's name, contact details, dates, member type, group, or IC.

## 2. What staff do and see

1. **Opening the edit page.** The member's page (brief 003, part 2, step 8) has a new "Edit" button above the record. The button opens the edit page at the address `/members/{id}/edit`.
2. **The edit page.** The page has the title "Edit member". Below the title, it shows the member's card number as read-only text, formatted as brief 003 specifies (for example, `123` is shown as `0123`). Below the card number, it shows the add member form of brief 003, part 2, step 1, with the same fields, field order, layout, and lists. The form is pre-filled with the member's current record, with these rules:
   - If Koha holds no value for a field, the field is empty.
   - If the member's member type or group is not in its list, the list has no option selected.
   - The form does not show the enrolment fee lines of the add member form.
   - Choosing a member type does not change Expiry Date. The automatic Expiry Date of brief 004, part 2, step 10, applies only when a member is added.
   - The submit button is labelled "Save changes". A "Cancel" link returns to the member's page without saving.
3. **Loading.** The page loads the member's record and the two lists (member types and groups).
   - While they load, the page shows "Loading…" instead of the form. This prevents staff from saving a form that does not yet contain the member's values.
   - If the member type list or the group list is empty, the page shows the message of brief 003, part 2, step 2, instead of the form.
   - If the record or a list fails to load, the page shows the failure as brief 003, part 2, step 9, specifies, together with a "Try again" button.
   - If Koha has no such member, the page shows "Member not found" and the detail message of part 3.
4. **Validation before sending.** When staff choose "Save changes", the form performs the checks of brief 005, parts 2 and 3, for the add member form. While Minioasis waits for the response, the text "Saving…" appears beside the button. A migrated member who is missing a required value, such as the gender or the IC, can be saved only after staff enter that value.
5. **Successful save.** The browser returns to the member's page. Above the record, a panel shows "Changes saved", and the record shows the values that Koha now holds.
6. **Invalid field, or IC already used by another member.** The page shows the error as brief 003, part 2, steps 5 and 6, specify. The form keeps the values that staff entered.
7. **Member no longer exists** (404 with the code `members.not_found`). A panel shows "Member not found" and the detail message.
8. **Server failure, or no usable response.** A panel shows the failure as brief 003, part 2, step 9, specifies. Below it, the panel shows: "The changes may not have been saved. Choose Save changes again: saving the same values twice is safe." The form keeps the values that staff entered.
9. **Expired sign-in.** Rule `FE-004` applies, as on every page.

## 3. The API and the rules

| Method | Route | Success response | Operation in `contracts/minioasis.openapi.json` |
| --- | --- | --- | --- |
| PUT | `/api/v1/members/{id}` | 204, with no body | `updateMember` |

The request body uses the same `NewMember` schema as `addMember`. The path parameter `id` is the member's Koha patron number and follows the same validation rule as in `getMember`. The edit page reads the member's record with `getMember`, and reads the two lists with `listMemberTypes` and `listMemberGroups` (brief 003).

This feature adds no new error code and no new error text. It reuses the public error codes, titles, and detail messages of `addMember` and `getMember` (brief 003, part 3):

- 400: `members.invalid_request`, every `members.invalid_*` field code, and `members.invalid_identifier`.
- 404: `members.not_found`.
- 409: `members.ic_already_registered`.
- 500, 502, and 503: the masked server failures.

**Koha operations.** The backend calls Koha in the following order. Each call has its own timeout of 10 seconds (brief 001).

| Order | Koha operation | Read or write |
| --- | --- | --- |
| 1 | `GET /patron_categories` (`listPatronCategories`), as in brief 003 | Read |
| 2 | `GET /authorised_value_categories/Bsort1/authorised_values` (`listAuthorisedValues`), as in brief 003 | Read |
| 3 | `GET /patrons/{patron_id}` (`getPatron`), as in brief 003 | Read |
| 4 | `PUT /patrons/{patron_id}` (`updatePatron`). The coder adds this operation to `contracts/patrons.openapi.json` as rule `EX-002` specifies. | Write |

**Patron data and logging.** The request contains the member's complete record, as an add request does. No log entry may contain any field of the request, any field of the member's record, or the text of Koha's `error` property. The logging rules of brief 003, part 3, apply without change. The operation name in the log is `members.update`.

**Rules the backend enforces:**

1. If the `id` is not valid under the rule of `getMember`, the backend responds with 400 and the code `members.invalid_identifier`, and does not call Koha.
2. The backend validates the request body exactly as brief 003, part 3, validates an add request. It uses the same whitespace trimming, the same IC normalization, the same field order, and the same error codes. It does not call Koha for this validation.
3. The member type and the group must exist in Koha's lists, as brief 003, part 3, specifies. Otherwise the backend responds with 400 and the code `members.invalid_member_type` or `members.invalid_group`, and writes nothing.
4. The backend then reads the patron from Koha. If Koha has no such patron, or the patron's category has the category type "Staff" (`S`), the backend responds with 404 and the code `members.not_found`, and writes nothing. This ensures that the service account can never be edited. Brief 006, rule 3, uses the same test.
5. The `PUT /patrons/{patron_id}` request body contains exactly the following fields:
   - every field of brief 003's mapping table except `userid`. An optional field that the request leaves empty is sent as `null`, so that Koha removes the old value;
   - `preferred_name`, set to the first name;
   - `extended_attributes`, containing exactly one entry, with `type` set to `IC` and `value` set to the normalized IC;
   - `library_id`, set to the patron's current library as read in rule 4.

   The body contains no `cardnumber`, no `userid`, and no other field, so that Koha keeps their current values. The serializer settings that brief 003 uses for the add request omit `null` values, so they cannot produce this body. The coder must build the body so that empty optional fields are sent as `null`. An ordinary unit test, which CI runs, must assert the exact body for a request that has no optional fields, including every `null` field.
6. The backend sends the `PUT` request once and never repeats it, not after a 401 response and not after a timeout (rule `EX-010`). After a 401 response, the backend discards the cached token, as it does for an add.
7. The backend translates Koha's response to the `PUT` request as follows. It reads only the status code and, for a 400 or 404 response, the `error_code`.

   | Koha's response | Response to the client |
   | --- | --- |
   | 200 or 204 | 204 |
   | 400 with `error_code` `attribute_not_unique` | 409 with the code `members.ic_already_registered` |
   | 404 with `error_code` `not_found` | 404 with the code `members.not_found` |
   | The token cannot be obtained, or Koha responds with 401 or 403 | 500 |
   | Koha responds with 429 or any 5xx status, the connection fails, the response is cut off, or the timeout expires | 503 |
   | Any other response | 502 |

   The backend translates the responses of the two list requests and of the patron read in the same way as brief 003, part 3, specifies for `addMember` and `getMember`.

**Rules checked against the test Koha (`TS-013`).** Each check creates its own test members with the free member type, as the checks of brief 003 do, and deletes them at the end.

- **Rule 5.** After an edit that changes every field and empties every optional field, reading the member returns the new values, `null` for each emptied field, the unchanged card number, the new IC, and a `preferred_name` equal to the new first name.
- **Rule 7.** An edit that gives a member the IC of another member returns 409, and the member's record, including the first name, is unchanged.
- **Rule 4.** An edit of a Koha patron number that does not exist returns 404, and an edit of the service account returns 404.

## 4. Decisions

| Decision | Alternative rejected | Reason and consequence |
| --- | --- | --- |
| Changing a member's type does not charge an enrolment fee. Koha's system preference `FeeOnChangePatronCategory` must be turned off, and `koha-config.md` records this requirement. | Charge the new type's fee and record it as paid, as an add does; or do not allow the member type to be changed. | **Reason:** tundx decided this on 2026-12-08. Evidence from the test Koha (Koha 26.11, 2026-12-08): with the preference turned on, as it currently is in the test Koha, changing a member's type from `FREE` to `SPIKE` (fee 30) left the member owing 30, and nothing in Minioasis would show this debt. Koha's source code at `v26.11.00` (`Koha/Patron.pm`, `store`) confirms this behavior. **Consequence:** tundx must turn the preference off in the test Koha and in production Koha before the transfer. Until then, changing a member to a type with a fee leaves the member owing that fee. |
| The record and the IC are updated together in one `PUT` request. | Update the record with `PUT`, then update the IC with a separate request. | **Reason:** Koha's source code at `v26.11.00` (`Koha/REST/V1/Patrons.pm`, `update`) stores the record and its attributes in one database transaction. Evidence from the test Koha (2026-12-08): a `PUT` request with another member's IC returned 400 `attribute_not_unique`, and the new first name sent in the same request was not stored. **Consequence:** an edit is saved completely or not at all, so a partly saved record cannot occur. |
| Every form field is sent, and empty optional fields are sent as `null`. | Send only the changed fields. | **Reason:** Koha's `update` changes only the fields that the request body contains. Evidence from the test Koha (2026-12-08): sending `null` removed the email, the Chinese name, and the six address fields, while the card number and `userid`, which were not sent, kept their values. **Consequence:** a Note sent as `null` is stored as an empty string, which `getMember` already treats as no value (brief 003). |
| `preferred_name` is sent with the value of the first name. | Let Koha manage `preferred_name`. | **Reason:** Koha copies the first name into `preferred_name` only when `preferred_name` is empty. That is the case when a member is added, but not afterwards (Koha's source code at `v26.11.00`, `Koha/Patron.pm`, `store`). Evidence from the test Koha (2026-12-08): after a `PUT` that changed only `firstname`, `preferred_name` still contained the old first name; when `preferred_name` was sent with the new first name, it was updated. **Consequence:** Minioasis has no separate preferred name, so both fields always contain the first name. |
| Staff may repeat a save after a failure. | Tell staff to check the record before they save again. | **Reason:** the `PUT` request sets the same values again. Evidence from the test Koha (2026-12-08): the same `PUT` request sent twice returned 200 both times, and Koha did not treat the member's own IC as already used. **Consequence:** the failure message tells staff to save again. |
| The IC entry replaces all of the member's patron attributes. | Update only the IC attribute. | **Reason:** when the request body contains `extended_attributes`, Koha's `update` replaces the member's entire list of attributes (`Koha/REST/V1/Patrons.pm`, `update`). `koha-config.md` specifies `IC` as the only attribute type, so no other data is lost. **Consequence:** if tundx adds another attribute type in Koha later, an edit would delete its values, and this decision must be reviewed. |
| The backend reads the patron before it writes. | Write without reading the patron first. | **Reason:** staff could type the service account's patron number into the browser's address bar. Without the read, an edit could move the service account into a member type, and the service account would then appear in Find member as a member. The read also provides the patron's current library. **Consequence:** each save makes one additional read request to Koha. |
| If two edits of the same member overlap, the last save wins. | Detect that the record has changed since the page loaded it. | **Reason:** only one staff member uses Minioasis at a time (`CLAUDE.md`, section 2). **Consequence:** none in practice. |
| A successful save returns 204 with no body, and the member's page then reads the record again. | Return the updated record in the response. | **Reason:** `setMemberTypeLimits` (brief 004) responds in the same way, and the member's page already reads the record. **Consequence:** none. |
| The edit page shows "Loading…" until the record and the two lists have loaded. | Show the empty form immediately, as the add page does. | **Reason:** if staff saved an empty form by mistake, the member's record would be erased. **Consequence:** the form appears slightly later. |

**Not included in this feature:** changing the card number; renewing a membership with a renewal fee (staff can change Expiry Date by hand instead); deleting a member; editing a member directly from the Find member list; a history of changes. No new package is needed.

## 5. Failure and retry

- **One transaction.** Koha stores the whole edit in one transaction, so it holds either all of the changes or none of them (part 4).
- **Failure before the `PUT` request.** If a field is invalid, a list cannot be read, or the patron cannot be read, nothing is written to Koha.
- **Lost response to the `PUT` request.** If the connection fails, the response is cut off, the timeout expires, or Koha returns a 5xx status after it has committed the transaction, Koha may or may not hold the changes. Staff see the message of part 2, step 8, and choose "Save changes" again. The second request sets the same values (part 4), so no change can be applied twice, and no fee is involved.
- **Member deleted in Koha in the meantime.** The backend responds with 404, and nothing is written.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
