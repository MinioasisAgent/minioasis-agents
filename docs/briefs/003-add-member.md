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
2. If one of the two lists cannot be loaded, the page shows "Internal error" with the trace identifier in place of the form, and a "Try again" button that loads both lists again.
3. Staff fill in the form and choose "Add member". The page does not send the form while a required field is empty. While Minioasis waits for the answer, the form cannot be changed and the button cannot be chosen, so that one click is one request.
4. **The member was added.** A panel above the form says "Member added", with the member's first name, last name, and card number. The form is emptied, and Date Enrolled shows today's date again.
5. **A field is not valid.** The panel shows the title and the detail of part 3 for the first field that is not valid, and that field has the keyboard focus. The form keeps what staff typed.
6. **Another member already has that IC.** The panel shows "IC already registered" and the detail of part 3. The form keeps what staff typed.
7. **A server failure.** The panel shows "Internal error" with the trace identifier, and below it: "The member may have been added. Choose Add member again. If the answer is IC already registered, the member was added." The form keeps what staff typed (part 8).
8. When the sign-in has ended, the rule of `FE-004` applies, as on every page.

## 3. The API

| Method | Route | Success | Operation in `contracts/minioasis.openapi.json` |
| --- | --- | --- | --- |
| POST | `/api/v1/members` | 201 | `addMember` |
| GET | `/api/v1/member-types` | 200 | `listMemberTypes` |
| GET | `/api/v1/member-groups` | 200 | `listMemberGroups` |

The requests, the response fields, and their types are written only in the contract. This pull request changes the contract too (`docs/process.md`, section 3).

- `GET /api/v1/member-types` answers with every patron category that Koha holds, each with its code and its name, in the order of the names.
- `GET /api/v1/member-groups` answers with every authorised value of Koha's category `Bsort1`, each with its code and its description, in the order of the descriptions.
- `POST /api/v1/members` takes the fields of the form and answers with the new member's Koha number, card number, first name, and last name.

**What makes a field valid.** Minioasis removes the white space around every text field first. An optional field that is then empty counts as absent. Minioasis checks the fields in the order of the table, and answers with the first failure. Koha itself checks none of these (part 4).

| Field | Valid when | Public code when not |
| --- | --- | --- |
| The body | It is a JSON object. | `members.invalid_request` |
| First name | 1 to 100 characters | `members.invalid_first_name` |
| Last name | 1 to 100 characters | `members.invalid_last_name` |
| Chinese name | absent, or 1 to 100 characters | `members.invalid_chinese_name` |
| Date Enrolled | a calendar date written as `YYYY-MM-DD` | `members.invalid_date_enrolled` |
| Expiry Date | a calendar date written as `YYYY-MM-DD`, later than Date Enrolled | `members.invalid_expiry_date` |
| Member type | the code of a patron category that Koha holds | `members.invalid_member_type` |
| Group | the code of an authorised value of `Bsort1` that Koha holds | `members.invalid_group` |
| Gender | `male` or `female` | `members.invalid_gender` |
| IC | After its spaces and hyphens are removed and its letters are made upper case, it has 1 to 32 characters, and each is an ASCII letter or digit. | `members.invalid_ic` |
| Mobile | 1 to 32 characters | `members.invalid_mobile` |
| Email | absent, or at most 254 characters with no white space and exactly one `@`, which is neither the first nor the last character | `members.invalid_email` |
| Address | absent, or 1 to 255 characters | `members.invalid_address` |
| Note | absent, or 1 to 1000 characters | `members.invalid_note` |

A field with the wrong JSON type, and a required field that is missing or `null`, is not valid. Minioasis calls Koha only after every other field is valid: it then reads the member types and the groups, checks the member type and the group against them, and creates the patron.

| Situation | HTTP status | Public code | Title / detail shown to staff |
| --- | --- | --- | --- |
| The body is not a JSON object | 400 | `members.invalid_request` | "Invalid request" / "The request must be a JSON object." |
| First name | 400 | `members.invalid_first_name` | "Invalid first name" / "The first name must have from 1 to 100 characters." |
| Last name | 400 | `members.invalid_last_name` | "Invalid last name" / "The last name must have from 1 to 100 characters." |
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
| 201 with a positive `patron_id` and a `cardnumber` that is not empty | Added | 201 |
| 400 whose JSON body has `error_code` `attribute_not_unique` | IC already registered | 409 |
| A token cannot be obtained; 401; 403 | Authentication failed | 500 |
| 429; any 5xx; a connection failure; a response that is cut off; the deadline expires | Unavailable | 503 |
| Any 3xx; any other status, including every other 400 and every 409; a 201 without a positive `patron_id` or with a `cardnumber` that is `null` or empty; a body that cannot be read | Invalid response | 502 |

