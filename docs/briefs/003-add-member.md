- **Access:** Level 2
- **Last Updated:** 2026-12-31

# 003 — Add member

- **Status:** built
- **Changes data in Koha:** yes
- **Related:** `docs/briefs/001-get-item.md` (the Koha connection and the API error contract), `docs/briefs/002-staff-access-control.md` (who may call the API)

This is the first capability with a screen, and the first that writes to Koha. A library member is a Koha patron record. A member type is a Koha patron category. A group is a value of Koha's patron field `statistics_1`. A patron record is data that loans and fees refer to. It is not a sign-in account: nobody signs in to Koha as a member or as a librarian (part 4).

## 1. Goal

Staff can add a library member in Minioasis and then see the new member's record, so that Koha holds the new patron with a card number, and staff do not open Koha to register a member.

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
   | Address | no | two text fields without labels of their own, then "City", "State", "Postcode", and "Country" |
   | Note | no | text, several lines, with the hint "For library internal use" |

   The form has no field for the card number, because Koha generates it. When a member type is chosen, the form shows below it "Enrolment fee:" and the fee of that type with two decimal places. When that fee is more than 0, the form shows below it: "Collect this fee from the member. Add member records it as paid."
2. While the two lists load, the page already shows the form, and the form keeps what staff type. If one of the two lists cannot be loaded, the page shows the failure above the form, as step 9 describes it, and a "Try again" button that loads both lists again; the form stays and keeps what staff typed. If a list is empty, the page shows in place of the form "No member types are set up in Koha. Ask the maintainer." or "No groups are set up in Koha. Ask the maintainer." If both are empty, it shows the first.
3. Staff fill in the form and choose "Add member". The page checks the form before it sends it, and handles a press while it waits for the answer, as brief 005, part 2, describes.
4. **The member was added.** The page goes to the new member's page (step 8), which shows above the record a panel "Member added" with the line "Enrolment fee:" and the fee that the answer holds, with two decimal places. What follows the fee depends on the answer's state of the payment (part 3):
   - The payment was recorded: the line ends with "recorded as paid", for example "Enrolment fee: 30.00, recorded as paid".
   - The member type has no fee: the line is "Enrolment fee: 0.00".
   - The payment was not confirmed: the panel shows below the line, as a warning: "The payment of the enrolment fee could not be confirmed in Koha. Koha may hold the fee as owed, and the member may then be unable to borrow. Tell the maintainer."

   The panel shows whenever the page was reached from a successful add: also while the record is loading, and when the read of the record fails.
5. **A field is not valid.** A panel above the form shows the title and the detail of part 3 for the first field that is not valid, and that field has the keyboard focus. For the address, that is its first field. The form keeps what staff typed.
6. **Another member already has that IC.** The panel shows "IC already registered" and the detail of part 3. The form keeps what staff typed.
7. **A server failure, or no usable answer, after "Add member".** The panel shows the failure as step 9 describes it, and below it: "The member may have been added. Choose Add member again. If the answer is then IC already registered, a member with this IC is in Koha. Ask the maintainer to check that record." The form keeps what staff typed (part 8).
8. **The member's page,** at the address `/members/{id}`. It is a plain list of labels and values, in this order: Card Number, First name, Last name, Chinese name, Date Enrolled, Expiry Date, Member type, Group, Gender, IC, Mobile, Email, Address, Note. Its final appearance is a later brief.
   - The card number is shown with at least four digits: `123` is shown as `0123`, and `12345` as `12345`. A card number that is not digits only is shown unchanged.
   - The two dates are shown as `YYYY-MM-DD`. The gender is shown as "Male" or "Female".
   - The address is one row. Each part that Koha holds is on its own line, in the order of the form. When Koha holds no part, the row shows one dash.
   - Member type and Group show the name from the two lists. A code that is in neither list is shown as it is. If a list cannot be loaded, the page still shows the record, with the codes.
   - A value that Koha does not hold is shown as a dash.
   - A member that Koha does not have shows "Member not found" and the detail of part 3. Every other failure is shown as step 9 describes it, with a "Try again" button.
9. **How a failure is shown,** on both pages and for all four requests:
   - A masked server failure (500, 502, 503 as Problem Details) shows "Internal error" with the trace identifier.
   - Any other Problem Details answer, such as the two 403 answers of brief 002, shows its title and its detail.
   - No answer at all, or an answer that is not Problem Details, such as nginx's own 502 or 504, shows "No answer from Minioasis" and "Check the connection and try again.", without a trace identifier.
10. When the sign-in has ended, the rule of `FE-004` applies, as on every page.

## 3. The API

| Method | Route | Success | Operation in `contracts/minioasis.openapi.json` |
| --- | --- | --- | --- |
| POST | `/api/v1/members` | 201 | `addMember` |
| GET | `/api/v1/members/{id}` | 200 | `getMember` |
| GET | `/api/v1/member-types` | 200 | `listMemberTypes` |
| GET | `/api/v1/member-groups` | 200 | `listMemberGroups` |

The requests, the response fields, and their types are written only in the contract. This pull request changes the contract too (`docs/process.md`, section 3).

- `GET /api/v1/member-types` answers with every patron category that Koha's list returns and whose category type is not "Staff" (`category_type` is not `S`), each with its code, its name, and its enrolment fee. A category without a fee in Koha has the fee 0.
- `GET /api/v1/member-groups` answers with every authorised value of Koha's category `Bsort1` that Koha's list returns, each with its code and its description.
- Koha limits both lists to what the library of its service account may use. An entry whose name or description is `null` or empty gets its code as its name. Each list is ordered by name, compared without regard to letter case by ordinal comparison, and entries with equal names are ordered by code, by ordinal comparison.
- `POST /api/v1/members` takes the fields of the form and answers with the new member's Koha number, card number, first name, and last name, the enrolment fee of the member type, and the state of the fee's payment. The state is `none` when the fee is 0, `recorded` when Koha confirmed the payment, and `not_confirmed` in every other case.
- `GET /api/v1/members/{id}` takes the member's Koha number and answers with the member's record: the fields of the form and the card number. The card number is Koha's value, without added zeros.

**What makes a field of the add request valid.** Minioasis first removes the white space around every text field, which is every field of the table except the two dates and the gender. White space is every character with the Unicode property White_Space, which is what .NET's `string.Trim()` removes. The two dates and the gender are compared exactly, so ` male ` is not valid. A character is one UTF-16 code unit, as .NET counts the length of a string. An optional field that is missing, `null`, or then empty counts as absent. Minioasis checks the fields in the order of the table, without a call to Koha, and answers with the first failure. Koha itself checks none of these (part 4).

