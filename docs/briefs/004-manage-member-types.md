- **Access:** Level 2
- **Last Updated:** 2026-12-27

# 004 — Manage member types

- **Status:** built
- **Changes data in Koha:** yes
- **Related:** `docs/briefs/003-add-member.md`, which is `approved` and which this brief changes in two places: the route `listMemberTypes` gains six values (part 3), and the add member form sets Expiry Date from the membership length (part 2, step 10). This brief also uses its error category "Conflict". `docs/briefs/001-get-item.md` (the Koha connection and the API error contract), `docs/briefs/002-staff-access-control.md` (who may call the API), `limitation.md` (a patron category cannot be changed or deleted)

A member type is a Koha patron category together with one set of Koha circulation rules. The patron category holds the name, the enrolment fee, and the membership length. The circulation rules hold the book limit, the loan days, the renewals, the renewal days, and the overdue fine per day. Minioasis stores nothing itself.

## 1. Goal

Staff can see every member type with its eight values, add a member type, and change the limits of a member type in Minioasis, so that the maintainer is the only person who opens Koha, and only for the three values that Koha's REST API cannot change.

## 2. What people do and see

1. Staff choose "Member types" in the sidebar. The page, at the address `/member-types`, shows a table with one row for each member type, ordered by name, and these columns: Name, Book limit, Enrolment fee, Membership (months), Loan days, Renewals, Renewal days, Fine per day. The two amounts are shown with two decimal places. A value that Koha does not hold for the type is shown as "Not set". When there is no member type, the page shows "No member types yet." in place of the table. Above the table is the button "Add member type". Each row has the button "Change".
2. If the list cannot be loaded, the page shows the failure in place of the table, as brief 003, part 2, step 9, describes it, and a "Try again" button.
3. **Add.** "Add member type" opens a form with eight fields, all required, in this order: Name (text), Book limit, Enrolment fee, Membership (months), Loan days, Renewals, Renewal days, Fine per day (numbers). Each number field is an HTML number input, and a number field whose content the browser does not read as a number counts as empty. Below the form is the note "The name, the enrolment fee, and the membership length cannot be changed here later, and a member type cannot be deleted here. The maintainer does both in Koha." Staff choose "Add". The page checks the form before it sends it, and handles a press while it waits for the answer, as brief 005, part 2, describes.
4. **The type was added.** The form closes, the table is loaded again, and it shows the new type.
5. **A field is not valid, or the name is taken.** A panel above the form shows the title and the detail of part 3, and the field has the keyboard focus. For "Name already used", that is the name. The form keeps what staff typed.
6. **A server failure, or no usable answer, after "Add".** The panel shows the failure as brief 003, part 2, step 9, describes it, and below it: "The member type may have been added. Close this form and look at the list. If the type is there with values that are not set, wait one minute, then choose Change and set them." The form keeps what staff typed (part 8).
7. **Change.** "Change" opens a form for that type. The name, the enrolment fee, and the membership length are shown and cannot be changed, with the note "The maintainer changes these three values in Koha." The five other fields are filled in with the type's present values, and a value that is "Not set" is empty. All five are required. Above "Save" is the note "A change to the loan days or the renewal days applies to loans and renewals that are made after it. Loans that exist keep their due date. A changed fine per day applies to every loan that is overdue and not yet returned." Staff choose "Save". The rules of step 3 for checking the form and for waiting apply.
8. **The change was saved.** The form closes, and the table is loaded again.
9. **A field is not valid.** As step 5. **The type no longer exists.** The panel shows "Member type not found" and the detail of part 3. **A server failure, or no usable answer.** The panel shows the failure, and below it: "The change may have been saved in part. Wait one minute, then choose Save again." The form keeps what staff typed.
10. **The add member form** (brief 003, part 2, step 1) gains one behavior. When staff choose a member type that has a membership length, or change Date Enrolled while such a type is chosen, the form sets Expiry Date to Date Enrolled plus that many calendar months. When the resulting month has no such day, it is the last day of that month. Staff can still change Expiry Date afterwards. A type without a membership length, and an empty Date Enrolled, leave Expiry Date as it is.
11. When the sign-in has ended, the rule of `FE-004` applies, as on every page.

## 3. The API

| Method | Route | Success | Operation in `contracts/minioasis.openapi.json` |
| --- | --- | --- | --- |
| GET | `/api/v1/member-types` | 200 | `listMemberTypes` (brief 003), changed |
| POST | `/api/v1/member-types` | 201 | `addMemberType` |
| PUT | `/api/v1/member-types/{id}/limits` | 204 | `setMemberTypeLimits` |

The requests, the response fields, and their types are written only in the contract. This pull request changes the contract too (`docs/process.md`, section 3).

- **`GET /api/v1/member-types`** keeps what brief 003 says: the patron categories whose category type is not "Staff", each with its code, its name, and its enrolment fee, in the order of brief 003. Each entry gains six values: the membership length in months, the book limit, the loan days, the renewals, the renewal days, and the fine per day. Each of the six is `null` when Koha holds no usable value. The route now reads the circulation rules from Koha as well, so it makes two requests to Koha. The check of the member type inside `addMember` (brief 003) still reads only the patron categories, so an add of a member makes no request for the circulation rules.
- **`POST /api/v1/member-types`** takes the eight values of the form and answers with the new member type, in the shape of an entry of the list. The `id` of the answer is the code that Minioasis derived. The name is the name of the request without the white space around it. The seven other values are the values of the request. No value of the answer is taken from Koha's answers.
- **`PUT /api/v1/member-types/{id}/limits`** takes the code of a member type in the address and the five limits in the body, and answers without a body. It sets all five each time.