For the two list requests: a 200 with a JSON array is the list, and every other answer is translated as the last three rows say. An entry without a code is an invalid response.

**Koha operations**

| Operation | Read or write | Focused contract |
| --- | --- | --- |
| `POST /patrons` (`addPatron`), with the header `x-confirm-not-duplicate: 1` | write | `contracts/patrons.openapi.json` |
| `GET /patron_categories` (`listPatronCategories`), with `_per_page=-1` | read | `contracts/patron_categories.openapi.json` |
| `GET /authorised_value_categories/Bsort1/authorised_values` (`listAuthorisedValues`), with `_per_page=-1` | read | `contracts/authorised_values.openapi.json` |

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

Minioasis sends no `cardnumber` and no `x-koha-override`.

**Configuration:** `MINIOASIS_KOHA_LIBRARY_ID`, the code of the library in Koha that every new member belongs to. It is required, and has 1 to 10 characters. The backend refuses to start without a valid value, as brief 001 describes for the other Koha settings. `docs/running.md` gains the setting.

**What Koha must hold before this capability works.** IT staff set these in Koha's own administration, in the test Koha and in production Koha. Minioasis cannot set them, because Koha's REST API has no route for them.

1. The system preference `autoMemberNum` is on, so that Koha generates each card number.
2. A patron attribute type with the code `IC` exists, with "unique identifier" on and "repeatable" off.
3. The authorised value category `Bsort1` holds the groups, for example `FAMILY` "Family" and `SINGLE` "Single".
4. The patron categories are the member types, for example "3-book member" and "5-book member". Brief 004 will let staff manage them in Minioasis.

**Security**

- **Who may call it:** only the staff member of brief 002. Nothing is added.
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
| A duplicate IC is recognized by Koha's answer 400 with `error_code` `attribute_not_unique`. Minioasis does not search for the IC first. | Search Koha for the IC, then create. | A search followed by a create lets two requests with the same IC both pass. Koha's source at `v26.11.00`, `Koha/REST/V1/Patrons.pm`, `add`: the patron and its attributes are stored in one database transaction, and a violated unique attribute is answered with 400 `attribute_not_unique`. Test Koha, 26.11, 2026-12-04: a create with an attribute type that does not exist answered 400 `invalid_attribute_type`, and a search then found no patron, so the transaction was rolled back. The unique case itself has not been seen (see "Least sure of"). |
| The code of the patron attribute type is fixed: `IC`. | A setting for the code. | IT staff create the type for Minioasis, so nothing forces another code, and a setting could only be wrong. |
| The IC is stored without spaces and hyphens, and with upper-case letters. Its format is not checked further. | Store what staff typed. Or accept only the 12 digits of a Malaysian identity card number. | Koha compares the attribute's text, so "900101-01-1234" and "900101011234" would count as two members. A member from another country has a passport number, which has letters. |
| The mobile number goes into Koha's `phone`, which is the patron's primary phone. Its format is not checked. | Koha's `mobile`, or `sms_number`. | Koha's contract describes `mobile` as the "other phone", and `sms_number` is used only for text message notices, which the library has not asked for. Test Koha, 26.11, 2026-12-04: `phone` was stored. |
| The limits on length in part 3. | No limits. | Koha's contract gives these fields no maximum, and an API without limits accepts a body of any size. The values are the agent's, for the maintainer to accept. |
| One public code for each field, and the answer names the first field that is not valid. | One code with a list of all the fields that are not valid. | A list would add a property to Problem Details, which `ER-005` fixes at `code` and `traceId`. The form already stops an empty required field, so staff rarely see more than one failure. |
| A valid request that cannot be carried out in the present state of the records is a new error category, "Conflict", with status 409. | Reuse 400. | RFC 9110, section 15.5.10: 409 is for a request that conflicts with the present state of the resource. Every field of the request is valid, so 400 is wrong. Later capabilities, such as check-in, need the same category. |
| A 201 without a card number is an invalid response (502), although Koha has then created the patron. | Answer 201 with no card number. | It happens only when `autoMemberNum` is off, which is a setup mistake. Test Koha, 26.11, 2026-12-04, with the preference off: `cardnumber` was `null`. A member without a card number cannot borrow, so staff must not be told that all is well. The log holds the cause. |
| Minioasis sends no `x-koha-override`. Koha's own preferences decide whether a welcome email is sent. | Always suppress the welcome email. | Koha's source, `add`: the email is sent only when the preference `AutoEmailNewUser` is on and the patron has an email address. That is the library's setting in Koha, and Minioasis has no reason to override it. |
| The create request is sent one time. It is never sent again, not after a 401 and not after a timeout. After a 401 on it, the cached token is discarded, so that the next request gets a new one. | Retry after a 401, as for a GET. Or keep the token after a 401 on a write, as the code does today. | `EX-010`. Today `KohaBearerHandler` discards the token only after a 401 on a GET, so a token that Koha has revoked would fail every create until a GET happened. |
| The two lists are read with `_per_page=-1`, which returns every entry. | Koha's default page of 20. | A library with more than 20 groups would lose some without a sign. Test Koha, 26.11, 2026-12-04: both requests answered 200 with `_per_page=-1`. |
| Every patron category is a member type. | Leave out some categories, for example those of Koha's type "Staff". | Which categories are member types is a rule of brief 004. Until then, the list shows what Koha holds. The consequence is that the category of Koha's service account is in the list. |
| The routes, the public codes, and the text of part 3. "Member" is the word in the API and on the screen, and "patron" is Koha's word. | None. | The wording is the agent's, for the maintainer to accept with this brief (`ER-003`). |