| Field | Valid when | Public code when not |
| --- | --- | --- |
| The body | The content type is `application/json`, and the body is a JSON object. | `invalid_request` |
| First name | 1 to 255 characters | `members.invalid_first_name` |
| Last name | 1 to 255 characters | `members.invalid_last_name` |
| Chinese name | absent, or 1 to 255 characters | `members.invalid_chinese_name` |
| Date Enrolled | a calendar date written as `YYYY-MM-DD` | `members.invalid_date_enrolled` |
| Expiry Date | a calendar date written as `YYYY-MM-DD`, later than Date Enrolled | `members.invalid_expiry_date` |
| Member type | 1 to 10 characters | `members.invalid_member_type` |
| Group | 1 to 80 characters | `members.invalid_group` |
| Gender | `male` or `female` | `members.invalid_gender` |
| IC | After every space (U+0020) and hyphen (U+002D) in it is removed and its letters are made upper case, it has 1 to 32 characters, and each is an ASCII letter or digit. Any other character, such as a non-breaking space, makes it invalid. | `members.invalid_ic` |
| Mobile | 1 to 32 characters | `members.invalid_mobile` |
| Email | absent, or at most 254 characters with no white space and exactly one `@`, which is neither the first nor the last character | `members.invalid_email` |
| Address: the two lines, the city, the state, the postcode, and the country | each absent, or 1 to 255 characters; the postcode 1 to 32 characters | `members.invalid_address` |
| Note | absent, or 1 to 1000 characters, none of which is `<` or `>` | `members.invalid_note` |

A required field that is missing or `null` is not valid, and gets the code of its row. A field with the wrong JSON type, such as a number as the first name, gets 400 `invalid_request`. A property of the body that the contract does not name makes the request invalid: the backend answers 400 `invalid_request`.

Only when every field has passed these checks does Minioasis call Koha. It reads the member types, and answers `members.invalid_member_type` when no entry has exactly that code. It then reads the groups, and answers `members.invalid_group` when no entry has exactly that code. Both comparisons are exact and distinguish letter case. Then it creates the patron. When the patron was created and the fee or the deposit of the member type is more than 0, it records them, as "The payment of the enrolment fee" below describes. Each call to Koha has its own deadline of 10 seconds (brief 001).

**The member's Koha number** in `GET /api/v1/members/{id}` is valid by the rule of brief 001 for an item number: one or more ASCII digits without a leading zero, with a value from 1 to 2147483647.

| Situation | HTTP status | Public code | Title / detail shown to staff |
| --- | --- | --- | --- |
| The content type is not `application/json`, or the body is not a JSON object | 400 | `invalid_request` | "Invalid request" / "The request is not in the form that Minioasis expects." |
| First name | 400 | `members.invalid_first_name` | "Invalid first name" / "The first name must have from 1 to 255 characters." |
| Last name | 400 | `members.invalid_last_name` | "Invalid last name" / "The last name must have from 1 to 255 characters." |
| Chinese name | 400 | `members.invalid_chinese_name` | "Invalid Chinese name" / "The Chinese name must have at most 255 characters." |
| Date Enrolled | 400 | `members.invalid_date_enrolled` | "Invalid Date Enrolled" / "Date Enrolled must be a valid date." |
| Expiry Date | 400 | `members.invalid_expiry_date` | "Invalid Expiry Date" / "Expiry Date must be a valid date later than Date Enrolled." |
| Member type | 400 | `members.invalid_member_type` | "Invalid member type" / "Choose a member type from the list." |
| Group | 400 | `members.invalid_group` | "Invalid group" / "Choose a group from the list." |
| Gender | 400 | `members.invalid_gender` | "Invalid gender" / "Choose Male or Female." |
| IC | 400 | `members.invalid_ic` | "Invalid IC" / "The IC must have from 1 to 32 letters and digits." |
| Mobile | 400 | `members.invalid_mobile` | "Invalid mobile number" / "The mobile number must have from 1 to 32 characters." |
| Email | 400 | `members.invalid_email` | "Invalid email" / "The email must be a valid email address." |
| Address | 400 | `members.invalid_address` | "Invalid address" / "Each part of the address must have at most 255 characters, and the postcode at most 32." |
| Note | 400 | `members.invalid_note` | "Invalid note" / "The note must have at most 1000 characters and must not contain < or >." |
| Another patron in Koha already has that IC | 409 | `members.ic_already_registered` | "IC already registered" / "Another member already has this IC." |
| The id of `getMember` is not a valid Koha number | 400 | `members.invalid_identifier` | "Invalid member identifier" / "The member identifier must be a valid positive identifier." |
| Koha has no patron with that number | 404 | `members.not_found` | "Member not found" / "No member was found with identifier {id}." |
| Minioasis cannot authenticate to Koha | 500 | `internal_error` | "Internal error", no detail |
| Koha's answer cannot be used | 502 | `internal_error` | "Internal error", no detail |
| Koha is unavailable | 503 | `internal_error` | "Internal error", no detail |

The answers of brief 002 (401, the two 403 answers, and its 503) and the 404 and 405 of brief 001 apply to the four routes unchanged. The two list routes have only the three masked failures of their own.

**The 409 is a new error category.** `ER-004` has no status for a request that is valid and cannot be carried out in the record's present state. This pull request adds the row "Conflict: the request is valid and cannot be carried out in the present state of the records", with the status 409, to `ER-004`.

**Internal codes, logged only:** the three `koha.*` codes and `system.unexpected` of brief 001. The log line of a failure names the route of the request, as brief 001, behavior 22, says.

**How Koha's answers are translated** (`ER-010`), for `POST /patrons`:

| Koha's answer | Internal outcome | Status the client gets |
| --- | --- | --- |
| 201 with a positive `patron_id`, a `cardnumber` that is not empty, and `firstname` and `surname` as strings | Added | 201 |
| 400 whose JSON body has `error_code` `attribute_not_unique` | IC already registered | 409 |
| A token cannot be obtained; 401; 403 | Authentication failed | 500 |
| 429; any 5xx; a connection failure; a response that is cut off; the deadline expires | Unavailable | 503 |
| Any 3xx; any other status, including every other 400 and every 409; a 201 without a positive `patron_id`, with a `cardnumber` that is `null` or empty, or without `firstname` or `surname` as a string; a body that cannot be read | Invalid response | 502 |

**The payment of the enrolment fee.** Koha charges the enrolment fee of the patron category to the new patron at the moment of the create, and refuses a loan while the patron owes more than Koha's preference `noissuescharge` allows (part 4). Staff collect the fee when they add the member, so Minioasis records the payment in Koha directly after the create:

- When the create was translated as "Added" and the deposit of the member type is more than 0, Minioasis first records a `DEPOSIT` debit (brief 060, rule 2).
- When the fee or the deposit is more than 0, Minioasis then reads the new patron's debits and sends one `POST /patrons/{patron_id}/account/credits` for the new patron, with a body of exactly four properties: `amount`, which is the fee and the deposit together; `credit_type`, which is `PAYMENT`; `library_id`, which is the value of the setting below; and `account_lines_ids`, which names the debit of the fee and the `DEPOSIT` debit.
- When the fee and the deposit are both 0, Minioasis sends no payment request, and the state is `none`.
- When the `DEPOSIT` debit fails, Minioasis sends no payment request, the state is `not_confirmed`, and the answer's `stoppedAt` is `deposit`. When the debits cannot be read or the payment fails, `stoppedAt` is `payment` (brief 060, part 5).
- A 201 from Koha is the state `recorded`. Every other outcome is the state `not_confirmed`: any other status, a failure to obtain a token, a connection failure, a response that is cut off, and the deadline expiring.
- `POST /api/v1/members` answers 201 in all three states, because the member exists. The log line of a payment that was not confirmed has the operation name `members.add`. It holds the patron's Koha number and the internal code that the last three rows of the table above give for that outcome (`koha.authentication_failed`, `koha.unavailable`, or `koha.invalid_response`), and Koha's status and `error_code` when Koha answered.
- The payment request is sent one time and is never repeated, not after a 401 and not after a timeout (part 8). After a 401 on it, the cached token is discarded, as for the create.

For `GET /patrons/{patron_id}`: a 200 with a JSON object whose `patron_id` is the requested number is the member; a 404 whose JSON body has `error_code` `not_found` is "not found"; every other answer is translated as the last three rows say, and a 404 without that `error_code` is an invalid response. Each field of the answer is passed on when it is a string that is not empty, and is `null` otherwise. Test Koha, 26.11, 2026-12-04: a patron that was created without a note has `staff_notes` `""`. The gender is `male` for Koha's `M`, `female` for `F`, and `null` for every other value. The IC is the value of the first entry of `extended_attributes` whose `type` is `IC`, and `null` when there is none.

For the two list requests: a 200 with a JSON array is the list, and every other answer is translated as the last three rows say. An entry without a code that is a string of at least 1 character is an invalid response. An `enrolment_fee` that is `null` or missing is 0, and one that is neither that nor a number that is 0 or more is an invalid response. A patron category whose `category_type` is `S` is left out, and one whose `category_type` is not a string is an invalid response.

**Koha operations**

| Operation | Read or write | Focused contract |
| --- | --- | --- |
| `POST /patrons` (`addPatron`), with the header `x-confirm-not-duplicate: 1` | write | `contracts/patrons.openapi.json` |
| `POST /patrons/{patron_id}/account/credits` (`addPatronCredit`) | write | `contracts/patrons.openapi.json` |
| `GET /patrons/{patron_id}` (`getPatron`), with the header `x-koha-embed: extended_attributes` | read | `contracts/patrons.openapi.json` |
| `GET /patron_categories` (`listPatronCategories`), with `_per_page=-1` and without a request body | read | `contracts/patron_categories.openapi.json` |
| `GET /authorised_value_categories/Bsort1/authorised_values` (`listAuthorisedValues`), with `_per_page=-1` and without a request body | read | `contracts/authorised_values.openapi.json` |

What Minioasis sends to Koha in `POST /patrons`, and reads back in `GET /patrons/{patron_id}`:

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
| Email | `email` |
| Address: the two lines, City, State, Postcode, Country | `address`, `address2`, `city`, `state`, `postal_code`, `country` |
| Note | `staff_notes` |
| (the setting below) | `library_id`, sent only |
| (a random value, see part 4) | `userid`, sent only |
| (Koha generates it) | `cardnumber`, read only |

The body of the create holds these fields and no other. Minioasis sends no `cardnumber` and no `x-koha-override`. The answer of `POST /api/v1/members` takes the first name and the last name from Koha's answer, because Koha's preference `uppercasesurnames` can change the last name, and takes the enrolment fee from the member type that it read before the create.

