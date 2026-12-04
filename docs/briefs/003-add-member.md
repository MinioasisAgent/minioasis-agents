- **Access:** Level 1
- **Last Updated:** 2026-12-04

# 003 — Add member

- **Status:** draft
- **Changes data in Koha:** yes
- **Related:** `docs/briefs/001-get-item.md` (the Koha connection and the API error contract), `docs/briefs/002-staff-access-control.md` (who may call the API)

This is the first capability with a screen, and the first that writes to Koha. A library member is a Koha patron. A member type is a Koha patron category. A group is a value of Koha's patron field `statistics_1`.

## 1. Goal

Staff can add a library member in Minioasis, so that Koha holds the new patron with a card number, and staff do not open Koha to register a member.

## 2. What people do and see

1. Staff choose "Add member" in the sidebar. The page shows a form with these fields, in this order:

   | Field | Required | Input |
   | --- | --- | --- |
   | First name | yes | text |
   | Last name | yes | text |
   | Chinese name | no | text |
   | Date Enrolled | yes | date, filled in with today's date |
   | Expiry Date | yes | date |
   | Member type | yes | a list, loaded from Minioasis |
   | Group | yes | a list, loaded from Minioasis |
   | Gender | yes | Male or Female |
   | IC | yes | text |
   | Mobile | yes | text |
   | Email | no | text |
   | Address | no | text, several lines |
   | Note | no | text, several lines, with the hint "For library internal use" |

   The form has no field for the card number, because Koha generates it.
2. If one of the two lists cannot be loaded, the page shows the failure in place of the form, as step 8 describes it, and a "Try again" button that loads both lists again. If a list is empty, the page shows in place of the form "No member types are set up in Koha. Ask IT staff." or "No groups are set up in Koha. Ask IT staff." If both are empty, it shows the first.
3. Staff fill in the form and choose "Add member". The page does not send the form while a required field is empty: it marks the first empty required field with "This field is required." and gives it the keyboard focus. While Minioasis waits for the answer, the form cannot be changed and the button cannot be chosen, so that one click is one request.
4. **The member was added.** A panel above the form says "Member added", with the member's first name, last name, and card number. The form is emptied, and Date Enrolled shows today's date again.
5. **A field is not valid.** The panel shows the title and the detail of part 3 for the first field that is not valid, and that field has the keyboard focus. The form keeps what staff typed.
6. **Another member already has that IC.** The panel shows "IC already registered" and the detail of part 3. The form keeps what staff typed.
7. **A server failure, or no usable answer, after "Add member".** The panel shows the failure as step 8 describes it, and below it: "The member may have been added. Choose Add member again. If the answer is then IC already registered, a member with this IC is in Koha. Ask IT staff to check that record." The form keeps what staff typed (part 8).
8. **How a failure is shown,** on this page and for all three requests:
   - A masked server failure (500, 502, 503 as Problem Details) shows "Internal error" with the trace identifier.
   - Any other Problem Details answer, such as the two 403 answers of brief 002, shows its title and its detail.
   - No answer at all, or an answer that is not Problem Details, such as nginx's own 502 or 504, shows "No answer from Minioasis" and "Check the connection and try again.", without a trace identifier.
9. When the sign-in has ended, the rule of `FE-004` applies, as on every page.

## 3. The API

| Method | Route | Success | Operation in `contracts/minioasis.openapi.json` |
| --- | --- | --- | --- |
| POST | `/api/v1/members` | 201 | `addMember` |
| GET | `/api/v1/member-types` | 200 | `listMemberTypes` |
| GET | `/api/v1/member-groups` | 200 | `listMemberGroups` |

The requests, the response fields, and their types are written only in the contract. This pull request changes the contract too (`docs/process.md`, section 3).

- `GET /api/v1/member-types` answers with every patron category that Koha's list returns, each with its code and its name.
- `GET /api/v1/member-groups` answers with every authorised value of Koha's category `Bsort1` that Koha's list returns, each with its code and its description.
- Koha limits both lists to what the library of its service account may use. An entry whose name or description is `null` or empty gets its code as its name. Each list is ordered by name, compared without regard to letter case by ordinal comparison, and entries with equal names are ordered by code, by ordinal comparison.
- `POST /api/v1/members` takes the fields of the form and answers with the new member's Koha number, card number, first name, and last name.