**Needs your decision**

None.

**Least sure of**

- **The card number.** Koha's source at `v26.11.00`, `Koha/Patron.pm`, `fixup_cardnumber`: the new number is 1 more than the larger of Koha's counter and the highest card number that consists of digits only. A card number that holds a letter is ignored. So the numbering continues the present system's sequence only if the present card numbers are digits only and are in Koha before the first member is added. The test Koha has `autoMemberNum` off, so this has not been seen there.
- **The duplicate IC.** The answer 400 `attribute_not_unique` rests on Koha's source alone, because the test Koha has no attribute type `IC` yet.
- **A lost answer.** After a server failure, staff can find out that the member was added (part 8), and cannot see the card number in Minioasis until a capability that finds a member exists. Until then IT staff read it in Koha.

## 5. Not included

- **Managing member types.** Brief 004.
- **Finding, viewing, editing, renewing, and deleting a member.** Each is a later brief. Finding a member is the natural next one, because of the lost answer (part 8).
- **Managing groups.** IT staff keep the values of `Bsort1` in Koha.
- **A "State" field.** Koha has none.
- **A sign-in for the member:** a password, the member portal, and the link to Telegram of the present system. Koha generates a `userid` and Minioasis ignores it.
- **A photo, a date of birth, a second address, and a guarantor.**
- **Printing a member card.**

## 6. Behaviors that must have a test

`[K]` marks a behavior that also has a check against the test Koha (`TS-013`). Each such check deletes the patron that it creates. The checks of behaviors 1, 9, and 10 need the settings of part 3 in the test Koha.

**Add member**

1. A valid request with every field returns 201 with the new member's Koha number, card number, first name, and last name. Koha then holds a patron with each field as the mapping of part 3 says, and a card number that Koha generated. `[K]`
2. A valid request without the four optional fields returns 201, and the request to Koha holds none of `other_name`, `email`, `address`, and `staff_notes`.
3. The request to Koha always has the header `x-confirm-not-duplicate: 1`, the `library_id` of the setting, no `cardnumber`, and no `x-koha-override`.
4. Each invalid field returns 400 with the code of its row in part 3, and Koha is not called. The test names, for each text field: missing, `null`, a number, an empty string, three spaces, and one character more than the maximum; an optional field that is three spaces is absent, not invalid. For the dates: `2026-02-30`, `04/12/2026`, and an Expiry Date equal to Date Enrolled. For the gender: `M` and `other`. For the IC: `900101-01-123!` and 33 letters. For the email: `a`, `@a`, `a@`, `a@b@c`, and `a b@c`. For the body: no body, `[]`, and text that is not JSON.
5. When two fields are not valid, the answer names the one that is earlier in the table of part 3.
6. White space around a text field is removed before the field is checked and sent. The IC `900101-01-1234` and the IC `s 1234567 a` are sent to Koha as `900101011234` and `S1234567A`.
7. A member type that is not in Koha's list returns 400 `members.invalid_member_type`, and a group that is not in Koha's list returns 400 `members.invalid_group`. In both cases `POST /patrons` is not sent.
8. Each Koha answer in the translation table of part 3 gives the outcome and the status in its row. The test names: 400 `attribute_not_unique`; 401; 403; 429, 500, 503, a connection failure, a cut-off response, the deadline expiring; 301, a 400 without `error_code`, a 400 with `invalid_attribute_type`, 404, 409, a 201 with `cardnumber` `null`, a 201 with an empty `cardnumber`, a 201 without `patron_id`, an unreadable body.
9. A request with the IC of an existing patron returns 409 `members.ic_already_registered`, and Koha holds no second patron. `[K]`
10. Two members with the same first name and last name and different ICs are both added. `[K]`
11. The create request is sent exactly one time for each of: a 401, a 503, a connection failure, and an expired deadline. After the 401, the cached token is discarded, and the next request to Koha asks for a new token.
12. A failure of either list request during a create gives the status of its row, and `POST /patrons` is not sent.