**What else Koha does when it creates a patron** (Koha's source at `v26.11.00`, `Koha/Patron.pm`, `store`, and `Koha/REST/V1/Patrons.pm`, `add`). Minioasis neither causes nor prevents these:

- Koha charges the enrolment fee of the patron category to the new patron, if the category has one. Minioasis does not cause the charge. It records the payment of the charge with a second request, as "The payment of the enrolment fee" above describes.
- Koha sets the category's default messaging preferences when the preference `EnhancedMessagingPreferences` is on, and sends a notice to the library when the preference `EmailPatronRegistrations` is on.
- Koha passes the note through its HTML scrubber, which is why Minioasis refuses `<` and `>` in a note (part 4). The member's page shows the note as Koha returns it, as plain text.

**The request body of the two lists.** In the official contract, both list operations carry a request body. The two focused contracts leave that body out, so that the generated clients send a GET without a body, as `EX-002` allows since this pull request. That is the only difference from the official contract, and each focused contract states it in its description.

**Configuration:** `MINIOASIS_KOHA_LIBRARY_ID`, the code of the library in Koha that every new member belongs to. It is required, and has 1 to 10 characters. The backend refuses to start without a valid value, as brief 001 describes for the other Koha settings. `docs/running.md` gains the setting.

**What Koha must hold before this capability works.** `koha-config.md`, section 2, lists it, and this pull request adds that file: the preferences `autoMemberNum`, `ExtendedPatronAttributes`, and `RequirePaymentType`, the patron attribute type `IC`, the groups in `Bsort1`, the member types as patron categories, the service account's category of the type "Staff", and the migrated members. The maintainer sets these in Koha's own administration, in the test Koha and in production Koha. For the preferences, the attribute type, and the groups, Koha's REST API has no route that sets them (test Koha, 26.11, 2026-12-04: the API reads a system preference and cannot change one). Koha's API can create a patron category, and brief 004 will use that.

**Security**

- **Who may call it:** only the staff member of brief 002. Nothing is added.
- **Koha's service account** is a superlibrarian, the maintainer's decision (part 4). It therefore has the permissions that these operations need: `borrowers: edit_borrowers` for the create, `updatecharges: remaining_permissions` for the payment, `borrowers: list_borrowers` or `edit_borrowers` for the read, and `catalogue` for the lists. Minioasis itself calls only the operations that briefs list. The consequence of a superlibrarian account is that leaked Koha credentials give full control of Koha, where four permissions would have been enough for this brief. The credentials therefore need the care that brief 001 describes all the more.
- **Patron data returned:** `addMember` returns the new member's Koha number, card number, and names. `getMember` returns one member's whole record, including the IC, the mobile number, the email, the address, and the note. This is the first route that returns such data, and it returns it only for the Koha number that staff ask for. No route lists or searches members.
- **Logging.** No log line holds any field of an add request or of a member's record: no name, IC, card number, mobile number, email, address, note, or date. No log line holds the text of Koha's `error` property, because Koha's message about an attribute that is not unique can repeat the IC. A log line may hold the trace identifier, the route, Koha's status, Koha's `error_code`, the name of the field that was not valid, and the patron's Koha number.

## 4. Decisions

**Made by the maintainer**

| Decision | Reason | Date |
| --- | --- | --- |
| Add member is the first staff capability. Check-in, which was chosen on 2026-12-03, is set aside. | The maintainer's choice. | 2026-12-04 |
| This brief adds a member and shows the new member's record. Editing, searching, and deleting are left out. | The first version stays small. | 2026-12-04 |
| The form's fields and which are optional, as part 2 lists them. The labels are "Date Enrolled", "Expiry Date", and "Card Number". | The fields of the library's present system. | 2026-12-04 |
| The English name is stored as first name and last name. The Chinese name is stored whole, in one field. | A proper way to store an English name; a Chinese name is not split. | 2026-12-04 |
| A name has no limit that staff would meet. | The maintainer's choice. The limit of 255 characters is the agent's, to bound the size of a request. | 2026-12-04 |
| The form has no "State" field. | Koha has no active or inactive flag for a patron. Koha derives "expired" from the Expiry Date. | 2026-12-04 |
| Koha generates the card number. It is a plain number, such as `123`, and the screen shows it with at least four digits, `0123`. The zeros are only presentation. | The numbers stay incremental, and one system owns the counter. | 2026-12-04 |
| Minioasis always tells Koha that the patron is not a duplicate, and a unique IC stops a real duplicate. | Two members can have the same name. | 2026-12-04 |
| The group is stored in `statistics_1`, with the values of `Bsort1`. The IC is stored as a unique patron attribute and is never logged. The maintainer creates both settings in Koha. | Koha has no group for an individual patron and no IC field. | 2026-12-04 |
| One setting names the library, because the library has one branch. | The maintainer's library. | 2026-12-04 |
| Nobody except the maintainer uses Koha. Koha holds no sign-in account for a librarian or a member, and has one service account, which is a superlibrarian. Member sign-in will be built outside Koha later. | Staff work only in Minioasis. | 2026-12-04 |
| A member type is a patron category that is not of Koha's category type "Staff". The service account's own category has that type. | Decided for brief 004, so that staff are never offered the service account's category. | 2026-12-04 |
| Staff will manage member types and their enrolment fees in Minioasis. That is brief 004, built after this one. This brief only reads them. | The maintainer's goal for Minioasis. | 2026-12-04 |
| The enrolment fee is shown on the form and after the add. Staff collect it when they add the member, and add member records it as paid in Koha. This replaces the decision of the same day that the payment is a later brief. | Koha charges the fee at the create and refuses loans to a member who owes more than its threshold, so a new member of a type with a fee could not borrow (test Koha, 26.11, 2026-12-04: fee 30, threshold 5, checkout answered 403 until the payment was recorded). | 2026-12-04 |
| The address is two lines, City, State, Postcode, and Country, all optional. | The maintainer's form has three lines; Koha has two, and the maintainer chose two, so that each field is one Koha field. | 2026-12-04 |
| After a successful add, the page goes to the new member's page. Its final appearance comes later. | The maintainer's choice. | 2026-12-04 |
| The present members are migrated into Koha before production use, with their card numbers and ICs. | The maintainer's plan. | 2026-12-04 |

**Made by the agent**

| Decision | Alternative rejected | Reason and evidence |
| --- | --- | --- |
| Minioasis validates every field itself, and the backend is the one owner of these rules. | Rely on Koha's validation. | Test Koha, 26.11, 2026-12-04: Koha answered 201 and stored `email` `not-an-email`, `gender` `X`, and an `expiry_date` of 2025-01-01 with a `date_enrolled` of 2026-12-04. An earlier request stored a `statistics_1` value although `Bsort1` holds no value. So Koha checks none of them. |
| The member type and the group are checked against Koha's lists before the patron is created. | Translate Koha's 400 for an unknown category. Or trust the form. | Koha's 400 for an unknown category has no `error_code`, only the English text "Given category_id does not exist" (test Koha, 26.11, 2026-12-04), and matching a text is fragile. Koha does not check `statistics_1` at all. The consequence is two read requests before each create. |
| A duplicate IC is recognized by Koha's answer 400 with `error_code` `attribute_not_unique`. Minioasis does not search for the IC first. | Search Koha for the IC, then create. | A search followed by a create lets two requests with the same IC both pass. Koha's source at `v26.11.00`, `Koha/REST/V1/Patrons.pm`, `add`: the patron and its attributes are stored in one database transaction, and a violated unique attribute is answered with 400 `attribute_not_unique`. Test Koha, 26.11, 2026-12-04: a create with an attribute type that does not exist answered 400 `invalid_attribute_type`, and a search then found no patron, so the transaction was rolled back. Koha's own check is also a count followed by an insert (`Koha/Patron/Attribute.pm`, `store` and `unique_ok`), and the table `borrower_attributes` has no unique key. So the check alone would not hold between two requests that overlap. It holds in practice because Koha locks its card number counter while it creates a patron (`Koha/Patron.pm`, `fixup_cardnumber`, `for => 'update'`), which makes creates wait for each other when `autoMemberNum` is on. Test Koha, 26.11, 2026-12-04, with `autoMemberNum` on and the attribute type `IC`: a second patron with the same IC answered 400 `attribute_not_unique`, and the text of `error` repeated the IC. Four creates with the same IC, sent at the same moment and repeated 15 times, gave one 201 and three 400 each time, and Koha held each IC once. This is strong evidence and not a guarantee: the second create sees the first one's IC only if it made no plain read of the database before it waited for the lock. The one read in that place, of the preference `autoMemberNum` (`Koha/Patron.pm`, `store`), normally comes from Koha's cache (`C4/Context.pm`, `preference`). Right after a restart of Koha or a change of a system preference it can come from the database, and then, under the default isolation level of MySQL and MariaDB, two simultaneous creates could both succeed. Koha has no unique key in its database that would exclude this. The maintainer decided on 2026-12-04 that Minioasis takes no measure, and `limitation.md`, "Accepted risks", records the risk. |
| Minioasis sends its own `userid` with every create: `mo-` followed by 32 random hexadecimal digits. | Let Koha generate it. | `userid` is Koha's sign-in name. Every patron record has one, it must be unique, and nobody uses it, because no password is set. Koha builds it from the two names and keeps 75 characters. Test Koha, 26.11, 2026-12-04: without a `userid`, two patrons whose names had 40 letters each got the same cut `userid`, and the second create answered 409 with `conflict` `userid`. With a random `userid`, two patrons with the same names of 300 letters each were both created. The consequence is that a name needs no limit for Koha's sake. |
| The code of the patron attribute type is fixed: `IC`. | A setting for the code. | The maintainer creates the type for Minioasis, so nothing forces another code, and a setting could only be wrong. |
| The IC is stored without spaces and hyphens, and with upper-case letters. Its format is not checked further. | Store what staff typed. Or accept only the 12 digits of a Malaysian identity card number. | Koha compares the attribute's text, so "900101-01-1234" and "900101011234" would count as two members. A member from another country has a passport number, which has letters. |
| The mobile number goes into Koha's `phone`, which is the patron's primary phone. Its format is not checked. | Koha's `mobile`, or `sms_number`. | Koha's contract describes `mobile` as the "other phone", and `sms_number` is used only for text message notices, which the library has not asked for. Test Koha, 26.11, 2026-12-04: `phone` was stored. |
| The Chinese name is stored in Koha's `other_name`. | `middle_name`, or a patron attribute. | Koha's staff interface shows and searches `other_name` as "Other name". A middle name is part of the Western name, and an attribute is not shown with the name. Test Koha, 26.11, 2026-12-04: Chinese text was stored and returned unchanged. |
| The note is stored in Koha's `staff_notes`. | `opac_notes`. | The note is for the library's internal use, and Koha shows `opac_notes` to the member in the public catalogue. Test Koha, 26.11, 2026-12-04: `staff_notes` was stored. |
| The limits on length in part 3. | No limits. | Koha's contract gives most of these fields no maximum, and an API without limits accepts a body of any size. The member type's limit of 10 and the group's limit of 80 are the lengths of Koha's columns. Koha's postcode column holds 255 bytes, and the test Koha (26.11, 2026-12-04) cut a longer postcode without a sign, so the postcode has 32 characters at most. The other values are the agent's, for the maintainer to accept. |
| A note that holds `<` or `>` is refused. | Accept it and let Koha's scrubber change it. | Test Koha, 26.11, 2026-12-04: Koha stored `x<y and more text` as `x`, `email <a@b.c> called` as `email  called`, and `5 > 3` as `5 &gt; 3`; `R&D` was unchanged. Staff would lose text without a sign. The consequence is that staff write such a note in words. |
| One public code for each field, one for the whole address, and the answer names the first field that is not valid. | One code with a list of all the fields that are not valid. | A list would add a property to Problem Details, which `ER-005` fixes at `code` and `traceId`. The form already stops an empty required field, so staff rarely see more than one failure. The only rule for a part of the address is its length, so one code is enough. |
| A valid request that cannot be carried out in the present state of the records is a new error category, "Conflict", with status 409. | Reuse 400. | RFC 9110, section 15.5.10: 409 is for a request that conflicts with the present state of the resource. Every field of the request is valid, so 400 is wrong. Later capabilities, such as check-in, need the same category. |
| A 201 without a card number is an invalid response (502), although Koha has then created the patron. | Answer 201 with no card number. | It happens only when `autoMemberNum` is off, which is a setup mistake. Test Koha, 26.11, 2026-12-04: with the preference off, `cardnumber` was `null`; with it on, Koha generated `1` and then `2`. A member without a card number cannot borrow, so staff must not be told that all is well. The log holds the cause. |
| The enrolment fee in the add answer, and the amount of the payment, is the fee of the member type, read from Koha's list before the create. Since brief 060, Minioasis reads the new patron's debits before the payment, because one payment names the debit of the fee and the `DEPOSIT` debit. | Pay without reading the patron's account. | Koha's source at `v26.11.00`, `Koha/Patron.pm`, `store` and `add_enrolment_fee_if_needed`: Koha charges the category's `enrolmentfee` when it creates the patron. Test Koha, 26.11, 2026-12-04: a patron created in a category with the fee 30 had the balance 30, with one debit of the type `ACCOUNT`. The consequence is one more read, whose failure stops the add at the payment; staff then press Pay on the Fines tab. |
| The payment is one request with `amount`, `credit_type` `PAYMENT`, `library_id`, and `account_lines_ids` (brief 060, rule 2). It names no payment type. | Send a `payment_type`. | Test Koha, 26.11, 2026-12-04, with the preferences `UseCashRegisters`, `RequirePaymentType`, and `AccountAutoReconcile` off: the request answered 201 with `amount_outstanding` 0, the patron's balance was then 0 with no outstanding debit, and a checkout that Koha had refused with 403 "Checkout not authorized (DEBT)" answered 201. So Koha applies the payment to the open charge itself. The payment type is left out because, with the payment type `CASH` and the preference `UseCashRegisters` on, Koha demands a cash register (Koha's source at `v26.11.00`, `Koha/Account.pm`, `add_credit`), and Minioasis has none to name. Test Koha, 26.11, 2026-12-04: the payment types `CASH`, `SIP00`, `SIP01`, and `SIP02` exist. The consequence is that Koha's record of the payment does not say that it was cash. Koha records the service account as the user of the payment (`Koha/REST/V1/Patrons/Account.pm`, `add_credit`). |
| Koha's preference `RequirePaymentType` must be off, and `koha-config.md` requires that. `UseCashRegisters` and `AccountAutoReconcile` may have either value. | Send a payment type. | Koha's source at `v26.11.00`, read and not tried with other values than the test Koha's: with `RequirePaymentType` on, a payment without a `payment_type` is refused (`Koha/REST/V1/Patrons/Account.pm`, `add_credit`), so every payment would be "not confirmed". A cash register is needed only for the payment types `CASH` and `SIP00` (`Koha/Account.pm`), and Minioasis sends none. `AccountAutoReconcile` is not read on this path, because `add_credit` applies the payment to the open charges itself. |
| The answer field `enrolmentFeePayment` with the values `none`, `recorded`, and `not_confirmed`, and the wording on the screen about the fee (part 2, steps 1 and 4). | A boolean. | A boolean cannot tell "no fee" from "not confirmed". The name, the values, and the wording are the agent's, for the maintainer to accept with this brief. |
| No payment is sent when Koha answered 201 to the create and Minioasis cannot use that answer. | Send it anyway. | Minioasis then answers 502 and has no patron number that it trusts. The fee stays owed in Koha (part 8). |
| The payment request is sent one time. A payment whose outcome is unknown is never sent again. | Repeat it after a failure. | `EX-010`. Test Koha, 26.11, 2026-12-04: the same payment sent a second time answered 201 again and left the patron with a credit of 30, also when the request named the debit's account line. So Koha does not recognize a repeated payment, and a repeat after a lost answer could record the money twice. |
| When the payment is not confirmed, the add still answers 201, with the state `not_confirmed`, and the page warns staff. | Answer with an error. | The member exists. After an error staff would choose "Add member" again and get "IC already registered", which says nothing about the fee. Minioasis has no route that records a payment later, so the maintainer records it in Koha. The consequence is that this member may be unable to borrow until the maintainer has done that. |
| The enrolment fee is a JSON number, and the frontend shows it with two decimal places and without a currency sign. | A string, or a currency sign. | Koha's list returns `enrolment_fee` as a number or `null`. The library has one currency, which staff know. |
| The member's record is read with `GET /patrons/{patron_id}` and the header `x-koha-embed: extended_attributes`, in one call. | A second call for the attributes. | Test Koha, 26.11, 2026-12-04: the call answered 200 with `extended_attributes` as an array, as the official contract's `x-koha-embed` list for this operation allows. A missing patron answered 404 with `error_code` `not_found`. |
| `getMember` returns a field as `null` when Koha holds no value, and never fails for a record that lacks a field of the form. | Answer 502 for an incomplete record. | A migrated member may lack a field, and staff must still see the record. |
| The card number in the API is Koha's value, and the frontend adds the zeros. | The backend pads it. | The maintainer: the zeros are only presentation. Showing a value is the frontend's own logic (`FE-006`). |
| Minioasis sends no `x-koha-override`. Koha's own preferences decide whether a welcome email is sent. | Always suppress the welcome email. | Koha's source, `add`: the email is sent only when the preference `AutoEmailNewUser` is on and the patron has an email address. That is the maintainer's setting in Koha, and Minioasis has no reason to override it. |
| The create request is sent one time. It is never sent again, not after a 401 and not after a timeout. After a 401 on it, the cached token is discarded, so that the next request gets a new one. | Retry after a 401, as for a GET. Or keep the token after a 401 on a write, as the code does today. | `EX-010`. Today `KohaBearerHandler` discards the token only after a 401 on a GET, so a token that Koha has revoked would fail every create until a GET happened. |
| The two list requests are sent without a request body, and their focused contracts leave the body out. This pull request amends `EX-002` to allow that for a GET operation. | An exception to `EX-002` for each contract. Or send the body `{}`, as the official contract allows. | 118 of the 193 GET operations of the official contract carry such a body, so an exception would be needed again and again, and the rulebook says to change the rule then. RFC 9110, section 9.3.1: content in a GET request has no defined meaning, and a proxy may reject the request. Test Koha, 26.11, 2026-12-04: both lists answered 200 without a body, and 400 with the body `null`, which the generated client would send. |
| A request whose content type is not `application/json` is answered 400 `invalid_request`. | 415. | The contract then needs no further status, and staff never see this failure, because the frontend always sends JSON. |
| The two lists are read with `_per_page=-1`, which returns every entry. | Koha's default page of 20. | A library with more than 20 groups would lose some without a sign. Test Koha, 26.11, 2026-12-04: both requests answered 200 with `_per_page=-1`. |
| The routes, the public codes, and the text of part 3. "Member" is the word in the API and on the screen, and "patron" is Koha's word. | None. | The wording is the agent's, for the maintainer to accept with this brief (`ER-003`). |