**What makes a field valid.** Minioasis first removes the white space around these ten fields: First name, Last name, Chinese name, Member type, Group, IC, Mobile, Email, Address, and Note. White space is every character with the Unicode property White_Space, which is what .NET's `string.Trim()` removes. The two dates and the gender are compared exactly, so ` male ` is not valid. A character is one UTF-16 code unit, as .NET counts the length of a string. An optional field that is missing, `null`, or then empty counts as absent. Minioasis checks the fields in the order of the table, without a call to Koha, and answers with the first failure. Koha itself checks none of these (part 4).

| Field | Valid when | Public code when not |
| --- | --- | --- |
| The body | The content type is `application/json`, and the body is a JSON object. | `members.invalid_request` |
| First name | 1 to 35 characters | `members.invalid_first_name` |
| Last name | 1 to 35 characters | `members.invalid_last_name` |
| Chinese name | absent, or 1 to 100 characters | `members.invalid_chinese_name` |
| Date Enrolled | a calendar date written as `YYYY-MM-DD` | `members.invalid_date_enrolled` |
| Expiry Date | a calendar date written as `YYYY-MM-DD`, later than Date Enrolled | `members.invalid_expiry_date` |
| Member type | 1 to 10 characters | `members.invalid_member_type` |
| Group | 1 to 80 characters | `members.invalid_group` |
| Gender | `male` or `female` | `members.invalid_gender` |
| IC | After every space (U+0020) and hyphen (U+002D) in it is removed and its letters are made upper case, it has 1 to 32 characters, and each is an ASCII letter or digit. Any other character, such as a non-breaking space, makes it invalid. | `members.invalid_ic` |
| Mobile | 1 to 32 characters | `members.invalid_mobile` |
| Email | absent, or at most 254 characters with no white space and exactly one `@`, which is neither the first nor the last character | `members.invalid_email` |
| Address | absent, or 1 to 255 characters | `members.invalid_address` |
| Note | absent, or 1 to 1000 characters | `members.invalid_note` |

A field with the wrong JSON type, and a required field that is missing or `null`, is not valid.

Only when every field has passed these checks does Minioasis call Koha. It reads the member types, and answers `members.invalid_member_type` when no entry has exactly that code. It then reads the groups, and answers `members.invalid_group` when no entry has exactly that code. Both comparisons are exact and distinguish letter case. Then it creates the patron. Each of the three calls to Koha has its own deadline of 10 seconds (brief 001), so an add can take about 30 seconds before it fails.

| Situation | HTTP status | Public code | Title / detail shown to staff |
| --- | --- | --- | --- |
| The content type is not `application/json`, or the body is not a JSON object | 400 | `members.invalid_request` | "Invalid request" / "The request must be a JSON object." |
| First name | 400 | `members.invalid_first_name` | "Invalid first name" / "The first name must have from 1 to 35 characters." |
| Last name | 400 | `members.invalid_last_name` | "Invalid last name" / "The last name must have from 1 to 35 characters." |
| Chinese name | 400 | `members.invalid_chinese_name` | "Invalid Chinese name" / "The Chinese name must have at most 100 characters." |
| Date Enrolled | 400 | `members.invalid_date_enrolled` | "Invalid Date Enrolled" / "Date Enrolled must be a valid date." |
| Expiry Date | 400 | `members.invalid_expiry_date` | "Invalid Expiry Date" / "Expiry Date must be a valid date later than Date Enrolled." |
| Member type | 400 | `members.invalid_member_type` | "Invalid member type" / "Choose a member type from the list." |
| Group | 400 | `members.invalid_group` | "Invalid group" / "Choose a group from the list." |
| Gender | 400 | `members.invalid_gender` | "Invalid gender" / "Choose Male or Female." |
| IC | 400 | `members.invalid_ic` | "Invalid IC" / "The IC must have from 1 to 32 letters and digits." |
| Mobile | 400 | `members.invalid_mobile` | "Invalid mobile number" / "The mobile number must have from 1 to 32 characters." |
| Email | 400 | `members.invalid_email` | "Invalid email" / "The email must be a valid email address." |
| Address | 400 | `members.invalid_address` | "Invalid address" / "The address must have at most 255 characters." |
| Note | 400 | `members.invalid_note` | "Invalid note" / "The note must have at most 1000 characters." |
| Another patron in Koha already has that IC | 409 | `members.ic_already_registered` | "IC already registered" / "Another member already has this IC." |
| Minioasis cannot authenticate to Koha | 500 | `internal_error` | "Internal error", no detail |
| Koha's answer cannot be used | 502 | `internal_error` | "Internal error", no detail |
| Koha is unavailable | 503 | `internal_error` | "Internal error", no detail |