**The lists**

13. The member types are Koha's patron categories, each with its code and name, ordered by name. The request to Koha carries `_per_page=-1`. `[K]`
14. The groups are the authorised values of `Bsort1`, each with its code and description, ordered by description. The request to Koha carries `_per_page=-1`. When Koha holds none, the list is empty and the status is 200. `[K]`
15. Each failure answer of Koha gives the status that the last three rows of the translation table say, for both lists: 401, 403, 429, 500, 503, a connection failure, the deadline expiring, 301, 404, a body that is not an array, an entry without a code.

**Configuration, errors, and logging**

16. The backend refuses to start when `MINIOASIS_KOHA_LIBRARY_ID` is missing, empty, or longer than 10 characters.
17. The category "Conflict" gives 409, in the shape of brief 001, behavior 19.
18. No log line holds a value of any request field or the text of Koha's `error` property, on the success path of behavior 1 and on each failure path of behaviors 4, 8, and 9.

## 7. How it will be built

Three layers, as `docs/best-practices/architecture.md` describes, in a new feature folder `Members` in each project. Application holds the three use cases, the field rules, the gateway interfaces, the result and outcome types, the error definitions, and the new category. Api holds the three endpoints, the 409 row in the one mapper, and the new messages in `errors.en.json`. Koha holds the three focused contracts, their generated clients, the adapters that translate Koha's answers, and the new setting with its startup check.

`KohaBearerHandler` changes as behavior 11 says.

| Component and project | Package | Version (backend only) | Why |
| --- | --- | --- | --- |
| — | none | — | The capability needs no new package in either component. |

- **Backend:** `Minioasis.Application/Members/`, `Minioasis.Api/Members/`, `Minioasis.Koha/Members/`, the generated clients in `Minioasis.Koha/Generated/Patrons/`, `Minioasis.Koha/Generated/PatronCategories/`, and `Minioasis.Koha/Generated/AuthorisedValues/`, the mapper and `errors.en.json` in Api, `KohaBearerHandler`, the Koha options, and the tests in the three test projects. The test Koha checks are in `Minioasis.Koha.Tests/TestKoha/`.
- **Frontend:** a page for the route `/members/new`, the sidebar entry "Add member", and the shadcn/ui components that the form needs, copied in as `FE-001` describes. The page calls the three operations through the one API client and holds the form and the panel in React state.
- **Contracts:** `contracts/patrons.openapi.json` with `addPatron`, `contracts/patron_categories.openapi.json` with `listPatronCategories`, and `contracts/authorised_values.openapi.json` with `listAuthorisedValues`, each copied faithfully from the official contract (`EX-002`). Generation (`EX-003`), in `backend/`: `dotnet nswag run nswag.json /variables:Contract=patrons,Feature=Patrons,FeatureSingular=Patron`, `dotnet nswag run nswag.json /variables:Contract=patron_categories,Feature=PatronCategories,FeatureSingular=PatronCategory`, and `dotnet nswag run nswag.json /variables:Contract=authorised_values,Feature=AuthorisedValues,FeatureSingular=AuthorisedValue`.
- **Documentation:** `docs/running.md` gains `MINIOASIS_KOHA_LIBRARY_ID` and the four Koha settings of part 3.

## 8. Failure and retry

- **The create request is sent to Koha one time** (`EX-010`). Minioasis never repeats it.
- **A list request fails, or Koha fails before it creates anything** (401, 403, 429, 5xx). Staff see "Internal error". Nothing changed in Koha.
- **The answer is lost** (a connection failure, a cut-off response, or the 10 second deadline of brief 001). Staff see "Internal error". Koha may or may not have created the patron.
- **Koha creates the patron, and Minioasis cannot use the answer** (502). Staff see "Internal error". The patron exists. When the cause is that `autoMemberNum` is off, the patron has no card number, and IT staff correct the setting and the patron in Koha.
- **Koha stores all of a patron or nothing.** The patron and its IC are stored in one database transaction (part 4), so no patron exists without its IC.
- **Repeating is safe.** The form keeps what staff typed, and staff choose "Add member" again. If the first request created the patron, the IC is taken, and the answer is "IC already registered": nothing is created twice. If it did not, the member is added now.
- **What staff do after "IC already registered" that follows an "Internal error".** The member was added by the first request. Minioasis cannot show its card number (part 4, "Least sure of"), so staff ask IT staff to read it in Koha.

## Acceptance

<Added at transfer.>