**What makes a field valid.** Minioasis first removes the white space around the name, as brief 003, part 3, defines white space and a character. A number is a JSON number. A string that holds a number, such as `"3"`, is not valid: it has the wrong JSON type. Both kinds of number are judged by their exact decimal value, not by how they are written. A whole number is a JSON number whose value has no fraction: `3`, `3.0`, and `3e0` are valid, and `3.5` is not. An amount is a JSON number whose value is a whole multiple of 0.01: `10.5`, `10.50`, `10.500`, and `1e2` are valid, and `1.005` is not. Minioasis checks the fields in the order of the table, without a call to Koha, and answers with the first failure. A field that is missing or `null` is not valid, and gets the code of its row. A field with the wrong JSON type gets 400 `invalid_request`. A property of the body that the contract does not name makes the request invalid: the backend answers 400 `invalid_request`.

| Field | Valid when | Public code when not | In `addMemberType` | In `setMemberTypeLimits` |
| --- | --- | --- | --- | --- |
| The body | The content type is `application/json`, and the body is a JSON object. | `invalid_request` | yes | yes |
| Name | 1 to 50 characters | `member_types.invalid_name` | yes | no |
| Book limit | a whole number from 0 to 99 | `member_types.invalid_book_limit` | yes | yes |
| Enrolment fee | an amount from 0 to 9999.99 | `member_types.invalid_enrolment_fee` | yes | no |
| Membership (months) | a whole number from 1 to 120 | `member_types.invalid_membership_months` | yes | no |
| Loan days | a whole number from 0 to 365 | `member_types.invalid_loan_days` | yes | yes |
| Renewals | a whole number from 0 to 99 | `member_types.invalid_renewals` | yes | yes |
| Renewal days | a whole number from 0 to 365 | `member_types.invalid_renewal_days` | yes | yes |
| Fine per day | an amount from 0 to 999.99 | `member_types.invalid_fine_per_day` | yes | yes |

**Add, after the fields have passed.** Minioasis reads Koha's patron categories.

1. If a member type, which is a category that is not of the type "Staff", has the same name, the answer is 409 `member_types.name_taken`. Two names are the same when they are equal after the white space around each is removed, compared without regard to letter case by ordinal comparison. The name of an existing type is the name that the list shows, so a category without a name in Koha has its code as its name (brief 003).
2. Minioasis derives the code. It takes from the name, in order, every character that is an ASCII letter or an ASCII digit, makes the letters upper case, and keeps the first 10 characters. If nothing remains, it takes `TYPE`. If no category in Koha, of any type, has this code, compared without regard to letter case, this is the code. Otherwise Minioasis tries the numbers 2, 3, 4, and so on: each candidate is the start of the first result, cut so that the candidate has at most 10 characters, followed by the number. The first candidate that no category has is the code. The name "3-book member" gives `3BOOKMEMBE`, and a second type that leads to the same result gets `3BOOKMEMB2`.
3. Minioasis creates the patron category with the code, the name, the enrolment fee, the membership length, and the category type "Adult".
4. Minioasis sets the circulation rules of the new category, as "Change" does.

**Change, after the fields have passed.** Minioasis reads Koha's patron categories. When no category that is not of the type "Staff" has exactly the code of the address, compared with regard to letter case, the answer is 404 `member_types.not_found`. Otherwise Minioasis sets the circulation rules.

Each call to Koha has its own deadline of 10 seconds (brief 001). An add makes three calls and a change makes two.

| Situation | HTTP status | Public code | Title / detail shown to staff |
| --- | --- | --- | --- |
| The content type is not `application/json`, or the body is not a JSON object | 400 | `invalid_request` | "Invalid request" / "The request is not in the form that Minioasis expects." |
| Name | 400 | `member_types.invalid_name` | "Invalid name" / "The name must have from 1 to 50 characters." |
| Book limit | 400 | `member_types.invalid_book_limit` | "Invalid book limit" / "The book limit must be a whole number from 0 to 99." |
| Enrolment fee | 400 | `member_types.invalid_enrolment_fee` | "Invalid enrolment fee" / "The enrolment fee must be an amount from 0 to 9999.99, with at most two decimal places." |
| Membership (months) | 400 | `member_types.invalid_membership_months` | "Invalid membership length" / "The membership length must be a whole number of months from 1 to 120." |
| Loan days | 400 | `member_types.invalid_loan_days` | "Invalid loan days" / "The loan days must be a whole number from 0 to 365." |
| Renewals | 400 | `member_types.invalid_renewals` | "Invalid renewals" / "The renewals must be a whole number from 0 to 99." |
| Renewal days | 400 | `member_types.invalid_renewal_days` | "Invalid renewal days" / "The renewal days must be a whole number from 0 to 365." |
| Fine per day | 400 | `member_types.invalid_fine_per_day` | "Invalid fine per day" / "The fine per day must be an amount from 0 to 999.99, with at most two decimal places." |
| Another member type already has that name | 409 | `member_types.name_taken` | "Name already used" / "Another member type already has this name." |
| No member type has the code of the address | 404 | `member_types.not_found` | "Member type not found" / "No member type was found with this identifier." |
| Minioasis cannot authenticate to Koha | 500 | `internal_error` | "Internal error", no detail |
| Koha's answer cannot be used | 502 | `internal_error` | "Internal error", no detail |
| Koha is unavailable | 503 | `internal_error` | "Internal error", no detail |