**Needs your decision**

None.

**Least sure of**

- **The card number after the migration.** Koha's source at `v26.11.00`, `Koha/Patron.pm`, `fixup_cardnumber`: the new number is 1 more than the larger of Koha's counter and the highest card number that consists of digits only. So the numbering continues the present sequence only if the present members are in Koha, with plain numbers, before the first member is added. Generation itself was seen on the test Koha; the continuation after an import was not.
- **The duplicate IC depends on two settings.** The protection needs the type `IC` to be set to unique and `autoMemberNum` to be on in each Koha (`koha-config.md`). Minioasis does not read either setting.
- **The payment of the enrolment fee.** The brief assumes that every member pays the fee at enrolment. A member who pays later would be recorded as paid. Koha records the service account as the user of every payment, so Koha does not show which staff member collected the money.
- **A payment that was not confirmed has no remedy in Minioasis.** The maintainer reads the member's account in Koha and records the payment there. The same holds for a member whose add answer was lost (part 8).
- **A lost answer.** After a failure, staff cannot find the member in Minioasis, because no route searches members. Until one exists, the maintainer reads the record in Koha (part 8).

## 5. Not included

- **Managing member types and their fees.** Brief 004.
- **Finding, editing, renewing, and deleting a member, and the final appearance of the member's page.** Each is a later brief. Finding a member is the natural next one, because of the lost answer (part 8).
- **Every other payment.** Recording a payment later, for example after a payment that was not confirmed, showing what a member owes, and fines and renewal fees are a later brief.
- **Managing groups.** The maintainer keeps the values of `Bsort1` in Koha.
- **A "State" field.** Koha has none.
- **A sign-in for the member.** The maintainer plans it outside Koha. The link to Telegram of the present system is also left out.
- **A photo, a date of birth, a second address, and a guarantor.**
- **Printing a member card.**

