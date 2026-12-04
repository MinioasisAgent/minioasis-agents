- **Access:** Level 2
- **Last Updated:** 2026-12-04

# Koha configuration

This file records what must be configured in Koha for Minioasis to work. It covers Koha's own settings: system preferences, the service account, and the records that Minioasis expects to find. Changing this file is a Level 2 change (`CLAUDE.md`, section 3, item 5), because `.github/CODEOWNERS` lists it.

The settings of Minioasis itself, such as `MINIOASIS_KOHA_BASE_URL`, are in `docs/running.md`. What Minioasis cannot do because of Koha is in `limitation.md`.

**How to use this file**

- The maintainer applies every entry in the test Koha and in production Koha. Only the maintainer administers Koha (`CLAUDE.md`, section 1).
- A brief that needs a new Koha setting adds the entry here in the brief's own pull request, so that one acceptance covers both. The brief records why the setting is needed, and this file records what to set.
- An entry is removed only when no capability needs it any more, and the pull request names the brief that removed the need.

Each entry names the brief that needs it and says how the requirement was confirmed. The project uses Koha 26.11. The paths below are those of Koha's staff interface.

## 1. Access to Koha's REST API

Needed by every capability (brief 001, `docs/briefs/001-get-item.md`).

| What | Where in Koha | Required value | Why |
| --- | --- | --- | --- |
| System preference `RESTOAuth2ClientCredentials` | Administration, System preferences | Enable | Minioasis authenticates with the OAuth 2.0 client credentials grant. |
| The service account | Patrons | One patron record that exists only for Minioasis. It is a superlibrarian (the maintainer's decision, 2026-12-04). | Every call to Koha runs with this account's permissions. The permissions that the built capabilities need are `catalogue` and `borrowers: list_borrowers`. Brief 003 also needs `borrowers: edit_borrowers` and `updatecharges: remaining_permissions`. |
| The service account's API key | The patron's page, More, Manage API keys | One active key. Its client ID and secret are the values of `MINIOASIS_KOHA_CLIENT_ID` and `MINIOASIS_KOHA_CLIENT_SECRET`. | The credentials of the client credentials grant. They are secrets and are never written in the repository. |
| The service account's library | The patron's record | The library that `MINIOASIS_KOHA_LIBRARY_ID` names | Koha limits the lists of patron categories and authorised values to what this library may use. |

Confirmed on the test Koha (Koha 26.11, 2026-12-04): `RESTOAuth2ClientCredentials` is on, and a token request with the service account's key answered 200.

## 2. Add member

Needed by brief 003 (`docs/briefs/003-add-member.md`), which is not built yet.

| What | Where in Koha | Required value | Why |
| --- | --- | --- | --- |
| System preference `autoMemberNum` | Administration, System preferences | Do | Koha generates the card number of each new member. With the preference off, a new member gets no card number, and Minioasis answers every add with an error. |
| System preference `RequirePaymentType` | Administration, System preferences | Don't require | Minioasis records the payment of the enrolment fee without a payment type. With the preference on, Koha refuses such a payment (Koha's source, `Koha/REST/V1/Patrons/Account.pm`, `add_credit`; not tried), and every new member of a type with a fee would owe the fee. |
| System preference `ExtendedPatronAttributes` | Administration, System preferences | Enable | It turns patron attributes on, which hold the IC. |
| Patron attribute type `IC` | Administration, Patron attribute types | Code exactly `IC`; "Unique identifier" ticked; "Repeatable" not ticked | It holds the member's IC. "Unique identifier" makes Koha refuse a second member with the same IC, which is the only protection against adding a member twice. |
| The groups | Administration, Authorized values, category `Bsort1` | One authorised value for each group, for example the value `FAMILY` with the description "Family" | Minioasis offers these as the "Group" list and stores the chosen value in the patron field `statistics_1`. With no value, staff cannot add a member. |
| The member types | Administration, Patron categories | One patron category for each member type, with its enrolment fee. Its category type is not "Staff". | Minioasis offers these as the "Member type" list. With none, staff cannot add a member. Brief 004 will let staff create them in Minioasis. |
| The service account's patron category | The patron's record | A category of the type "Staff" | Minioasis leaves categories of the type "Staff" out of the member types (the maintainer's decision, 2026-12-04), so the service account's own category is never offered to staff. |
| The present members | Imported before production use | Each with its card number as a plain number without leading zeros, and its IC in the attribute `IC`, in upper case and without spaces or hyphens | Koha continues the card numbers from the highest number that it holds, and recognizes a returning member only by an IC in this form. |

These preferences change what Koha does when Minioasis adds a member. Minioasis works with either value, and the maintainer chooses:

| System preference | Effect when it is on |
| --- | --- |
| `AutoEmailNewUser` | Koha sends a welcome email to a new member who has an email address. |
| `EmailPatronRegistrations` | Koha sends a notice to the library about each new member. |
| `uppercasesurnames` | Koha stores the last name in upper case. Minioasis shows the name as Koha stored it. |
| `EnhancedMessagingPreferences` | Koha gives a new member the default messaging preferences of the patron category. |
| `noissuescharge` | It is an amount, not a switch: Koha refuses a loan to a member who owes more than this amount. Minioasis records the enrolment fee as paid when it adds a member, so the fee does not count. A member whose payment could not be confirmed owes the fee until the maintainer records the payment in Koha. |

Confirmed on the test Koha (Koha 26.11, 2026-12-04): with `autoMemberNum` on and the attribute type `IC` in place, Koha generated the card numbers 1 and 2, and answered a second member with the same IC with 400 `attribute_not_unique`. Four add requests with the same IC that were sent at the same moment, repeated 15 times, created exactly one member each time. With `UseCashRegisters`, `RequirePaymentType`, and `AccountAutoReconcile` off and `noissuescharge` at 5, a patron that was created in a category with the enrolment fee 30 owed 30 at once, Koha refused a checkout for that patron, and after one payment request for 30 the balance was 0 and the checkout succeeded. Not yet in the test Koha on 2026-12-04: a group in `Bsort1`, and the two member types that the checks of brief 003 need, one with the fee 0 and one with a fee of more than 0, as permanent patron categories that are not of the type "Staff" (the trial category `SPIKE` has the fee 30 and is to be deleted).