The answers of brief 002 (401, the two 403 answers, and its 503) and the 404 and 405 of brief 001 apply to the three routes unchanged. The 409 uses the error category "Conflict" that brief 003 adds to `ER-004`.

**Internal codes, logged only:** the three `koha.*` codes and `system.unexpected` of brief 001. The log line of a failure names the route of the request, as brief 001, behavior 22, says.

**Koha operations**

| Operation | Read or write | Focused contract |
| --- | --- | --- |
| `GET /patron_categories` (`listPatronCategories`), as brief 003 uses it | read | `contracts/patron_categories.openapi.json` (brief 003) |
| `POST /patron_categories` (`addCategory`) | write | `contracts/patron_categories.openapi.json`, which gains the operation |
| `GET /circulation_rules` (`listCirculationRules`), with `effective=false`, without a paging parameter, and without a request body | read | `contracts/circulation_rules.openapi.json` |
| `PUT /circulation_rules` (`setCirculationRules`) | write | `contracts/circulation_rules.openapi.json` |

**What Minioasis sends to Koha.**

- `POST /patron_categories`: a body with exactly five fields: `patron_category_id` (the code), `name`, `enrolment_fee`, `enrolment_period` (the months), and `category_type` with the value `A`.
- `PUT /circulation_rules`: a body with `context` and exactly seven rules. The context is `patron_category_id` with the code, `library_id` with `*`, and `item_type_id` with `*`, so that the rules hold for every library and every item type.

  | Value | Koha rule | Sent as |
  | --- | --- | --- |
  | Book limit | `maxissueqty` | the number |
  | Loan days | `issuelength` | the number |
  | (fixed) | `lengthunit` | `days` |
  | Renewals | `renewalsallowed` | the number |
  | Renewal days | `renewalperiod` | the number |
  | Fine per day | `fine` | the number |
  | (fixed) | `chargeperiod` | `1`, so that the fine is charged for each day |

**How Koha's answers are translated** (`ER-010`). The last three rows are the same for all four operations.

| Koha's answer | Internal outcome | Status the client gets |
| --- | --- | --- |
| `POST /patron_categories`: 201 with a JSON object whose `patron_category_id` is the code that was sent | Created | continues with the rules |
| `PUT /circulation_rules`: 200 with a JSON object | Set | 201 for an add, 204 for a change |
| `GET /circulation_rules`: 200 with a JSON array | The rules | 200 |
| A token cannot be obtained; 401; 403 | Authentication failed | 500 |
| 429; any 5xx; a connection failure; a response that is cut off; the deadline expires | Unavailable | 503 |
| Any 3xx; any other status, including every 400, 404, and 409; a 201 or 200 that is not as the first three rows say; a body that cannot be read | Invalid response | 502 |

**How the rules are read for the list.** From the answer of `GET /circulation_rules`, Minioasis uses, for each member type, only the entry whose `context` has the type's code as `patron_category_id`, `*` as `library_id`, and `*` as `item_type_id`. Every other entry is ignored, also Koha's default rule. A member type without such an entry has `null` for its five limits. An entry that is not a JSON object, or has no `context` object, is an invalid response. Koha returns rule values as strings (test Koha, 26.11, 2026-12-04: `"21"`, `"0.5"`). A whole-number value is usable when it is a string of 1 to 9 ASCII digits, or a JSON number without a fraction from 0 to 999999999. A fine is usable when it is a string of ASCII digits with at most one `.` and at least one digit, or a JSON number, and its value is 0 or more. Every other value, such as `null`, `""`, or `abc`, gives `null` for that limit. A fine string has at most 12 characters, and a longer one is not usable. Two limits also depend on a second rule of the same entry, because their meaning does: the loan days, the renewal days, and the fine per day are `null` unless the entry's `lengthunit` is the string `days`, because Koha also takes the unit of the fine from `lengthunit` (Koha's source at `v26.11.00`, `C4/Overdues.pm`, `CalcFine`). The fine per day is also `null` unless the entry's `chargeperiod` is `1` or `"1"`. An entry that Minioasis wrote always has both. The membership length is the category's `enrolment_period` when that is a JSON number without a fraction and above 0, and `null` otherwise.

**Configuration:** none.

**What Koha must hold.** `koha-config.md` gains section 3 in this pull request: the permissions that the service account needs for these operations, which a superlibrarian has, and the rule that nobody sets circulation rules by hand in Koha for a member type or for a single library or item type.

**Security**

- **Who may call it:** only the staff member of brief 002. Every signed-in staff member may add and change member types (the maintainer, part 4). Nothing is added.
- **Koha's service account** needs, beyond brief 003: `parameters: manage_patron_categories` for the create, and `parameters: manage_circ_rules` together with `parameters: manage_circ_rules_from_any_libraries` for the rules (Koha's source at `v26.11.00`, `Koha/REST/V1/CirculationRules.pm`, `set_rules`: rules for all libraries need the second permission). The account is a superlibrarian (brief 003), so it has them.
- **Patron data returned:** none. A member type holds no data about a person.
- **Logging.** A log line may hold the trace identifier, the route, Koha's status, Koha's `error_code`, the name of the field that was not valid, and the code of the member type. It holds no token and no credential.

## 4. Decisions

**Made by the maintainer**

