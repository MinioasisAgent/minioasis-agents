- **Access:** Level 2
- **Last Updated:** 2026-12-12

# Koha configuration

This file records what must be configured in Koha for Minioasis to work. It covers Koha's own settings: system preferences, the service account, and the records that Minioasis expects to find. Changing this file is a Level 2 change (`CLAUDE.md`, section 4, item 5), because `.github/CODEOWNERS` lists it.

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
| The service account | Patrons | One patron record that exists only for Minioasis. It is a superlibrarian (the maintainer's decision, 2026-12-04). | Every call to Koha runs with this account's permissions. The built capabilities need the permission `catalogue`. Brief 003 also needs `borrowers: edit_borrowers`, which covers the read of a member too, and `updatecharges: remaining_permissions`. |
| The service account's API key | The patron's page, More, Manage API keys | One active key. Its client ID and secret are the values of `MINIOASIS_KOHA_CLIENT_ID` and `MINIOASIS_KOHA_CLIENT_SECRET`. | The credentials of the client credentials grant. They are secrets and are never written in the repository. |
| The service account's library | The patron's record | The library that `MINIOASIS_KOHA_LIBRARY_ID` names | Koha limits the lists of patron categories and authorised values to what this library may use. |

Confirmed on the test Koha (Koha 26.11, 2026-12-04): `RESTOAuth2ClientCredentials` is on, and a token request with the service account's key answered 200.

## 2. Add member

Needed by brief 003 (`docs/briefs/003-add-member.md`).

| What | Where in Koha | Required value | Why |
| --- | --- | --- | --- |
| System preference `autoMemberNum` | Administration, System preferences | Do | Koha generates the card number of each new member. With the preference off, a new member gets no card number, and Minioasis answers every add with an error. |
| System preference `RequirePaymentType` | Administration, System preferences | Don't require | Minioasis records the payment of the enrolment fee without a payment type. With the preference on, Koha refuses such a payment (Koha's source, `Koha/REST/V1/Patrons/Account.pm`, `add_credit`; not tried), and every new member of a type with a fee would owe the fee. |
| System preference `ExtendedPatronAttributes` | Administration, System preferences | Enable | It turns patron attributes on, which hold the IC. |
| Patron attribute type `IC` | Administration, Patron attribute types | Code exactly `IC`; "Unique identifier" ticked; "Repeatable" not ticked | It holds the member's IC. "Unique identifier" makes Koha refuse a second member with the same IC, which is the only protection against adding a member twice. |
| The member types | Administration, Patron categories | One patron category for each member type, with its enrolment fee. Its category type is not "Staff". | Minioasis offers these as the "Member type" list. With none, staff cannot add a member. Staff create them in Minioasis (brief 004). |
| The service account's patron category | The patron's record | A category of the type "Staff" | Minioasis leaves categories of the type "Staff" out of the member types (the maintainer's decision, 2026-12-04), so the service account's own category is never offered to staff. |
| The present members | Imported before production use | Each with its card number as a plain number without leading zeros, and its IC in the attribute `IC`, in upper case and without spaces or hyphens | Koha continues the card numbers from the highest number that it holds, and recognizes a returning member only by an IC in this form. |

These preferences change what Koha does when Minioasis adds a member. Minioasis works with either value, and the maintainer chooses:

| System preference | Effect when it is on |
| --- | --- |
| `AutoEmailNewUser` | Koha sends a welcome email to a new member who has an email address. |
| `EmailPatronRegistrations` | Koha sends a notice to the library about each new member. |
| `uppercasesurnames` | Koha stores the last name in upper case. Minioasis shows the name as Koha stored it. |
| `EnhancedMessagingPreferences` | Koha gives a new member the default messaging preferences of the patron category. |
| `noissuescharge` | Section 12 requires it empty, so that only Minioasis decides whether debt stops a patron. |

Confirmed on the test Koha (Koha 26.11, 2026-12-04): with `autoMemberNum` on and the attribute type `IC` in place, Koha generated the card numbers 1 and 2, and answered a second member with the same IC with 400 `attribute_not_unique`. Four add requests with the same IC that were sent at the same moment, repeated 15 times, created exactly one member each time. With `UseCashRegisters`, `RequirePaymentType`, and `AccountAutoReconcile` off and `noissuescharge` at 5, a patron that was created in a category with the enrolment fee 30 owed 30 at once, Koha refused a checkout for that patron, and after one payment request for 30 the balance was 0 and the checkout succeeded. The test Koha holds, for the test Koha checks: the member type `FREE` (enrolment fee 0), the member type `SPIKE` (fee 30, kept; section 3), neither of the type "Staff", and the value `Family` in `Bsort1`. Do not delete them.

## 3. Manage member types

Needed by brief 004 (`docs/briefs/004-manage-member-types.md`).

| What | Where in Koha | Required value | Why |
| --- | --- | --- | --- |
| The service account's permissions | The patron's page, More, Set permissions | `parameters: manage_patron_categories`, `parameters: manage_circ_rules`, and `parameters: manage_circ_rules_from_any_libraries`. A superlibrarian has all three. | Minioasis creates a patron category for each new member type, and sets the circulation rules of a member type for all libraries. |
| Circulation rules for a member type | Administration, Circulation and fine rules | Set them only in Minioasis. Create no rule for a single library and no rule for a single item type. | Minioasis sets and shows the rules of a member type for all libraries and all item types. A rule for a single library or item type overrides them in Koha, and Minioasis does not show it. A rule for a single item type also takes loans of that item type out of the book limit, so that the limit is no longer a total. |
| "Total current checkouts allowed" | Administration, Circulation and fine rules, "Default checkout, hold and return policy", for all libraries and for each library, and "Default checkout, hold policy by patron category" | Empty at every level | Koha refuses a loan when a member's loans reach this value, whatever the book limit of the member type is. Koha's REST API cannot set it, and Minioasis does not show it. If it were 5, a member type with the book limit 10 could borrow 5. |
| The default circulation rule | Administration, Circulation and fine rules, the rule for all libraries, all patron categories, and all item types | It must exist, with "Current checkouts allowed" and a loan length in days. | Koha applies it to a member type whose limits are "Not set" in Minioasis, for example a migrated type before staff save its limits. Without "Current checkouts allowed" in it, a member of such a type cannot borrow. Its other values also apply to every member type, because Minioasis does not set them: a hard due date, the days of grace ("Fine grace period"), the maximum fine ("Overdue fines cap"), and "No renewal before". |
| The category `SPIKE`, in the test Koha only | Administration, Patron categories | Keep it. Its category type is "Adult". Its circulation rules for all libraries and all item types are: current checkouts allowed 3, loan period 21 days, renewals allowed 2, renewal period 14, fine amount 0.5, fine charging interval 1, and, since brief 023, holds allowed (total) 5 and holds pickup period 3. | The test Koha checks of brief 004 set and restore its circulation rules, because Koha's REST API cannot delete a category that a check would create. |
| The category `RESCHECK`, in the test Koha only | Administration, Patron categories | Keep it. The test Koha check of brief 023 creates it when it is missing (category type "Adult", no enrolment fee, 12 months) and sets its circulation rules for all libraries and all item types on each run: holds allowed (total) 1 and holds pickup period 4, with current checkouts allowed 5, loan period 14 days, renewals allowed 1, renewal period 14, and fine amount 0. | The check needs a patron type that allows one reservation, and must not change the default rule or a category that other checks use. |

These preferences decide what the overdue fine does in Koha. Minioasis works with any value, and the maintainer chooses:

| System preference | Effect |
| --- | --- |
| `noissuescharge` | Section 12 requires it empty. A patron category's own amount (`no_issues_charge`) replaces the preference for its members (`Koha/Patron.pm`, `is_patron_inside_charge_limits`); Koha's REST API sets it only when a category is created. Since brief 030 it holds the deposit of the patron type (section 12). |
| `finesMode` and `CalculateFinesOnReturn`, and Koha's scheduled job `fines.pl` | Whether and when Koha adds an overdue fine to a member's account. Section 9 sets them (brief 022). |
| `MaxFine` | The highest total of overdue fines that one member can owe. Koha's default is empty, which means no maximum. |
| `ManualRenewalPeriodBase` | Whether the renewal days of a member type count from the loan's due date or from the day of the renewal. |

Confirmed on the test Koha (Koha 26.11, 2026-12-04): the service account created the category `SPIKE` with a name, an enrolment fee of 30, a membership length of 12 months, and the category type "Adult" (201); it set and read the seven circulation rules of brief 004 for `SPIKE`, all libraries, and all item types (200); a new patron of `SPIKE`, created directly in Koha, owed 30 at once, and Koha refused a loan with "Checkout not authorized (DEBT)" until a payment of 30 was recorded.

## 4. Lend a book

Needed by brief 007 (`docs/briefs/007-lend-a-book.md`).

| What | Where in Koha | Required value | Why |
| --- | --- | --- | --- |
| The service account's permissions | The patron's page, More, Set permissions | `circulate: circulate_remaining_permissions`, which a superlibrarian has. | `POST /checkouts` requires it. |

Minioasis refuses every loan that Koha would allow only after a confirmation (brief 007, part 3, rule 5). These preferences decide which loans need a confirmation, and therefore which loans Minioasis refuses. Minioasis works with any value; the maintainer chooses.

| System preference | Effect in Minioasis |
| --- | --- |
| `AllFinesNeedOverride` | Section 12 requires "Don't require". On, a member who owes any amount would be refused. |
| `CheckPrevCheckout` | On: a member who borrowed the same title before is refused. |
| `CircConfirmItemParts` | On: a book with accompanying materials is refused. |
| `AllowMultipleIssuesOnABiblio` | Off: a member cannot borrow a second copy of a title. |
| `AutoReturnCheckedOutItems` | On: a book on loan to another member is returned from them and lent. Off: it is refused. |
| `IssueLostItem` | `alert` or `nothing`: a lost book is lent. `confirm` or `block`: it is refused. |
| `OverduesBlockCirc` | `noblock`: a member with overdue books may borrow. `block` or `confirmation`: the member is refused. |

`AllowTooManyOverride` and `AllowFineOverride` make no difference: a member over the book limit or over `noissuescharge` is refused either way.

Confirmed on the test Koha (Koha 26.11, 2026-12-08): the service account lent a book (201, due in 14 days), and was refused for an expired member, a book already on loan to the same member, and a book on loan to another member. `GET /sysprefs` read: `AllowTooManyOverride` 1, `AllowFineOverride` 0, `AllFinesNeedOverride` 1, `CheckPrevCheckout` `hardno`, `CircConfirmItemParts` 0, `AllowMultipleIssuesOnABiblio` 1, `AutoReturnCheckedOutItems` 0, `IssueLostItem` `alert`, `OverduesBlockCirc` `noblock`, `noissuescharge` 5. So on the test Koha, a member who owes any amount cannot borrow; setting `AllFinesNeedOverride` to 0 changes that.

## 5. Return books

Needed by brief 008 (`docs/briefs/008-return-books.md`).

| What | Where in Koha | Required value | Why |
| --- | --- | --- | --- |
| The service account's permissions | The patron's page, More, Set permissions | `circulate: circulate_remaining_permissions`. A superlibrarian has it. | Koha's routes `POST /checkins` and `GET /checkouts` need it. |
| System preference `HoldsAutoFill` | Administration, System preferences | Do | When a returned book is reserved, Koha sets it aside for the reader in the same return, and Minioasis tells staff whom it is for. With the preference off, Koha leaves the reservation pending, and staff are told to call the maintainer. Koha's default is off. |

When a returned book is late, Koha charges its overdue fine in the same return. Section 9 sets the preferences that this needs.

Confirmed in Koha's source at `v26.11.00`: `api/v1/swagger/paths/checkins.yaml` (the permission) and `Koha/REST/V1/Checkins.pm` (`HoldsAutoFill`). On the test Koha (Koha 26.11, 2026-12-04), with `HoldsAutoFill` off, a return of a reserved book left the reservation pending. Not yet seen with the preference on.

## 6. Edit member

Needed by brief 009 (`docs/briefs/009-edit-member.md`).

| What | Where in Koha | Required value | Why |
| --- | --- | --- | --- |
| System preference `FeeOnChangePatronCategory` | Administration, System preferences | Don't charge | When staff change a member's type, Koha would otherwise charge the new type's enrolment fee, and nobody would see or record it in Minioasis. The maintainer decided on 2026-12-08 that a change of type charges no fee. |
| Patron attribute types | Administration, Patron attribute types | `IC` and the three types of section 12, and no other | Since brief 028, an edit keeps every attribute other than the IC unchanged. An attribute type that no brief names is never shown in Minioasis. |

Confirmed on the test Koha (Koha 26.11, 2026-12-08): with `FeeOnChangePatronCategory` on, as the test Koha has it today, moving a member from `FREE` to `SPIKE` left the member owing 30. The maintainer turns it off in the test Koha and in production Koha.

## 7. Add a title and its copies

Needed by brief 013 (`docs/briefs/013-add-title.md`).

| What | Where in Koha | Required value | Why |
| --- | --- | --- | --- |
| The service account's permissions | The patron's page, More, Set permissions | `editcatalogue: edit_catalogue` and `editcatalogue: edit_items`. A superlibrarian has both. | Koha's routes `POST /biblios` and `POST /biblios/{biblio_id}/items` require them. |
| The material types | Administration, Item types | One item type for each material type, such as Book and Magazine | Staff choose a title's material type from this list. With none, staff cannot add a title. |
| The languages | Administration, Authorized values, category `LANG` | Only the languages that the library holds, each with its MARC language code as the value, such as `chi` with the description "Chinese" | Staff choose a title's language from this list. Koha installs `LANG` with about 490 languages, so the maintainer deletes those that the library does not need. |
| The library | Administration, Libraries | The library that `MINIOASIS_KOHA_LIBRARY_ID` names | Every new copy belongs to it. |

Confirmed on the test Koha (Koha 26.11, 2026-12-09): the service account created titles with `POST /biblios` and copies with `POST /biblios/{biblio_id}/items`. The test Koha holds one item type, `TEST`, and the category `LANG` with 487 values, including `chi`, `eng`, and `may`.

## 8. Renew a loan

Needed by brief 021 (`docs/briefs/021-renew-a-loan.md`).

| What | Where in Koha | Required value | Why |
| --- | --- | --- | --- |
| The service account's permissions | The patron's page, More, Set permissions | `circulate: circulate_remaining_permissions`. A superlibrarian has it. | Koha's route `POST /checkouts/{checkout_id}/renewal` requires it. |

Koha's circulation rules decide how often a loan can be renewed and for how long. Staff set both for each patron type in Minioasis (brief 004), and section 3 explains `ManualRenewalPeriodBase` and "No renewal before". These settings decide which other renewals Koha refuses, and what a renewal costs. Minioasis works with any value, and the maintainer chooses:

| Setting | Effect |
| --- | --- |
| `FineNoRenewals` | Section 12 requires it empty. Koha would otherwise refuse a renewal when the patron owes more than this amount (Koha's default 100). |
| `RestrictionBlockRenewing` | On: Koha refuses a renewal while the patron has a restriction. Koha's default is off. |
| `OverduesBlockRenewing` | "block": Koha refuses every renewal while the patron has any overdue book. "allow", Koha's default, and "blockitem" change nothing, because Minioasis refuses an overdue loan itself (brief 021, rule 4). |
| The rental charge of an item type (Administration, Item types) | Above 0: Koha charges the patron again at each renewal. Minioasis does not show it. |
| `AllowRenewalIfOtherItemsAvailable` | On: a reserved book can be renewed when another copy of the title can fill the reservation. Koha's default is off. |

Confirmed in Koha's source at `v26.11.00`: `Koha/REST/V1/Checkouts.pm` (`renew`), `C4/Circulation.pm` (`CanBookBeRenewed`, `AddRenewal`), and the defaults in `installer/data/mysql/mandatory/sysprefs.sql`. Not yet seen on the test Koha; the build's test Koha check covers it.

## 9. Fines and payments

Needed by brief 022 (`docs/briefs/022-fines-and-payments.md`).

| What | Where in Koha | Required value | Why |
| --- | --- | --- | --- |
| The service account's permissions | The patron's page, More, Set permissions | `updatecharges: remaining_permissions`, `borrowers: edit_borrowers`, and `parameters: manage_sysprefs`. A superlibrarian has all three. | Koha's routes `GET /patrons/{patron_id}/account`, its debits and credits, and `POST /patrons/{patron_id}/account/credits` require the first two; `GET /sysprefs` requires the third. |
| System preference `finesMode` | Administration, System preferences | Calculate and charge | Koha charges an overdue fine at the return only in this mode (`C4/Circulation.pm`, `_CalculateAndUpdateFine`). With it off, staff see no overdue fines, and the fine per day of a patron type has no effect. |
| System preference `finesCalendar` | Administration, System preferences | Don't charge fines on days the library is closed (`noFinesWhenClosed`) | The maintainer decided on 2026-12-11 that no fine is charged for a closed day. Minioasis's estimate skips the same days (brief 022, rule 7). |
| The library's closed days | Tools, Calendar, for the library that `MINIOASIS_KOHA_LIBRARY_ID` names | The weekly closing days and every holiday | Koha and Minioasis skip only the days that the calendar marks closed. |
| System preference `CalculateFinesOnReturn` | Administration, System preferences | Do | Koha charges the overdue fine when the book is returned. Koha's default is on. |
| Koha's scheduled job `fines.pl` | The Koha server's scheduled jobs | Not running | The maintainer decided on 2026-12-11 that Koha charges a fine at the return, not every night. Minioasis shows an estimate for late books still on loan instead (brief 022, rule 7). |

These preferences change the estimate of a late book's fine or what a payment does. Minioasis works with either value, and the maintainer chooses:

| System preference | Effect |
| --- | --- |
| `FinesIncludeGracePeriod` | On: once a book is later than the grace period, the fine counts the grace days too. Minioasis's estimate reads it. |
| `RenewAccruingItemWhenPaid` | Has no effect while `fines.pl` does not run. |
| `UpdateItemLostStatusWhenPaid`, `UpdateItemLostStatusWhenWriteOff`, and `MarkLostItemsAsReturned` | When staff pay or waive a lost-book charge, Koha can change the book's lost status or end its loan. Lost-book charges arise only when the maintainer marks a book lost in Koha. |

Confirmed on the test Koha (Koha 26.11, 2026-12-11): `finesMode` is off, so the test Koha charges no overdue fine today; `CalculateFinesOnReturn` 1, `RequirePaymentType` 0, `UseCashRegisters` 0, `AccountAutoReconcile` 0, `FinesIncludeGracePeriod` 1, `finesCalendar` `noFinesWhenClosed`. On a throwaway patron, a `PAYMENT` credit without charge numbers settled every owed charge, a `WRITEOFF` credit with one charge number settled that charge, a second payment when nothing was owed was stored as unapplied credit, and a credit sent for one patron with the charge number of another patron settled the other patron's charge.

## 10. Reservations

Needed by brief 023 (`docs/briefs/023-reservations.md`). Section 5 already requires `HoldsAutoFill`, which sets a returned book aside for its reader. Staff set each patron type's reservation limit and pickup days in Minioasis (brief 023, part 2, step 10); the values below apply to a patron type that shows "Not set".

| What | Where in Koha | Required value | Why |
| --- | --- | --- | --- |
| The service account's permissions | The patron's page, More, Set permissions | `reserveforothers` and `borrowers: edit_borrowers`. A superlibrarian has them. | Koha's routes `GET /holds`, `POST /holds`, `DELETE /holds/{hold_id}`, and `GET /patrons/{patron_id}/holds` require them. |
| The library of `MINIOASIS_KOHA_LIBRARY_ID` | Administration, Libraries | "Pickup location" is "Yes" | Minioasis names this library as the pickup library, and Koha refuses a pickup library that is not a pickup location. |
| "Holds allowed (total)" | Administration, Circulation and fine rules, the default rule for all patron categories and item types | 5 (tundx, 2026-12-11) | Without any such rule, Koha refuses every reservation (`noReservesAllowed`). `maxreserves` (Koha's default 50) and "Holds allowed (daily)" must not be lower than the highest limit of a patron type. |
| "Holds per record (count)" | The same rule | 1 | A patron can reserve a title only once. Minioasis checks this too (brief 023, rule 4). |
| "Holds pickup period (day)" | The same rule | Empty | Then `ReservesMaxPickUpDelay` applies. |
| System preference `ReservesMaxPickUpDelay` | Administration, System preferences | 3 (tundx, 2026-12-11) | The days that a book ready for pickup waits, for a patron type without its own pickup days. |
| System preference `ExpireReservesMaxPickUpDelay` | The same | Allow | Koha's nightly job cancels a reservation that is ready for pickup after its last day. |
| System preference `ExpireReservesAutoFill` | The same | Do | When the nightly job cancels such a reservation, Koha sets the book aside for the next patron in the queue. |
| System preference `ExpireReservesMaxPickUpDelayCharge` | The same | 0 | A patron who does not collect a book is not charged. |
| System preference `maxoutstanding` | The same | Empty (section 12) | Koha would otherwise refuse a reservation when the patron owes more than this amount (Koha's default 5). Minioasis refuses a reservation for a patron who owes at least the deposit (brief 030). |
| The nightly job `cancel_expired_holds.pl` | The server's daily cron | Runs every day | The Debian package's daily cron (`debian/koha-core.koha-common.cron.daily`) runs it for every enabled Koha. Without it, a reservation that is ready for pickup is never cancelled. |

Confirmed in Koha's source at `v26.11.00`: `Koha/REST/V1/Holds.pm`, `C4/Reserves.pm` (`CanItemBeReserved`, `CancelExpiredReserves`), `Koha/Hold.pm` (`cancel`, `set_waiting`), and the defaults in `installer/data/mysql/mandatory/sysprefs.sql`. On the test Koha (2026-12-11), `HoldsAutoFill` is on; the default rule has "Holds per record" 1 and "Holds allowed (total)" 10; `ReservesMaxPickUpDelay` is 7; and `ExpireReservesMaxPickUpDelay` and `ExpireReservesAutoFill` are off. Confirmed on the test Koha (2026-12-11) by a spike and by the check of brief 023: `POST /holds` placed a reservation while a copy was on the shelf (decision 3); it placed one for an expired patron, so Minioasis checks rule 2 itself; it refused with 403 and the error "Hold cannot be placed. Reason: tooManyReserves" when the patron type allowed 1 reservation, and "Reason: tooManyHoldsForThisRecord" for a second reservation of a title; it answered 500, not 404, for a title that does not exist; a return set the book aside with the last day 4 days after the day it was set aside, from the patron type's `holds_pickup_period` 4, although `ReservesMaxPickUpDelay` is 7; and a check-out of that book to its patron filled the reservation. The check did not set `ExpireReservesMaxPickUpDelay` or `ExpireReservesAutoFill`, because Koha's REST API cannot set a system preference; they matter only to the nightly job, which the check does not run. Whether the test Koha's server runs the nightly job is not known.

## 11. Catalogue lists

Needed by brief 026 (`docs/briefs/026-catalogue-lists.md`).

| What | Where in Koha | Required value | Why |
| --- | --- | --- | --- |
| The service account's permissions | The patron's page, More, Set permissions | `acquisition: vendors_manage`. A superlibrarian has it. | Minioasis keeps the publisher and source lists as Koha vendors, through `GET`, `POST`, and `DELETE` on `/acquisitions/vendors`. |
| The vendors of the type `Publisher` and of the type `Source` | Acquisitions, Vendors | Staff keep them on the page "Catalogue lists". The maintainer does not edit them in Koha. | A vendor of another type never appears in Minioasis. A vendor that the maintainer gives one of these two types appears in its list. |

Confirmed on the test Koha (Koha 26.11, 2026-12-11): the service account created, filtered by `type` and `name`, paged with `X-Total-Count`, and deleted vendors. The test Koha held no vendor before the check and holds none after it.

## 12. Membership, deposit, and the patron's status

Needed by brief 028 (`docs/briefs/028-membership-dates.md`), brief 029 (`docs/briefs/029-upgrade-and-renew-membership.md`), and brief 030 (`docs/briefs/030-deposit-and-patron-status.md`). The maintainer sets these in production Koha only when these briefs are transferred, because Minioasis must already refuse services to a suspended patron when Koha stops doing so.

| What | Where in Koha | Required value | Why |
| --- | --- | --- | --- |
| System preference `AllFinesNeedOverride` | Administration, System preferences | Don't require | A patron who owes less than the deposit may borrow (brief 030). With the preference on, Minioasis refuses every loan to a patron who owes any amount (section 4). |
| System preferences `noissuescharge`, `FineNoRenewals`, and `maxoutstanding` | Administration, System preferences | Empty | Minioasis alone decides whether debt stops a patron (brief 030, rule 3). An empty value makes Koha skip its own check (`Koha/Patron.pm`, `is_patron_inside_charge_limits` and `can_place_holds`; `C4/Circulation.pm`, `CanBookBeRenewed`). A type's own checkout charge limit, below, still applies in Koha, and it is the deposit. |
| The enrollment period of each patron type | Administration, Patron categories | 1 month or 12 months | Minioasis offers only these two lengths, a month of 30 days and a year of 365 days (brief 028). A type with another length is shown as "Not usable". |
| The checkout charge limit of each patron type | Administration, Patron categories | The deposit of the type, a whole amount | Minioasis reads it as the deposit (brief 030, rule 1). A type that Minioasis creates gets it from the form, so the maintainer sets it only for a type that existed before. Koha refuses a loan when the patron owes more than it, which agrees with Minioasis. |
| The fine amount of each patron type | Administration, Circulation and fine rules | Do not change it once set | Koha charges the rate that applies on the day of the return, so a change alters the fines of every book on loan (brief 028, decision 4). |
| Debit type `UPGRADE` | Administration, Debit types | Code `UPGRADE`, description "Membership upgrade fee" | Minioasis charges an upgrade with it (brief 029, rule 5). A renewal uses Koha's built-in `ACCOUNT_RENEW`. |
| Patron attribute type `TERMINATED` | Administration, Patron attribute types | Not repeatable, not unique | It marks a terminated patron, with the date and the reason (brief 030, rule 6). |
| Patron attribute type `NEXT_TYPE` | Administration, Patron attribute types | Not repeatable, not unique | It holds the patron type booked at a renewal and the day it starts (brief 029, rule 8). |
| Patron attribute type `DEFERRED` | Administration, Patron attribute types | Repeatable, not unique | It holds the number of each deferred charge (brief 030, rule 5). |
| Koha's time zone | The Koha server's configuration | The time zone that `MINIOASIS_TIME_ZONE` names (brief 028) | Koha decides that a patron has expired by its own date, and Minioasis by the date in `MINIOASIS_TIME_ZONE`. With two zones, the two can differ for some hours. |
| System preference `FeeOnChangePatronCategory` | Administration, System preferences | Don't charge (section 6) | Minioasis charges an upgrade itself, and a booked type switches without a fee. |

After brief 028 is transferred, the maintainer may delete the values of the authorised value category `Bsort1`. Minioasis no longer reads them, and the values stored in patrons' `statistics_1` stay unchanged.

Confirmed in Koha's source at `v26.11.00`: `Koha/Patron/Category.pm` (`get_expiry_date`), `Koha/Patron.pm` (`is_expired`, `is_patron_inside_charge_limits`), and `Koha/REST/V1/Patrons/Account.pm` (`add_debit`, which accepts any existing debit type). On the test Koha (Koha 26.11, 2026-12-12, read only): `AllFinesNeedOverride` 1, `noissuescharge` 5, `FineNoRenewals` 100, `maxoutstanding` 5, `FeeOnChangePatronCategory` 0; every patron type except `TEST` has the enrollment period 12 and no checkout charge limit; `GET /patrons` answered with `account_balance` embedded; `GET /patrons/1/restrictions` answered 404. Not yet tried: a category created with `no_issues_charge`, and a debit of the type `UPGRADE` or `ACCOUNT_RENEW` through the API.