The answers of brief 002 (401, the two 403 answers, and its 503) and the 404 and 405 of brief 001 apply to the three routes unchanged. The two list routes have only the three masked failures of their own.

**The 409 is a new error category.** `ER-004` has no status for a request that is valid and cannot be carried out in the record's present state. This pull request adds the row "Conflict: the request is valid and cannot be carried out in the present state of the records", with the status 409, to `ER-004` in `docs/best-practices/errors.md`.

**Internal codes, logged only:** the three `koha.*` codes and `system.unexpected` of brief 001. The operation names in the log are `members.add`, `members.list_types`, and `members.list_groups`.

**How Koha's answers are translated** (`ER-010`), for `POST /patrons`:

| Koha's answer | Internal outcome | Status the client gets |
| --- | --- | --- |
| 201 with a positive `patron_id`, a `cardnumber` that is not empty, and `firstname` and `surname` as strings | Added | 201 |
| 400 whose JSON body has `error_code` `attribute_not_unique` | IC already registered | 409 |
| A token cannot be obtained; 401; 403 | Authentication failed | 500 |
| 429; any 5xx; a connection failure; a response that is cut off; the deadline expires | Unavailable | 503 |
| Any 3xx; any other status, including every other 400 and every 409; a 201 without a positive `patron_id`, with a `cardnumber` that is `null` or empty, or without `firstname` or `surname` as a string; a body that cannot be read | Invalid response | 502 |

For the two list requests: a 200 with a JSON array is the list, and every other answer is translated as the last three rows say. An entry without a code that is a string of at least 1 character is an invalid response.

**Koha operations**

| Operation | Read or write | Focused contract |
| --- | --- | --- |
| `POST /patrons` (`addPatron`), with the header `x-confirm-not-duplicate: 1` | write | `contracts/patrons.openapi.json` |
| `GET /patron_categories` (`listPatronCategories`), with `_per_page=-1` and without a request body | read | `contracts/patron_categories.openapi.json` |
| `GET /authorised_value_categories/Bsort1/authorised_values` (`listAuthorisedValues`), with `_per_page=-1` and without a request body | read | `contracts/authorised_values.openapi.json` |

What Minioasis sends to Koha in `POST /patrons`:

| Form field | Koha field |
| --- | --- |
| First name, Last name | `firstname`, `surname` |
| Chinese name | `other_name` |
| Date Enrolled, Expiry Date | `date_enrolled`, `expiry_date` |
| Member type | `category_id` |
| Group | `statistics_1` |
| Gender | `gender`: `M` for Male, `F` for Female |
| IC, as normalized above | `extended_attributes`, one entry with `type` `IC` |
| Mobile | `phone` |
| Email, Address, Note | `email`, `address`, `staff_notes` |
| (the setting below) | `library_id` |

The body holds these fields and no other. Minioasis sends no `cardnumber` and no `x-koha-override`. The answer of `POST /api/v1/members` takes the first name and the last name from Koha's answer, because Koha's preference `uppercasesurnames` can change the last name.