| Decision | Reason | Date |
| --- | --- | --- |
| A member type holds a name, a book limit, an enrolment fee, a membership length in months, loan days, and renewals. | The values that the library's present system keeps on a member type. | 2026-12-04 |
| The length of a renewal is its own value for each type, separate from the loan days. | The maintainer's choice. The agent recommended one number for both. | 2026-12-04 |
| A member type also sets the overdue fine per day. | The maintainer's choice. The agent recommended to leave the fine to a later brief on fines, because Koha then adds charges that Minioasis cannot yet show or collect. The consequence is in "Least sure of". | 2026-12-04 |
| The book limit is one total for all kinds of items. Each member type has its own limit. | The names of the types, such as "3-book member". | 2026-12-04 |
| The maintainer changes the name, the enrolment fee, and the membership length of an existing member type in Koha, and deletes a type there. | Koha's REST API cannot change or delete a patron category (`limitation.md`). These values change rarely, and a Koha plugin or storage in Minioasis would add software to maintain. | 2026-12-04 |
| A book limit of 0 is allowed. A patron of such a type cannot check out any book; Koha refuses the checkout, and staff see "Book limit reached" (brief 007). | The maintainer's choice of 2026-12-22, for patrons who only read in the library. The limit was 1 to 99 before, without a recorded reason. Koha's source at `v26.11.00`, `C4/Circulation.pm`, `TooMany` and `CanBookBeIssued`: a `maxissueqty` of 0 refuses every checkout with the code `TOO_MANY`, which brief 007, rule 4, already translates. Brief 051, rule 1, gives such a type no fine cap. Staff should also set its reservations to 0, because a reserved book could not be checked out; Minioasis does not enforce this. | 2026-12-22 |
| Loan days of 0 and renewal days of 0 are allowed. A book checked out with 0 loan days is due at 23:59 on the day of the checkout, or on the next open day when that day is closed. A renewal with 0 renewal days uses one renewal and makes the book due on the day of the renewal (brief 021, decision 7). | The maintainer's choice of 2026-12-23, so that a type whose patrons cannot check out books (book limit 0) does not need loan days and renewal days that mean nothing. The range was 1 to 365 before, without a recorded reason. Koha's source at `v26.11.00`, `C4/Circulation.pm`: `CalcDateDue` adds the rule's number of days to the start date and sets the time to 23:59, and 0 has no special meaning there; `AddRenewal` starts a renewal from the due date while `ManualRenewalPeriodBase` is `date_due`. Since brief 021, decision 7 (2026-12-27), that preference is "the current date". | 2026-12-23 |
| A member type is a patron category that is not of Koha's category type "Staff". | So that the service account's category is never offered to staff. | 2026-12-04 |
| Minioasis derives the code of a new type from its name. Staff do not type it. | Staff never see the code again. | 2026-12-04 |
| Every signed-in staff member may add and change member types. | Minioasis has no staff roles. | 2026-12-04 |
| Minioasis takes no measure in its code against two saves that overlap in Koha and store a rule twice. | It needs two saves at the same instant on a type without limits, which one staff member at the desk will almost never do. The risk is recorded in `limitation.md`, and the maintainer repairs such a rule in Koha. | 2026-12-04 |
| The limits are changed with `PUT /api/v1/member-types/{id}/limits`. | The agent's recommendation after the brief check, in place of the route without `/limits` that the agent showed first. The reason is in the agent's decisions below. | 2026-12-04 |
| The screen, the two forms, what can be changed, the allowed values, that a name cannot be used twice, and the three routes, as the maintainer read them in the session before this brief was written. | The agent's proposal, which the maintainer accepted by asking for the brief. | 2026-12-04 |

**Made by the agent**