## 6. Behaviors that must have a test

`[K]` marks a behavior that also has a check against the test Koha (`TS-013`). Each such check deletes the patron that it creates. Koha refuses to delete a patron who owes money (409 in Koha's contract), so a check first records a payment for a charge that is still open. The checks of behaviors 1, 9, 10, 13, 14, 21, and 25 need what `koha-config.md`, section 2, lists in the test Koha. The test Koha must hold one member type with the fee 0 and one with a fee of more than 0. The checks take both from Koha's list. The check of behavior 25 uses the one with a fee, and every other check uses the one without. The calls that set a check up and clean it up are handwritten and exist only in the tests.

**Add member**

1. A valid request with every field, for a member type whose fee is 0, returns 201 with the new member's Koha number, card number, first name, and last name, the enrolment fee 0, and the state `none`. Koha then holds a patron with each field as the mapping of part 3 says, and a card number that Koha generated. `[K]`
2. A valid request without the optional fields returns 201, and the request to Koha holds none of `other_name`, `email`, `address`, `address2`, `city`, `state`, `postal_code`, `country`, and `staff_notes`.
3. The request to Koha always has the header `x-confirm-not-duplicate: 1`, the `library_id` of the setting, a `userid` of `mo-` and 32 hexadecimal digits that differs between two requests, and no `x-koha-override`. Its body holds no field other than those of the mapping of part 3: the test names `cardnumber`, `autorenew_checkouts`, and `check_previous_checkout`.
4. Each invalid field returns 400 with the code of its row in part 3, and Koha is not called. The test names, for each required text field: missing, `null`, an empty string, three spaces, and one character more than the maximum. For each optional field, each part of the address included: one character more than the maximum; an optional field that is missing, `null`, or three spaces is absent, not invalid. For the dates: `2026-02-30`, `04/12/2026`, and an Expiry Date equal to Date Enrolled. For the gender: `M` and `other`. For the IC: `900101-01-123!` and 33 letters. For the email: `a`, `@a`, `a@`, `a@b@c`, and `a b@c`. For the IC also: a non-breaking space inside it. For the note: `5 > 3` and `a<b`. For the postcode: 33 characters. A number in a text field, an unknown property `foo` in a valid body, no body, `[]`, text that is not JSON, and the content type `text/plain` each return 400 `invalid_request`.
5. When two fields are not valid, the answer names the one that is earlier in the table of part 3. An unknown member type together with the gender `x` returns `members.invalid_gender`, and Koha is not called.
6. White space around each text field is removed before the field is checked and sent: the first name `"  Mei Ling  "` is sent to Koha as `Mei Ling`, and a member type with a space on each side is found in Koha's list. The gender `" male "` and the date `" 2026-12-04"` return 400. The IC `900101-01-1234` and the IC `s 1234567 a` are sent to Koha as `900101011234` and `S1234567A`.
7. A member type that is not in Koha's list returns 400 `members.invalid_member_type`, and the groups are not read. A group that is not in Koha's list returns 400 `members.invalid_group`. A code that differs from Koha's only in letter case is not in the list. In every case `POST /patrons` is not sent.
8. Each Koha answer in the translation table of part 3 gives the outcome and the status in its row. The test names: 400 `attribute_not_unique`; 401; 403; 429, 500, 503, a connection failure, a cut-off response, the deadline expiring; 301, a 400 without `error_code`, a 400 with `invalid_attribute_type`, 404, 409, a 201 with `cardnumber` `null`, a 201 with an empty `cardnumber`, a 201 without `patron_id`, a 201 without `surname`, an unreadable body. A 201 whose `self_renewal_available` is the number 0, as the test Koha sends it, is "Added". A 201 whose `surname` is `TAN` for the request's `Tan` returns the last name `TAN`.
9. A request with the IC of an existing patron returns 409 `members.ic_already_registered`, and Koha holds no second patron. `[K]`
10. Two members with the same first name and last name, each of 255 characters, and different ICs are both added. `[K]`
11. The create request is sent exactly one time for each of: a 401, a 503, a connection failure, and an expired deadline. After the 401, the cached token is discarded, and the next request to Koha asks for a new token.
12. A failure of either list request during a create gives the status of its row, and `POST /patrons` is not sent.

**The lists**

13. The member types are the entries of Koha's list whose `category_type` is not `S`, each with its code, name, and enrolment fee. A category of the type `S` is not in the list, and its code as the member type of an add returns 400 `members.invalid_member_type`. The request to Koha carries `_per_page=-1` and no body. `[K]`
14. The groups are the entries of Koha's list for `Bsort1`, each with its code and description. The request to Koha carries `_per_page=-1` and no body. `[K]`
15. Each failure answer of Koha gives the status that the last three rows of the translation table say, for both lists: 401, 403, 429, 500, 503, a connection failure, the deadline expiring, 301, 404, a body that is not an array, an entry without a code.

**Configuration, errors, and logging**

16. The backend refuses to start when `MINIOASIS_KOHA_LIBRARY_ID` is missing, empty, or longer than 10 characters.
17. The category "Conflict" gives 409, in the shape of brief 001, behavior 19. The test of `ER-011` fails in CI when a definition of this category has no message.
18. No log line holds a value of any request field, a value of a member's record other than the Koha number, or the text of Koha's `error` property, on the success paths of behaviors 1, 21, and 25 and on each failure path of behaviors 4, 8, 9, 24, and 27. The log line of a failure holds the route of the request.

**The lists, continued**

19. When Koha's list is empty, each list route returns 200 with an empty list.
20. Each list is ordered as part 3 says: the names `adult`, `Zebra`, and `Adult` with the codes `B`, `C`, and `A` come out in the order of the codes `A`, `B`, `C`. An entry whose name is `null` or empty has its code as its name. An `enrolment_fee` of `null` is returned as 0, and one of `-1` or `"x"` is an invalid response.

**Get member**

21. The Koha number of a member that was added with every field returns 200 with each field as it was sent, the IC in its normalized form, the gender as `male` or `female`, and the card number as Koha holds it. The request to Koha carries the header `x-koha-embed: extended_attributes`. `[K]`
22. A patron that lacks fields returns 200 with `null` for each: no `other_name`, an empty `extended_attributes`, a `gender` of `null` or `X`, a `cardnumber` of `null`, and a `staff_notes` of `""`.
23. A Koha number that Koha does not have returns 404 `members.not_found`, with the number in the detail. `[K]`
24. Each invalid id returns 400 `members.invalid_identifier`, and Koha is not called: `0`, `-1`, `01`, `1.0`, `abc`, `2147483648`. Each failure answer of Koha gives the status of its row: 401, 403, 429, 500, 503, a connection failure, the deadline expiring, 301, a 404 with an HTML body, a 200 whose `patron_id` is another number, a body that is not an object.

**The payment of the enrolment fee**

25. An add with a member type whose fee is more than 0, for example 30, returns 201 with that enrolment fee and the state `recorded`. Minioasis sends `POST /patrons/{patron_id}/account/credits` exactly one time, for the patron that Koha created, after the create, with a body of exactly `amount` with that fee, `credit_type` `PAYMENT`, the `library_id` of the setting, and `account_lines_ids` with the debit of the fee; a deposit is added as brief 060, rule 2, says. Koha then holds the balance 0 for that patron. `[K]`
26. An add with a member type whose fee and deposit are 0 returns 201 with the state `none`, and no payment request is sent.
27. Each failure of the payment request returns 201 with the member and the state `not_confirmed`, and the payment request is sent exactly one time: 400, 401, 403, 404, 429, 500, 503, 301, a token that cannot be obtained, a connection failure, a cut-off response, and the deadline expiring. After the 401, the cached token is discarded. When the create is not translated as "Added", no payment request is sent: the test names 400 `attribute_not_unique`, 503, and a 201 with `cardnumber` `null`. The log line of each failure of the payment holds the patron's Koha number and the internal code of part 3: `koha.authentication_failed` for the 401, `koha.unavailable` for the 503, and `koha.invalid_response` for the 404.

## 7. How it will be built

Three layers, as `AR-001` describes, in a new feature folder `Members` in each project. Application holds the four use cases, the field rules, the gateway interfaces, the result and outcome types, the error definitions, and the new category. Api holds the four endpoints, the 409 row in the one mapper, and the new messages in `errors.en.json`. Koha holds the three focused contracts, their generated clients, the adapters that translate Koha's answers, and the new setting with its startup check.

`KohaBearerHandler` changes as behavior 11 says.

Six points need handwritten code beside the generated clients. A spike with NSwag 14.7.1 on 2026-12-04 showed two of them, "The create request" and "The answers that hold a patron":

- **The create request.** The generated `Patron` type would also send properties with default values, such as `autorenew_checkouts: false`, and the test Koha stored that value. The adapter makes sure that the body holds only the fields of the mapping (behavior 3), by the serializer settings of the generated client, which can leave out a property that was not set. This has not been tried. If it cannot produce exactly that body, the coder stops and reports, as `docs/process.md`, section 6, says.
- **The payment request.** The same holds for its body, which has exactly `amount`, `credit_type`, `library_id`, and `account_lines_ids` (behavior 25). Koha's type for it also has `payment_type`, `date`, `description`, and `note`. Koha stores a `date` that it receives, and a `payment_type` of `null` does not pass Koha's own check of the body, so none of these may be sent (Koha's source at `v26.11.00`, `Koha/REST/V1/Patrons/Account.pm`, `add_credit`, and `api/v1/swagger/definitions/patron_account_credit.yaml`). The generated type for this body has not been tried. If the generated client cannot produce exactly that body, the coder stops and reports.
- **The answers that hold a patron.** The generated create method returns an untyped object, and the test Koha's answer holds `"self_renewal_available": 0` where Koha's contract says boolean, so a read into the generated type fails. The adapters read only the fields that part 3 names from the answer of the create and of the read.
- **The header `x-koha-embed`.** `backend/nswag.json` excludes it, because NSwag 14.7.1 generates code for it that does not compile. The adapter adds the header to the read request itself.
- **The answer of the payment.** The adapter reads only the status of Koha's answer to the payment request, and no property of its body, so that a property whose type differs from Koha's contract cannot turn a recorded payment into one that is not confirmed. If the generated client cannot be used in that way, the coder stops and reports, as `docs/process.md`, section 6, says.
- **The order of the checks.** Api refuses a field with the wrong JSON type itself, with `invalid_request`, before Application checks the fields in the order of part 3 (`ER-004`).

| Component and project | Package | Version (backend only) | Why |
| --- | --- | --- | --- |
| — | none | — | The capability needs no new package in either component. |

- **Backend:** `Minioasis.Application/Members/`, `Minioasis.Api/Members/`, `Minioasis.Koha/Members/`, the generated clients in `Minioasis.Koha/Generated/Patrons/`, `Minioasis.Koha/Generated/PatronCategories/`, and `Minioasis.Koha/Generated/AuthorisedValues/`, the mapper and `errors.en.json` in Api, `KohaBearerHandler`, the Koha options, and the tests in the three test projects. The test Koha checks are in `Minioasis.Koha.Tests/TestKoha/`.
- **Frontend:** a page for the route `/members/new`, a page for the route `/members/:id`, the sidebar entry "Add member", and the shadcn/ui components that the pages need, copied in as `FE-001` describes. The pages call the four operations through the one API client and hold their state in React state. The add page passes the enrolment fee and the state of the payment of the answer to the member's page through the router's navigation state, so that the panel "Member added" shows only after an add.
- **Contracts:** `contracts/patrons.openapi.json` with `addPatron`, `getPatron`, and `addPatronCredit`, `contracts/patron_categories.openapi.json` with `listPatronCategories`, and `contracts/authorised_values.openapi.json` with `listAuthorisedValues`, each copied faithfully from the official contract (`EX-002`), without the request body of the two lists, as part 3 says. Generation (`EX-003`), in `backend/`: `dotnet nswag run nswag.json /variables:Contract=patrons,Feature=Patrons,FeatureSingular=Patron`, `dotnet nswag run nswag.json /variables:Contract=patron_categories,Feature=PatronCategories,FeatureSingular=PatronCategory`, and `dotnet nswag run nswag.json /variables:Contract=authorised_values,Feature=AuthorisedValues,FeatureSingular=AuthorisedValue`.
- **Documentation:** `docs/running.md` gains `MINIOASIS_KOHA_LIBRARY_ID`. What Koha must hold is in `koha-config.md` already. `docs/running.md` also says how to recognize a wrong `MINIOASIS_KOHA_LIBRARY_ID`: every add answers 502, and the log line of `members.add` holds Koha's status 400 without an `error_code`.

## 8. Failure and retry

- **The create request is sent to Koha one time** (`EX-010`). Minioasis never repeats it. The same holds for the payment request.
- **The payment request fails, or its answer is lost.** The member exists, and staff see the member's page with the warning of part 2, step 4. Koha may hold the fee as owed or as paid. Minioasis does not send the payment again, because Koha would record a second payment as a credit (part 4). The maintainer reads the member's account in Koha. If the account holds a payment that is not yet applied to the charge, the maintainer applies it. Koha stores a payment and applies it in two steps (Koha's source at `v26.11.00`, `Koha/REST/V1/Patrons/Account.pm`, `add_credit`), so a failure between them can leave that state. Only if the account holds no payment does the maintainer record one.
- **The browser abandons the request after the create.** By `ER-009` the work stops, so Minioasis may send no payment and writes no failure to the log. Koha may then hold the fee as owed, or as paid if the payment request had already reached Koha. When the work stops after the create succeeded, Minioasis writes one information log line with the operation name `members.add` and the patron's Koha number, so that the maintainer can find the member.
- **The create answer is lost, and the patron was created.** Minioasis sent no payment request, so Koha holds the fee as owed. When staff repeat the add, the answer is "IC already registered", and no payment is recorded then either. The maintainer, who checks that record in Koha anyway, also records the payment.
- **A list request fails, or Koha itself refuses or fails** (401, 403, 429, Koha's own 500). Staff see "Internal error". Nothing changed in Koha. A 502 or 504 from a proxy in front of Koha is different: Koha may have created the patron.
- **The answer is lost** between Koha and Minioasis (a connection failure, a cut-off response, or the 10 second deadline of brief 001), or between Minioasis and the browser (part 2, step 9, third case). Koha may or may not have created the patron.
- **Koha answers 400, 404, or 409 to the create** (502). Staff see "Internal error". Koha's transaction created nothing.
- **Koha answers 201, and Minioasis cannot use the answer** (502). Staff see "Internal error". The patron exists, and Minioasis sends no payment, so Koha holds the fee as owed. When the cause is that `autoMemberNum` is off, the patron has no card number, and the maintainer corrects the setting and the patron in Koha.
- **Koha stores all of a patron or nothing.** The patron and its IC are stored in one database transaction (part 4), so no patron exists without its IC.
- **Repeating.** The form keeps what staff typed, and staff choose "Add member" again. If the first request created the patron and has finished, the IC is taken, and the answer is "IC already registered": nothing is created twice. If the first request created nothing, the member is added now.
- **A repeat while Koha still works on the first request,** which can happen after the 10 second deadline. Koha makes the second create wait for the first, because both lock the card number counter, and then refuses it (part 4; test Koha, 26.11, 2026-12-04: 15 times four simultaneous creates with one IC, one member each time). This holds only while `autoMemberNum` is on and the type `IC` is unique. It is not an absolute guarantee (part 4): in the moment after a restart of Koha, two simultaneous creates could both succeed, and the maintainer would then remove the second record in Koha.
- **What "IC already registered" after a failure means.** A patron with this IC is in Koha. It is the member that the first request added, or an earlier record with the same IC, for example after a typing mistake. Minioasis cannot find that record (part 4, "Least sure of"), so staff ask the maintainer to check it in Koha, to read its card number, and to record the payment of the enrolment fee if Koha holds the fee as owed.
- **The member's page fails after a successful add.** The member exists. The page shows the panel "Member added", with the warning about the payment if there is one, and below it the failure with "Try again", which reads the record again and changes nothing.

## Acceptance

<Added at transfer.>