**What else Koha does when it creates a patron** (Koha's source at `v26.11.00`, `Koha/Patron.pm`, `store`, and `Koha/REST/V1/Patrons.pm`, `add`). Minioasis neither causes nor prevents these, and shows nothing about them:

- Koha charges the enrolment fee of the patron category, if the category has one.
- Koha generates a `userid` from the names, sets the category's default messaging preferences, and sends a notice to the library when the preference `EmailPatronRegistrations` is on.
- Koha passes the note through its HTML scrubber. Test Koha, 26.11, 2026-12-04: the note `a < b` was stored as `a &lt; b`.

**The request body of the two lists.** In the official contract, both list operations carry a request body. The two focused contracts leave that body out, so that the generated clients send a GET without a body, as `EX-002` allows since this pull request. That is the only difference from the official contract, and each focused contract states it in its description.

**Configuration:** `MINIOASIS_KOHA_LIBRARY_ID`, the code of the library in Koha that every new member belongs to. It is required, and has 1 to 10 characters. The backend refuses to start without a valid value, as brief 001 describes for the other Koha settings. `docs/running.md` gains the setting.

**What Koha must hold before this capability works.** IT staff set these in Koha's own administration, in the test Koha and in production Koha. Minioasis cannot set them, because Koha's REST API has no route for them.

1. The service account has the permission `borrowers: edit_borrowers`, beside `catalogue` (see "Security").
2. The system preference `autoMemberNum` is on, so that Koha generates each card number.
3. A patron attribute type with the code `IC` exists, with "unique identifier" on and "repeatable" off.
4. The authorised value category `Bsort1` holds the groups, for example `FAMILY` "Family" and `SINGLE` "Single".
5. The patron categories are the member types, for example "3-book member" and "5-book member". Brief 004 will let staff manage them in Minioasis.

**Security**

- **Who may call it:** only the staff member of brief 002. Nothing is added.
- **The service account's permission in Koha grows.** Brief 001 needed only `catalogue`. `addPatron` needs `borrowers: edit_borrowers` (the official contract), and Koha has no narrower permission that only creates. With it, the account can also read and change every patron through Koha's API. The consequence is that leaked Koha credentials expose all patron data, so the credentials need the care of brief 001 all the more. Minioasis itself still calls only the operations that briefs list.
- **Patron data returned:** for the new member only, the Koha number, the card number, the first name, and the last name. No route of this brief reads a patron.
- **Logging.** No log line holds any field of the request: no name, IC, mobile number, email, address, note, or date. No log line holds the text of Koha's `error` property, because Koha's message about an attribute that is not unique can repeat the IC. A log line may hold the trace identifier, the operation name, Koha's status, Koha's `error_code`, the name of the field that was not valid, and, after success, the new patron's Koha number.

## 4. Decisions

**Made by the maintainer**

| Decision | Reason | Date |
| --- | --- | --- |
| Add member is the first staff capability. Check-in, which was chosen on 2026-12-03, is set aside. | The maintainer's choice. | 2026-12-04 |
| This brief adds a member only. Editing, viewing, searching, and deleting are left out. | The first version stays small. | 2026-12-04 |
| The form's fields and which are optional, as part 2 lists them. The labels are "Date Enrolled", "Expiry Date", and, for the generated number, "Card Number". | The fields of the library's present system. | 2026-12-04 |
| The English name is stored as first name and last name. The Chinese name is stored whole, in one field. | A proper way to store an English name; a Chinese name is not split. | 2026-12-04 |
| The form has no "State" field. | Koha has no active or inactive flag for a patron. Koha derives "expired" from the Expiry Date. | 2026-12-04 |
| Koha generates the card number. | The numbers stay incremental, and one system owns the counter. | 2026-12-04 |
| Minioasis always tells Koha that the patron is not a duplicate, and a unique IC stops a real duplicate. | Two members can have the same name. | 2026-12-04 |
| The group is stored in `statistics_1`, with the values of `Bsort1`. The IC is stored as a unique patron attribute and is never logged. IT staff create both settings in Koha. | Koha has no group for an individual patron and no IC field. | 2026-12-04 |
| One setting names the library, because the library has one branch. | The maintainer's library. | 2026-12-04 |
| Staff will manage member types in Minioasis, so that only IT staff use Koha. That is brief 004, built after this one. This brief only reads the member types. | The maintainer's goal for Minioasis. | 2026-12-04 |

**Made by the agent**

| Decision | Alternative rejected | Reason and evidence |
| --- | --- | --- |
| Minioasis validates every field itself, and the backend is the one owner of these rules. | Rely on Koha's validation. | Test Koha, 26.11, 2026-12-04: Koha answered 201 and stored `email` `not-an-email`, `gender` `X`, and an `expiry_date` of 2025-01-01 with a `date_enrolled` of 2026-12-04. An earlier request stored a `statistics_1` value although `Bsort1` holds no value. So Koha checks none of them. |
| The member type and the group are checked against Koha's lists before the patron is created. | Translate Koha's 400 for an unknown category. Or trust the form. | Koha's 400 for an unknown category has no `error_code`, only the English text "Given category_id does not exist" (test Koha, 26.11, 2026-12-04), and matching a text is fragile. Koha does not check `statistics_1` at all. The consequence is two read requests before each create. |
| A duplicate IC is recognized by Koha's answer 400 with `error_code` `attribute_not_unique`. Minioasis does not search for the IC first. | Search Koha for the IC, then create. | A search followed by a create lets two requests with the same IC both pass. Koha's source at `v26.11.00`, `Koha/REST/V1/Patrons.pm`, `add`: the patron and its attributes are stored in one database transaction, and a violated unique attribute is answered with 400 `attribute_not_unique`. Test Koha, 26.11, 2026-12-04: a create with an attribute type that does not exist answered 400 `invalid_attribute_type`, and a search then found no patron, so the transaction was rolled back. Koha's own check is also a count followed by an insert (`Koha/Patron/Attribute.pm`, `store` and `unique_ok`), and the table `borrower_attributes` has no unique key. So Koha stops a duplicate IC between requests that follow each other, and not between two requests that overlap. A search by Minioasis would not close that gap either. The unique case itself has not been seen (see "Least sure of"). |
| Koha's service account gets the permission `borrowers: edit_borrowers`. | A second service account for writes. | Koha's contract requires that permission for `addPatron`, and Koha has no permission that only creates a patron. A second account would hold the same permission, so it would protect nothing more. The consequence is stated under "Security" in part 3. Test Koha, 26.11, 2026-12-04: the service account there created and deleted patrons. |
| The code of the patron attribute type is fixed: `IC`. | A setting for the code. | IT staff create the type for Minioasis, so nothing forces another code, and a setting could only be wrong. |
| The IC is stored without spaces and hyphens, and with upper-case letters. Its format is not checked further. | Store what staff typed. Or accept only the 12 digits of a Malaysian identity card number. | Koha compares the attribute's text, so "900101-01-1234" and "900101011234" would count as two members. A member from another country has a passport number, which has letters. |
| The mobile number goes into Koha's `phone`, which is the patron's primary phone. Its format is not checked. | Koha's `mobile`, or `sms_number`. | Koha's contract describes `mobile` as the "other phone", and `sms_number` is used only for text message notices, which the library has not asked for. Test Koha, 26.11, 2026-12-04: `phone` was stored. |
| The Chinese name is stored in Koha's `other_name`. | `middle_name`, or a patron attribute. | Koha's staff interface shows and searches `other_name` as "Other name". A middle name is part of the Western name, and an attribute is not shown with the name. Test Koha, 26.11, 2026-12-04: Chinese text was stored and returned unchanged. |
| The note is stored in Koha's `staff_notes`. | `opac_notes`. | The note is for the library's internal use, and Koha shows `opac_notes` to the member in the public catalogue. Test Koha, 26.11, 2026-12-04: `staff_notes` was stored. |
| The whole address, with its line breaks, is stored in Koha's `address`, which is the first address line. | Split it into `address`, `address2`, `city`, and `postal_code`. | The maintainer's form has one address field, and a split would have to guess which part is the city. Test Koha, 26.11, 2026-12-04: an address with line breaks was stored and returned unchanged. The consequence is that Koha's own city and postal code fields stay empty. |
| The limits on length in part 3. The first name and the last name have at most 35 characters each. | No limits. Or 100 characters for a name. | Koha's contract gives these fields no maximum, and an API without limits accepts a body of any size. Koha builds the `userid` from the two names and keeps 75 characters. Test Koha, 26.11, 2026-12-04: two patrons whose names had 40 letters each got the same cut `userid`, and the second create answered 409 with `conflict` `userid`. With 35 characters each, the `userid` is never cut. The member type's limit of 10 and the group's limit of 80 are the lengths of Koha's columns. The other values are the agent's, for the maintainer to accept. |
| One public code for each field, and the answer names the first field that is not valid. | One code with a list of all the fields that are not valid. | A list would add a property to Problem Details, which `ER-005` fixes at `code` and `traceId`. The form already stops an empty required field, so staff rarely see more than one failure. |
| A valid request that cannot be carried out in the present state of the records is a new error category, "Conflict", with status 409. | Reuse 400. | RFC 9110, section 15.5.10: 409 is for a request that conflicts with the present state of the resource. Every field of the request is valid, so 400 is wrong. Later capabilities, such as check-in, need the same category. |
| A 201 without a card number is an invalid response (502), although Koha has then created the patron. | Answer 201 with no card number. | It happens only when `autoMemberNum` is off, which is a setup mistake. Test Koha, 26.11, 2026-12-04, with the preference off: `cardnumber` was `null`. A member without a card number cannot borrow, so staff must not be told that all is well. The log holds the cause. |
| Minioasis sends no `x-koha-override`. Koha's own preferences decide whether a welcome email is sent. | Always suppress the welcome email. | Koha's source, `add`: the email is sent only when the preference `AutoEmailNewUser` is on and the patron has an email address. That is the library's setting in Koha, and Minioasis has no reason to override it. |
| The create request is sent one time. It is never sent again, not after a 401 and not after a timeout. After a 401 on it, the cached token is discarded, so that the next request gets a new one. | Retry after a 401, as for a GET. Or keep the token after a 401 on a write, as the code does today. | `EX-010`. Today `KohaBearerHandler` discards the token only after a 401 on a GET, so a token that Koha has revoked would fail every create until a GET happened. |
| The two list requests are sent without a request body, and their focused contracts leave the body out. This pull request amends `EX-002` to allow that for a GET operation. | An exception to `EX-002` for each contract. Or send the body `{}`, as the official contract allows. | 118 of the 193 GET operations of the official contract carry such a body, so an exception would be needed again and again, and `docs/best-practices/README.md` says to change the rule then. RFC 9110, section 9.3.1: content in a GET request has no defined meaning, and a proxy may reject the request. Test Koha, 26.11, 2026-12-04: both lists answered 200 without a body, and 400 with the body `null`, which the generated client would send. |
| A request whose content type is not `application/json` is answered 400 `members.invalid_request`. | 415. | The contract then needs no further status, and staff never see this failure, because the frontend always sends JSON. |
| The two lists are read with `_per_page=-1`, which returns every entry. | Koha's default page of 20. | A library with more than 20 groups would lose some without a sign. Test Koha, 26.11, 2026-12-04: both requests answered 200 with `_per_page=-1`. |
| Every patron category is a member type. | Leave out some categories, for example those of Koha's type "Staff". | Which categories are member types is a rule of brief 004. Until then, the list shows what Koha holds. The consequence is that the category of Koha's service account is in the list. |
| The routes, the public codes, and the text of part 3. "Member" is the word in the API and on the screen, and "patron" is Koha's word. | None. | The wording is the agent's, for the maintainer to accept with this brief (`ER-003`). |

**Needs your decision**

None.

**Least sure of**

- **The card number.** Koha's source at `v26.11.00`, `Koha/Patron.pm`, `fixup_cardnumber`: the new number is 1 more than the larger of Koha's counter and the highest card number that consists of digits only. A card number that holds a letter is ignored. The number is computed as a number, so a card number `0001043` is followed by `1044`, without the zeros. So the numbering continues the present system's sequence only if the present card numbers are digits only, without leading zeros or a prefix, and are in Koha before the first member is added. The test Koha has `autoMemberNum` off, so this has not been seen there.
- **The duplicate IC.** The answer 400 `attribute_not_unique` rests on Koha's source alone, because the test Koha has no attribute type `IC` yet. Two creates with the same IC that overlap can both succeed (part 8). The check also depends on the type `IC` being set to unique in each Koha, which Minioasis cannot read, and on the present members being in Koha with their IC in the same form: upper case, without spaces or hyphens.
- **A lost answer.** After a server failure, staff can find out that the member was added (part 8), and cannot see the card number in Minioasis until a capability that finds a member exists. Until then IT staff read it in Koha.

## 5. Not included

- **Managing member types.** Brief 004.
- **Finding, viewing, editing, renewing, and deleting a member.** Each is a later brief. Finding a member is the natural next one, because of the lost answer (part 8).
- **Enrolment fees.** Koha charges the fee of a category that has one, and Minioasis does not show it.
- **Managing groups.** IT staff keep the values of `Bsort1` in Koha.
- **A "State" field.** Koha has none.
- **A sign-in for the member:** a password, the member portal, and the link to Telegram of the present system. Koha generates a `userid` and Minioasis ignores it.
- **A photo, a date of birth, a second address, and a guarantor.**
- **Printing a member card.**

## 6. Behaviors that must have a test

`[K]` marks a behavior that also has a check against the test Koha (`TS-013`). Each such check deletes the patron that it creates. The checks of behaviors 1, 9, 10, and 14 need the settings of part 3 in the test Koha. The calls that set a check up and clean it up are handwritten and exist only in the tests.

**Add member**

1. A valid request with every field returns 201 with the new member's Koha number, card number, first name, and last name. Koha then holds a patron with each field as the mapping of part 3 says, and a card number that Koha generated. `[K]`
2. A valid request without the four optional fields returns 201, and the request to Koha holds none of `other_name`, `email`, `address`, and `staff_notes`.
3. The request to Koha always has the header `x-confirm-not-duplicate: 1`, the `library_id` of the setting, and no `x-koha-override`. Its body holds no field other than those of the mapping of part 3: the test names `cardnumber`, `autorenew_checkouts`, and `check_previous_checkout`.
4. Each invalid field returns 400 with the code of its row in part 3, and Koha is not called. The test names, for each required text field: missing, `null`, a number, an empty string, three spaces, and one character more than the maximum. For each optional field: a number, and one character more than the maximum; an optional field that is missing, `null`, or three spaces is absent, not invalid. For the dates: `2026-02-30`, `04/12/2026`, and an Expiry Date equal to Date Enrolled. For the gender: `M` and `other`. For the IC: `900101-01-123!` and 33 letters. For the email: `a`, `@a`, `a@`, `a@b@c`, and `a b@c`. For the IC also: a non-breaking space inside it. For the body: no body, `[]`, text that is not JSON, and the content type `text/plain`.
5. When two fields are not valid, the answer names the one that is earlier in the table of part 3. An unknown member type together with the gender `x` returns `members.invalid_gender`, and Koha is not called.
6. White space around each of the ten fields that part 3 names is removed before the field is checked and sent: the first name `"  Mei Ling  "` is sent to Koha as `Mei Ling`, and a member type with a space on each side is found in Koha's list. The gender `" male "` and the date `" 2026-12-04"` return 400. The IC `900101-01-1234` and the IC `s 1234567 a` are sent to Koha as `900101011234` and `S1234567A`.
7. A member type that is not in Koha's list returns 400 `members.invalid_member_type`, and the groups are not read. A group that is not in Koha's list returns 400 `members.invalid_group`. A code that differs from Koha's only in letter case is not in the list. In every case `POST /patrons` is not sent.
8. Each Koha answer in the translation table of part 3 gives the outcome and the status in its row. The test names: 400 `attribute_not_unique`; 401; 403; 429, 500, 503, a connection failure, a cut-off response, the deadline expiring; 301, a 400 without `error_code`, a 400 with `invalid_attribute_type`, 404, 409, a 201 with `cardnumber` `null`, a 201 with an empty `cardnumber`, a 201 without `patron_id`, a 201 without `surname`, an unreadable body. A 201 whose `self_renewal_available` is the number 0, as the test Koha sends it, is "Added". A 201 whose `surname` is `TAN` for the request's `Tan` returns the last name `TAN`.
9. A request with the IC of an existing patron returns 409 `members.ic_already_registered`, and Koha holds no second patron. `[K]`
10. Two members with the same first name and last name, each of 35 characters, and different ICs are both added. `[K]`
11. The create request is sent exactly one time for each of: a 401, a 503, a connection failure, and an expired deadline. After the 401, the cached token is discarded, and the next request to Koha asks for a new token.
12. A failure of either list request during a create gives the status of its row, and `POST /patrons` is not sent.

**The lists**

13. The member types are the entries of Koha's list, each with its code and name. The request to Koha carries `_per_page=-1` and no body. `[K]`
14. The groups are the entries of Koha's list for `Bsort1`, each with its code and description. The request to Koha carries `_per_page=-1` and no body. `[K]`
15. Each failure answer of Koha gives the status that the last three rows of the translation table say, for both lists: 401, 403, 429, 500, 503, a connection failure, the deadline expiring, 301, 404, a body that is not an array, an entry without a code.

**Configuration, errors, and logging**

16. The backend refuses to start when `MINIOASIS_KOHA_LIBRARY_ID` is missing, empty, or longer than 10 characters.
17. The category "Conflict" gives 409, in the shape of brief 001, behavior 19. The backend refuses to start when a definition of this category has no message (`ER-011`).
18. No log line holds a value of any request field or the text of Koha's `error` property, on the success path of behavior 1 and on each failure path of behaviors 4, 8, and 9. The log line of a failure holds the operation name of part 3.
19. When Koha's list is empty, each list route returns 200 with an empty list.
20. Each list is ordered as part 3 says: the names `adult`, `Zebra`, and `Adult` with the codes `B`, `C`, and `A` come out in the order of the codes `A`, `B`, `C`. An entry whose name is `null` or empty has its code as its name.

## 7. How it will be built

Three layers, as `docs/best-practices/architecture.md` describes, in a new feature folder `Members` in each project. Application holds the three use cases, the field rules, the gateway interfaces, the result and outcome types, the error definitions, and the new category. Api holds the three endpoints, the 409 row in the one mapper, and the new messages in `errors.en.json`. Koha holds the three focused contracts, their generated clients, the adapters that translate Koha's answers, and the new setting with its startup check.

`KohaBearerHandler` changes as behavior 11 says.

Three points need handwritten code beside the generated clients (a spike with NSwag 14.7.1 on 2026-12-04 showed each):

- **The create request.** The generated `Patron` type would also send properties with default values, such as `autorenew_checkouts: false`, and the test Koha stored that value. The adapter makes sure that the body holds only the fields of the mapping (behavior 3), by the serializer settings of the generated client, which can leave out a property that was not set. This has not been tried. If it cannot produce exactly that body, the coder stops and reports, as `docs/process.md`, section 6, says.
- **The create answer.** The generated method returns an untyped object, and the test Koha's answer holds `"self_renewal_available": 0` where Koha's contract says boolean, so a read into the generated type fails. The adapter reads only `patron_id`, `cardnumber`, `firstname`, and `surname` from the answer.
- **The order of the checks.** Api reports a field with the wrong JSON type to Application as a field that is not valid, so that Application alone applies the order of part 3 (`CD-002`).

| Component and project | Package | Version (backend only) | Why |
| --- | --- | --- | --- |
| — | none | — | The capability needs no new package in either component. |

- **Backend:** `Minioasis.Application/Members/`, `Minioasis.Api/Members/`, `Minioasis.Koha/Members/`, the generated clients in `Minioasis.Koha/Generated/Patrons/`, `Minioasis.Koha/Generated/PatronCategories/`, and `Minioasis.Koha/Generated/AuthorisedValues/`, the mapper and `errors.en.json` in Api, `KohaBearerHandler`, the Koha options, and the tests in the three test projects. The test Koha checks are in `Minioasis.Koha.Tests/TestKoha/`.
- **Frontend:** a page for the route `/members/new`, the sidebar entry "Add member", and the shadcn/ui components that the form needs, copied in as `FE-001` describes. The page calls the three operations through the one API client and holds the form and the panel in React state.
- **Contracts:** `contracts/patrons.openapi.json` with `addPatron`, `contracts/patron_categories.openapi.json` with `listPatronCategories`, and `contracts/authorised_values.openapi.json` with `listAuthorisedValues`, each copied faithfully from the official contract (`EX-002`), without the request body of the two lists, as part 3 says. Generation (`EX-003`), in `backend/`: `dotnet nswag run nswag.json /variables:Contract=patrons,Feature=Patrons,FeatureSingular=Patron`, `dotnet nswag run nswag.json /variables:Contract=patron_categories,Feature=PatronCategories,FeatureSingular=PatronCategory`, and `dotnet nswag run nswag.json /variables:Contract=authorised_values,Feature=AuthorisedValues,FeatureSingular=AuthorisedValue`.
- **Documentation:** `docs/running.md` gains `MINIOASIS_KOHA_LIBRARY_ID` and the five things that Koha must hold, as part 3 lists them.

## 8. Failure and retry

- **The create request is sent to Koha one time** (`EX-010`). Minioasis never repeats it.
- **A list request fails, or Koha itself refuses or fails** (401, 403, 429, Koha's own 500). Staff see "Internal error". Nothing changed in Koha. A 502 or 504 from a proxy in front of Koha is different: Koha may have created the patron.
- **The answer is lost** between Koha and Minioasis (a connection failure, a cut-off response, or the 10 second deadline of brief 001), or between Minioasis and the browser (part 2, step 8, third case). Koha may or may not have created the patron.
- **Koha answers 400, 404, or 409 to the create** (502). Staff see "Internal error". Koha's transaction created nothing.
- **Koha answers 201, and Minioasis cannot use the answer** (502). Staff see "Internal error". The patron exists. When the cause is that `autoMemberNum` is off, the patron has no card number, and IT staff correct the setting and the patron in Koha.
- **Koha stores all of a patron or nothing.** The patron and its IC are stored in one database transaction (part 4), so no patron exists without its IC.
- **Repeating.** The form keeps what staff typed, and staff choose "Add member" again. If the first request created the patron and has finished, the IC is taken, and the answer is "IC already registered": nothing is created twice. If the first request created nothing, the member is added now.
- **The limit of that protection.** Koha's check for a unique IC is a count followed by an insert (part 4). If staff repeat the request while Koha still works on the first one, which can happen after the 10 second deadline, both can succeed, and Koha then holds the member twice. No test has shown whether Koha's lock on the card number counter prevents this. IT staff would remove the second record in Koha.
- **What "IC already registered" after a failure means.** A patron with this IC is in Koha. It is the member that the first request added, or an earlier record with the same IC, for example after a typing mistake. Minioasis cannot show that record (part 4, "Least sure of"), so staff ask IT staff to check it in Koha and to read its card number.

## Acceptance

<Added at transfer.>