| Decision | Alternative rejected | Reason and evidence |
| --- | --- | --- |
| The book limit is Koha's rule `maxissueqty`, set for all item types. | Koha's rule `patron_maxissueqty`, "Total current checkouts allowed". | Test Koha, 26.11, 2026-12-04: `PUT /circulation_rules` with `patron_maxissueqty` answered 500 with `item_type_id` `*`, and 400 without `item_type_id` or with `null`, so the API cannot set it. `maxissueqty` answered 200. Koha's source at `v26.11.00`, `C4/Circulation.pm`, `TooMany`: a `maxissueqty` rule for the default item type counts all of the patron's loans, except loans of item types that have a rule of their own for that category. Koha makes a second check after this one (the same function, through `GetBranchBorrowerCircRule`): it refuses a loan when the patron's loans reach `patron_maxissueqty`, which falls back to the value for all categories and all libraries. The consequence is that the book limit of Minioasis is the true total only under two conditions, which `koha-config.md`, section 3, requires: no rule exists for a single item type, and "Total current checkouts allowed" is empty at every level in Koha. If it were set to 5, a type with the book limit 10 could borrow 5. |
| The rules are set for all libraries (`library_id` `*`). | The library of `MINIOASIS_KOHA_LIBRARY_ID`. | The library has one branch. A rule for all libraries does not depend on `MINIOASIS_KOHA_LIBRARY_ID` or on Koha's preference `CircControl`, which decides whose library counts for a loan. The cost is precedence: Koha looks for a rule of the library first, then of the category, then of the item type (Koha's source at `v26.11.00`, `Koha/CirculationRules.pm`, `get_effective_rule`), so a rule that somebody makes by hand for one library overrides the rules of Minioasis. `koha-config.md`, section 3, forbids such a rule. Test Koha, 26.11, 2026-12-04: the request answered 200. |
| Each save sets all seven rules, with `lengthunit` `days` and `chargeperiod` `1`. | Set only what staff changed. Or leave the unit and the charge period to Koha's default rule. | A complete set means that a later save puts every value right, whatever an earlier failure left. One exception is in part 8: two saves that overlap in Koha. Without `lengthunit` and `chargeperiod`, the meaning of "days" and "per day" would depend on Koha's default rule. Test Koha, 26.11, 2026-12-04: the request with the seven rules answered 200, and `GET /circulation_rules?effective=false` then showed the seven values. |
| The renewal days are Koha's rule `renewalperiod`. | Leave it to Koha's default. | Koha keeps the length of a renewal as its own rule. Test Koha, 26.11, 2026-12-04: after `issuelength` alone was set to 21, the effective `renewalperiod` was still the default rule's 14. |
| Minioasis validates every value itself. | Rely on Koha. | Test Koha, 26.11, 2026-12-04: `PUT /circulation_rules` with `issuelength` `abc` answered 200 and stored `abc`. |
| The list shows only the rules that belong to the member type itself, and "Not set" where there is none. | Show the effective value, which Koha takes from its default rule when the type has none. | One request returns every rule, and Koha does not divide this list into pages (Koha's source at `v26.11.00`, `Koha/REST/V1/CirculationRules.pm`, `list_rules`; test Koha, 26.11, 2026-12-04: `GET /circulation_rules?effective=false` answered 200 with the default rule and the rule of the trial category, also with `_per_page=1`). So the request carries no paging parameter. The effective value needs one request for each type. "Not set" also tells staff that Minioasis has not set this value and that the type needs "Change". Koha then applies its default rule, or no limit at all when the type's own rule holds an empty value. The consequence is that a type that was created in Koha or migrated shows "Not set" until staff save its limits once. |
| A rule value that cannot be used is shown as "Not set". It is not an error. | Answer 502 for the whole list. | The add member form of brief 003 needs this list. One odd value, which Koha accepts without a check, would otherwise stop staff from adding members. Staff repair the value with "Change". |
| The name must differ from every other member type's name, and Minioasis checks this by reading the list before the create. | Allow equal names. Or rely on Koha. | Two types with one name cannot be told apart in the list of the add member form. Koha has no such rule for a category's name. The check is a read followed by a create, so two adds at the same moment could both pass. That is accepted: the consequence is two types with one name, which the maintainer can rename in Koha. |
| The code is derived as part 3 says, and a category with the code is looked for before the create. | A random code. Or let Koha refuse a duplicate. | The maintainer decided that the code comes from the name. Test Koha, 26.11, 2026-12-04: a second `POST /patron_categories` with a code that exists answered 500 `internal_server_error`, which cannot be told apart from another failure of Koha. The comparison ignores letter case, because Koha's database compares codes that way (Koha's source at `v26.11.00`, `installer/data/mysql/kohastructure.sql`: the table `categories` has the collation `utf8mb4_unicode_ci`; test Koha, 26.11, 2026-12-04: `GET /circulation_rules?patron_category_id=spike` found the rule of `SPIKE`). |
| A new category has Koha's category type "Adult" (`A`). | "Child", "Organizational", and the other types. | "Adult" is Koha's ordinary type for a person who borrows. Test Koha, 26.11, 2026-12-04: the create with `category_type` `A` answered 201, and a patron of that category could borrow. |
| The create and the rules are two requests, in this order, and a failure of the second is answered as a failure. The category then stays in Koha without rules of its own. | Set the rules first. Or delete the category when the rules fail. | Koha refuses rules for a category that does not exist (test Koha, 26.11, 2026-12-04: 400 `invalid_parameter_value`), and has no route that deletes a category. The consequence is in part 8: the type appears in the list with "Not set", and staff set the limits with "Change". |
| Each write is sent one time. After a 401 on it, the cached token is discarded. | Retry the rules, because the request is repeatable. | `EX-010` allows no automatic retry of a request other than GET. Staff repeat it with "Save" (part 8). A repeat that overlaps the first request in Koha can also store a rule twice (part 8), which is one more reason not to repeat automatically. |
| The limits are a resource of their own, `PUT /api/v1/member-types/{id}/limits`, which answers 204, and the frontend loads the list again. | `PUT /api/v1/member-types/{id}` with five of the eight values. Or answer with the member type. | RFC 9110, section 9.3.4: a PUT replaces the whole resource that the address names, and a partial update belongs to a resource of its own. The five limits are exactly what the request replaces. The address of the member type itself stays free for the day when Koha can change a category (`limitation.md`). The agent first proposed `PUT /api/v1/member-types/{id}` to the maintainer, and the brief check found this fault. A 204 needs no rule about where the values of an answer come from. |
| A code in the address that no member type has gives 404. Its form is not checked. | A 400 for a code that cannot exist. | One rule is enough: a code that is not in Koha's list is not found. |
| `listMemberTypes` gains the six values, and one route serves both the add member form and this page. | A second route for the limits. | A member type is one thing with eight values. The cost is that the add member form's list now needs a second request to Koha and fails when that request fails. |
| The add member form sets Expiry Date from the membership length, in the frontend, and staff can change it. | Leave Expiry Date to staff. Or let the backend compute it. | The maintainer chose the membership length so that the form can fill in the date. It is a suggestion that staff may overrule, so it holds no library rule (`FE-002`), and brief 003 still checks the date that is sent. |
| The "Change" form says what a change does to loans that exist: the loan days and the renewal days apply only to loans and renewals made after it, and a changed fine per day applies to every loan that is overdue and not yet returned. | No note. | Staff would otherwise expect that existing loans move, or that an old fine keeps its rate. Test Koha, 26.11, 2026-12-04, by hand: with loan days of 21 a loan was due on 2026-12-25; after the loan days were set to 7, the same loan was still due on 2026-12-25, and a new loan was due on 2026-12-11. Koha stores the due date on the loan when it is made (`C4/Circulation.pm`, `AddIssue`). For the fine, Koha's source at `v26.11.00`: `C4/Overdues.pm`, `CalcFine`, reads the rules at the moment of the calculation, and `UpdateFine` adjusts the loan's open fine to the new total, for the scheduled job `misc/cronjobs/fines.pl` and at a return. This was not shown on the test Koha, where fines are off. Both are Koha's behavior, so part 6 has no test for them. |
| The test Koha checks use the category `SPIKE`, which exists in the test Koha, and do not create a category. This is an exception to `TS-013`, "Each check creates the data it needs", for the checks of this brief. | Create a category in each run. | Koha's REST API cannot delete a category (`limitation.md`), so each run would leave one more category in the test Koha for ever. `koha-config.md`, section 3, records that the maintainer keeps `SPIKE`. The consequence is that no automatic check creates a category: the create rests on the hand-run result above and on the tests with a test double. The maintainer accepts the exception with this brief (`CLAUDE.md`, section 3, item 5). |
| Minioasis takes no measure in its code against two rule requests that overlap in Koha. The two failure panels tell staff to wait one minute before they save again, and `limitation.md`, "Accepted risks", records the risk. | A lock in the backend for each member type. | A lock in Minioasis cannot see a request that Koha is still working on after the 10 second deadline, which is the case that matters. Koha's source at `v26.11.00`, `Koha/CirculationRules.pm`, `set_rule`: Koha looks for the rule's row and then updates or inserts it, without a transaction or a lock, and the unique key of the table `circulation_rules` does not apply to rows for all libraries and all item types, because those columns are `NULL` (`installer/data/mysql/kohastructure.sql`). Test Koha, 26.11, 2026-12-04, by the reviewer of this brief: with the rules of `SPIKE` removed, 12 identical requests at the same moment stored a rule twice in two of eight rounds, and 6 at the same moment never did in four rounds. A later save then answered 200 and the list kept showing the old value. A request that set the rule to `null` removed one row each time. The maintainer accepted this risk on 2026-12-04. |
| The public codes, the text, and the wording of the screen in parts 2 and 3. | None. | The wording is the agent's, for the maintainer to accept with this brief (`ER-003`). |

**Needs your decision**

None.

**Least sure of**

- **What the fine does to borrowing.** Koha refuses a loan to a member who owes more than the amount of its preference `noissuescharge`, whose default is 5 (Koha's source at `v26.11.00`, `installer/data/mysql/mandatory/sysprefs.sql`), and the test Koha has that value. Test Koha, 26.11, 2026-12-04: a patron who owed 30 got 403 "Checkout not authorized (DEBT)" from `POST /checkouts` until a payment was recorded. Brief 003 records the enrolment fee as paid when it adds a member, so the fee does not cause this. Overdue fines do: Minioasis cannot show a member's debt or record a later payment until a later brief, so the maintainer handles fines in Koha until then. Koha adds a fine charge only when its preference `finesMode` is on, and its default is off (the same file), so the fine per day has no effect until the maintainer turns fines on. When they are on, a fine grows without a maximum unless the default rule sets one. Fines were not tested.
- **That the book limit counts all item types together,** and that "Total current checkouts allowed" caps it, both rest on Koha's source. The test Koha has one item and one item type, and no such total, so no test showed either.
- **Koha's default rule and preferences still shape a loan.** Koha looks up each rule by its name and falls back to the default rule. So a hard due date, days of grace, a maximum fine, and "no renewal before" of the default rule apply to every member type, and the preference `ManualRenewalPeriodBase` decides whether the renewal days count from the due date or from the day of the renewal. Since brief 021, decision 7, "no renewal before" is set for the whole library, and renewal days count from the day of the renewal. `koha-config.md`, section 3, lists them.
- **Rules that somebody sets by hand in Koha.** A rule for a single library or item type overrides what staff see in Minioasis, and Minioasis does not show it.
- **Two overlapping saves can store a rule twice** (part 8). It was seen only with 12 requests at the same moment, and the wait of one minute is advice to staff, not a guarantee.
- **Koha stores the seven rules one after another,** not in one database transaction (Koha's source at `v26.11.00`, `Koha/REST/V1/CirculationRules.pm`, `set_rules`). A failure in the middle can leave some of them changed. A second save repairs it (part 8).

## 5. Not included

- **Renaming or deleting a member type, and changing its enrolment fee or membership length.** Koha's REST API cannot (`limitation.md`). The maintainer does it in Koha.
- **A limit, a loan length, or a fine for a single item type or library.** The maintainer chose one total.
- **Showing a member's fines, recording a payment, a maximum fine, and days of grace.** A later brief on fines.
- **Managing groups.** The maintainer keeps them in Koha (brief 003).
- **Koha's other values of a patron category,** such as age limits and password rules. Koha's defaults apply.

## 6. Behaviors that must have a test

`[K]` marks a behavior that also has a check against the test Koha (`TS-013`). No such check creates a patron category, because Koha's REST API cannot delete one. Those checks use the category `SPIKE`, which the maintainer keeps in the test Koha for them, and set its rules back to the values that `koha-config.md`, section 3, records. A check sends its rule requests one after another and never removes a rule, so that it cannot store a rule twice (part 8).

**The list**

1. Each member type in the list has its six new values. The limits come from the rule entry whose context is the type's code, `*`, and `*`. A type without such an entry has `null` for the five limits. An entry for a single library or item type, and Koha's default rule, are ignored. The request to Koha carries `effective=false`, no paging parameter, and no body. `[K]`
2. Rule values are read as part 3 says: `"21"` gives 21, `"0.5"` and `"0.500000"` give 0.5, the JSON number `3` gives 3, and each of `null`, `""`, `abc`, `-1`, and `1.5` for a whole-number rule gives `null` for that limit, while the other limits of the type keep their values. For the fine, each of `abc`, `.`, `1.2.3`, `""`, and a string of 13 digits gives `null`. An entry whose `lengthunit` is `hours` or missing gives `null` for the loan days, the renewal days, and the fine per day, also when its `chargeperiod` is 1. An entry whose `lengthunit` is `days` and whose `chargeperiod` is `0`, `7`, or missing gives `null` for the fine per day only. An `enrolment_period` of `null`, `0`, or `1.5` gives `null` for the membership length.
3. Each failure answer of Koha to the rules request gives the status of its row, and the list is not returned: 401, 403, 429, 500, 503, a connection failure, the deadline expiring, 301, 404, a body that is not an array, an entry that is not an object, an entry without `context`. A failure of the categories request gives the status of brief 003, and the rules are not read.

**Add**

4. A valid request returns 201 with the new member type: the derived code, the name without the white space around it, and the seven other values of the request, also when Koha's answer to the create holds another name or fee. Koha receives `POST /patron_categories` with exactly the five fields of part 3, and then `PUT /circulation_rules` with the context and exactly the seven rules of part 3. The test names `lengthunit` `days`, `chargeperiod` `1`, and `category_type` `A`.
5. Each invalid field returns 400 with the code of its row, and Koha is not called. The test names, for every field: missing and `null`. For the name: an empty string, three spaces, and 51 characters. For each whole number: `1.5`, one below the minimum, and one above the maximum; `3.0` and `3e0` are valid, and so are a book limit, loan days, and renewal days of `0`. For each amount: `-0.01`, `1.005`, and one cent above the maximum; `0`, `10`, `10.50`, `10.500`, and `1e2` are valid. A value of the wrong JSON type, such as the string `"3"`, an unknown property `foo` in a valid body, no body, `[]`, text that is not JSON, and the content type `text/plain` each return 400 `invalid_request`.
6. When two fields are not valid, the answer names the one that is earlier in the table of part 3: a book limit of 100 together with loan days of 366 returns `member_types.invalid_book_limit`.
7. White space around the name is removed before it is checked and sent: `"  3-book member  "` is sent to Koha as `3-book member`.
8. A name that a member type already has returns 409 `member_types.name_taken`, and nothing is sent to Koha after the read. The test names: the same name, the same name in another letter case, and the same name with spaces around it. A category of the type "Staff" with the same name does not count. A category without a name in Koha and with the code `GOLD` makes the name `gold` taken.
9. The code is derived as part 3 says. The test names: `3-book member` gives `3BOOKMEMBE`; `Gold` gives `GOLD`; `会员` gives `TYPE`; `Gold` when Koha holds `GOLD` gives `GOLD2`; `Gold` when Koha holds `gold` and `GOLD2` gives `GOLD3`; `3-book member` when Koha holds `3BOOKMEMBE` gives `3BOOKMEMB2`; a category of the type "Staff" with the code `GOLD` also counts as taken; `Gold` when Koha holds `GOLD` and `GOLD2` to `GOLD9` gives `GOLD10`, and `3-book member` when Koha holds `3BOOKMEMBE` and `3BOOKMEMB2` to `3BOOKMEMB9` gives `3BOOKMEM10`.
10. Each Koha answer in the translation table gives the status of its row, for the create and for the rules: 401; 403; 429, 500, 503, a connection failure, a cut-off response, the deadline expiring; 301, 400, 404, 409, a 201 whose `patron_category_id` is another code, a 201 with an unreadable body, a 200 for the rules that is not an object. When the create fails, the rules are not sent. A failure of the read of the categories gives the status of its row, and neither write is sent.
11. Each write is sent exactly one time for each of: a 401, a 503, a connection failure, and an expired deadline. After the 401, the cached token is discarded.

**Change**

12. A valid request for an existing member type returns 204, and Koha receives `PUT /circulation_rules` with the context and exactly the seven rules. Koha then holds the seven values for the category, and a second identical request leaves them unchanged. `[K]`
13. Each invalid field returns 400 with the code of its row, in the order of the table, and Koha is not called. The cases of behavior 5 apply to the five fields. A body that also holds `name` or `enrolmentFee` returns 400 `invalid_request`, because the contract does not name them in this request.
14. An id that no member type has returns 404 `member_types.not_found`, and the rules are not sent. The test names: an unknown code, the code of a category of the type "Staff", and a code that differs from an existing one only in letter case.
15. Each failure answer of Koha gives the status of its row, as in behavior 10, for the read of the categories and for the rules.

**Logging**

16. No log line of the three operations holds a token or a credential. The log line of a failure holds the route of the request.

**Add member**

17. `addMember` (brief 003) does not read the circulation rules: an add of a member sends to Koha only the requests that brief 003 names, and no request for the circulation rules.

## 7. How it will be built

Three layers, as `AR-001` describes, in the feature folder `Members` that brief 003 creates, because a member type is part of that feature. Application holds the two new use cases, the change to the list use case, the field rules, the derivation of the code, and the error definitions. Api holds the two new endpoints and the new messages in `errors.en.json`. Koha holds the new focused contract with its generated client, the regenerated client of patron categories, and the adapters that translate Koha's answers. This brief is built after brief 003 is built. Between the two builds, the API contract describes more than the backend has. In that time the two new routes do not exist, and `listMemberTypes`, as brief 003 builds it, answers `null` for each of the six new values and makes its one request to Koha for the patron categories. The contract allows `null` for each of the six, so the frontend of brief 003 works with either backend. `docs/STATE.md` says the same.

Three points need handwritten code beside the generated clients (the reviewer's throwaway run of NSwag 14.7.1 with the repository's `nswag.json` on 2026-12-04 showed the second and the third):

- **The create request.** As in brief 003, part 7, the generated type would also send properties with default values. The adapter makes sure that the body holds exactly the five fields (behavior 4).
- **The rules.** Koha's contract types a rule set as an object with `context` and any further properties. The adapter writes the seven rules as further properties and reads the rule values from them by name.
- **An entry without `context`.** The generated type sets `context` to an empty object when Koha sends none, so it cannot tell the two apart. The adapter reads the entries of the list by hand, so that an entry without a `context` object is an invalid response (behavior 3).

| Component and project | Package | Version (backend only) | Why |
| --- | --- | --- | --- |
| — | none | — | The capability needs no new package in either component. |

- **Backend:** `Minioasis.Application/Members/`, `Minioasis.Api/Members/`, `Minioasis.Koha/Members/`, the generated clients in `Minioasis.Koha/Generated/PatronCategories/` and `Minioasis.Koha/Generated/CirculationRules/`, `errors.en.json` in Api, and the tests in the three test projects. The test Koha checks are in `Minioasis.Koha.Tests/TestKoha/`.
- **Frontend:** a page for the route `/member-types` with the table and the two forms, the sidebar entry "Member types", the change to the add member form of step 10 with a test of the date calculation (`FE-006`), and the shadcn/ui components that the page needs, copied in as `FE-001` describes. The page calls the three operations through the one API client and holds its state in React state.
- **Contracts:** `contracts/patron_categories.openapi.json` gains `addCategory`, and the new `contracts/circulation_rules.openapi.json` holds `listCirculationRules` and `setCirculationRules`, each copied faithfully from the official contract (`EX-002`), with the request body of the GET left out. Generation (`EX-003`), in `backend/`: `dotnet nswag run nswag.json /variables:Contract=patron_categories,Feature=PatronCategories,FeatureSingular=PatronCategory` and `dotnet nswag run nswag.json /variables:Contract=circulation_rules,Feature=CirculationRules,FeatureSingular=CirculationRule`.
- **Documentation:** `koha-config.md`, section 3, is added in this pull request.

## 8. Failure and retry

- **Each write is sent to Koha one time** (`EX-010`). Minioasis never repeats it.
- **Add: the read of the categories fails, or Koha refuses or fails the create** (401, 403, 429, 400, Koha's own 500). Staff see "Internal error". Nothing was created. Koha answers 500 also when the code already exists. That happens when two adds with the same derived code run at the same moment. It also happens when Koha holds a category with that code which the read does not return or does not match: Koha limits the list to the service account's library, and its database also treats letters with and without an accent as equal. Every add of that name then answers "Internal error". Staff choose another name, or the maintainer looks at the categories in Koha.
- **Add: the answer of the create is lost** (a connection failure, a cut-off response, the deadline, or a 502 or 504 from a proxy in front of Koha). The category may exist, without rules of its own.
- **Add: the category was created, and the rules fail or their answer is lost.** The category exists. Its rules are not set, set in part, or set.
- **What staff do after any failure of an add.** The panel tells them to look at the list (part 2, step 6). If the type is not there, nothing was created, and they add it again. If it is there with "Not set" or with wrong values, they choose "Change" and save the limits. If they choose "Add" again instead, the answer is "Name already used", and nothing is created twice. A type that was created by mistake cannot be removed in Minioasis, and the maintainer deletes it in Koha.
- **Until the limits are saved, Koha's default rule applies to such a type.** Its book limit and loan days are then the default rule's.
- **Change: any failure.** Koha stores the rules one after another, so some may be changed and others not. Saving again sends all seven and repairs it. A save that follows a finished save is safe to repeat any number of times.
- **Two rule requests for one member type that overlap in Koha.** This can happen when a request passed the 10 second deadline while Koha still worked on it and staff save again at once, or when two browser windows save at the same moment. If the type has no rules of its own yet, which is the case for a new type, a failed add, and a migrated type, Koha can then store one rule twice (part 4). Afterwards a save answers 204, the list can keep showing the old value, and it is not defined which of the two values Koha applies. Staff cannot repair this in Minioasis. The maintainer removes the second row in Koha. The panels therefore tell staff to wait one minute before they save again, so that Koha has finished the first request. The risk is recorded in `limitation.md`, "Accepted risks".
- **Between Minioasis and the browser.** When the answer is lost on that side, the same holds as above: the work may be done, the list shows the truth, and both actions can be repeated safely in the way described.

## Acceptance

<Added at transfer.>
