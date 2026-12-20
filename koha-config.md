- **Access:** Level 2
- **Last Updated:** 2026-12-20

# Koha configuration

This file lists every Koha setting and record that Minioasis needs, and why. The maintainer sets each one in the test Koha and in production Koha. The settings of Minioasis itself, such as `MINIOASIS_KOHA_BASE_URL`, are in `docs/running.md`. What Minioasis cannot do because of Koha is in `limitation.md`.

`.github/CODEOWNERS` lists this file, so a change to it is Level 2. A brief that needs a new Koha setting adds its row here in the brief's own pull request. A row is removed only when no feature needs it any more.

In production Koha, the maintainer changes `AllFinesNeedOverride`, `noissuescharge`, `FineNoRenewals`, and `maxoutstanding` (the section "Debt") only when brief 030 is transferred, because Minioasis must already refuse services to a suspended patron when Koha stops doing so.

"System preference" means Administration, System preferences, in Koha's staff interface. The project uses Koha 26.11.

## Installation

| What is needed | Value | Why | Needed by |
| --- | --- | --- | --- |
| Optional data in Koha's web installer (MARC 21) | Tick only "MARC 21 matching rules". The maintainer may also tick the default authorised values, for the maintainer's own work in Koha's screens. Leave every other option unticked. | Minioasis uses none of the optional data. Koha uses the matching rules when it imports a file of title records, which Minioasis never does. The sample patron categories would appear to staff as patron types, and the sample currency is USD. | Brief 004 |

## Access

| What is needed | Value | Why | Needed by |
| --- | --- | --- | --- |
| System preference `RESTOAuth2ClientCredentials` | Enable | Minioasis signs in to Koha's REST API with the OAuth 2.0 client credentials grant. | Every feature |
| The service account (Patrons) | One patron record that only Minioasis uses, with the permission "superlibrarian" | Every call to Koha runs with this account's permissions, and a superlibrarian has every permission that a feature needs. | Every feature |
| The service account's API key (the patron's page, More, Manage API keys) | One active key. Its client ID and secret are the values of `MINIOASIS_KOHA_CLIENT_ID` and `MINIOASIS_KOHA_CLIENT_SECRET`. | They are the credentials of the client credentials grant. They are secrets and are never written in the repository. | Every feature |
| Every patron who is not a library patron, such as the administrator patron that Koha's web installer creates and the service account | A patron category of the type "Staff", and a card number that is not only digits, such as `ADMIN` | Minioasis leaves categories of the type "Staff" out of the patron types, and their patrons out of every patron search, so staff never see these accounts. The present patrons keep card numbers of 1 to 4 digits when they are imported, and Koha refuses a second patron with the same card number, so an account with a card number in digits could block the import of a patron. | Briefs 003, 006, 047 |
| The library (Administration, Libraries) | The library that `MINIOASIS_KOHA_LIBRARY_ID` names. It is the service account's library, and its "Pickup location" is "Yes". | Every new patron and copy belongs to it, and every payment is recorded at it. Koha lists only the patron categories and languages that this library may use. Reservations are picked up there, and Koha refuses a pickup library that is not a pickup location. | Briefs 003, 013, 022, 023 |

## Patrons

| What is needed | Value | Why | Needed by |
| --- | --- | --- | --- |
| System preference `autoMemberNum` | Do | Koha gives each new patron the next card number. Minioasis sends no card number, so with the preference off a new patron gets none and Minioasis answers the add with an error. | Brief 003 |
| System preference `ExtendedPatronAttributes` | Enable | It turns on patron attributes, which hold the IC and the three marks below. | Briefs 003, 029, 030 |
| Patron attribute type `IC` (Administration, Patron attribute types) | Code exactly `IC`, "Unique identifier" ticked, "Repeatable" not ticked | It holds the patron's IC. "Unique identifier" makes Koha refuse a second patron with the same IC, which is the only protection against adding a patron twice. | Brief 003 |
| Patron attribute type `NEXT_TYPE` | Not repeatable, not unique, not mandatory | It holds the patron type booked at a renewal and the day on which it starts. | Brief 029 |
| Patron attribute type `TERMINATED` | Not repeatable, not unique, not mandatory | It marks a terminated patron, with the date and the reason. | Brief 030 |
| Patron attribute type `DEFERRED` | Repeatable, not unique, not mandatory | It holds the number of each deferred charge. | Brief 030 |
| Any other patron attribute type | Not mandatory | Minioasis sends only the IC when it adds a patron, and Koha refuses a new patron who lacks a mandatory attribute. | Brief 003 |
| System preference `RequirePaymentType` | Don't require | Minioasis records every payment without a payment type. With the preference on, Koha's source shows that Koha refuses such a payment, so a new patron would still owe the enrolment fee. This has not been tried. | Briefs 003, 022 |
| System preference `FeeOnChangePatronCategory` | Don't charge | Minioasis charges an upgrade itself, and a booked type starts without a fee. With the preference on, Koha charges the new type's enrolment fee as well, and Minioasis neither shows nor records it. | Briefs 009, 029 |
| Patron types (Administration, Patron categories) | One category for each patron type, not of the type "Staff". Staff create them in Minioasis. | They are the "Patron type" list. With none, staff cannot add a patron. | Briefs 003, 004 |
| The enrolment period of each patron type | 1 month or 12 months | Minioasis offers only a month of 30 days and a year of 365 days. It shows a type with another length as "Not usable". | Brief 028 |
| The checkout charge limit of each patron type | The type's deposit, a whole amount. An empty limit is a deposit of 0, so any debt suspends the patron. | Minioasis reads it as the deposit. Koha refuses a loan when the patron owes more than it, which agrees with Minioasis. Minioasis sets it for a type that it creates, so the maintainer sets it only for an older type. | Brief 030 |
| The present patrons, imported before production use | Each card number a plain number without leading zeros. Each IC in the attribute `IC`, in upper case, without spaces or hyphens. | Koha continues the card numbers from the highest number that it holds, and Minioasis recognizes a returning patron only by an IC in this form. | Brief 003 |

## Debt

| What is needed | Value | Why | Needed by |
| --- | --- | --- | --- |
| System preference `AllFinesNeedOverride` | Don't require | A patron who owes less than the deposit may borrow. With the preference on, Koha asks for a confirmation for any debt, and Minioasis refuses every loan that needs a confirmation. | Briefs 007, 030 |
| System preferences `noissuescharge`, `FineNoRenewals`, and `maxoutstanding` | Empty | Minioasis alone decides whether debt stops a patron. An empty value makes Koha skip its own debt check for loans, renewals, and reservations. The type's checkout charge limit still applies. | Brief 030 |
| Debit type `UPGRADE` (Administration, Debit types) | Code `UPGRADE`, description "Membership upgrade fee" | Minioasis charges an upgrade with it. A renewal uses Koha's built-in debit type `ACCOUNT_RENEW`. | Brief 029 |

## Circulation rules

All rows are in Administration, Circulation and fine rules.

| What is needed | Value | Why | Needed by |
| --- | --- | --- | --- |
| The rules of a patron type | Set only in Minioasis. No rule for a single item type. | Minioasis sets and shows a type's rules for all libraries and all item types. A rule for one item type can override them in Koha without showing in Minioasis, and it stops the book limit from being a total. | Brief 004 |
| Rules for a single library | None, at any level, including in Koha's web installer | Koha prefers a rule that names the library to every rule for all libraries, even when the library's rule is for all patron categories. Such a rule would therefore override the rules that Minioasis sets for every patron type, without showing in Minioasis. | Brief 004 |
| "Total current checkouts allowed" | Empty at every level | Koha refuses a loan when a patron's loans reach this number, whatever the type's book limit is. Minioasis can neither set nor show it. | Brief 004 |
| The default rule (all libraries, all patron categories, all item types) | It exists, with "Current checkouts allowed", a loan period in days, "Holds allowed (total)" 5, "Holds per record (count)" 1, and "Holds pickup period (day)" empty. When Koha's web installer asks for the first circulation rule, the maintainer creates this rule, with library "All", patron category "All", and item type "All". | Koha applies it to a patron type whose limits show "Not set" in Minioasis. Without "Current checkouts allowed" or "Holds allowed (total)", a patron of such a type cannot borrow or reserve. Its fine grace period, hard due date, and "No renewal before" apply to every type, because Minioasis does not set them. Its overdue fines cap is empty, because with a cap below a copy's price the copy would never count as lost. | Briefs 004, 022, 023, 037 |
| "Cap fine at replacement price" in the default rule | Ticked | Koha then charges a late book's fine up to the copy's price and no more, and Minioasis counts the copy as lost when the fine reaches the price (brief 037, rule 4). Minioasis does not set this rule for a patron type, so the default rule applies to every type. | Briefs 031, 037 |
| System preference `useDefaultReplacementCost` | Don't use | With it on, Koha caps the fine of a copy without a price at its item type's default cost, and the copy would then never count as lost in Minioasis, which knows only the copy's own price. | Brief 031 |
| "Default lost item fee refund on return policy" | "Refund lost item charge (only if unpaid)" | When staff mark a lost book found, Koha removes what the patron still owes for it and keeps any money already paid. Koha's default, "Refund lost item charge", would turn money already paid into credit, which stops staff from taking payments in Minioasis (brief 022, step 13). | Brief 039 |
| System preference `NoRefundOnLostReturnedItemsAge` | Empty | With a number of days, Koha keeps the whole charge of a book that turns up after that many days, and an unpaid charge would stay owed. | Brief 039 |
| System preference `useDaysMode` | Use the calendar to push the due date to the next open day (`Datedue`) | The maintainer decided on 2026-12-15 that a due date never falls on a closed day, at check-out and at renewal. The value "Use the calendar to skip days the library is closed" (`Calendar`) would instead make every loan longer by each closed day inside it. | Briefs 007, 021 |
| The fine amount of each patron type | Never changed once set | Koha charges the rate that applies on the day of the return, so a change would alter the fine of every book on loan. Minioasis therefore locks it. | Brief 028 |

## Returns, fines, and reservations

| What is needed | Value | Why | Needed by |
| --- | --- | --- | --- |
| System preference `HoldsAutoFill` | Do | When a returned book is reserved, Koha sets it aside for the patron who reserved it in the same return, and Minioasis tells staff whom it is for. With the preference off, the reservation stays pending. | Briefs 008, 023 |
| System preference `AllowHoldsOnDamagedItems` | Allow | A reserved copy that staff mark damaged at its return is still set aside for the patron who reserved it, and staff see both facts in one panel. With the preference off, Koha ignores a damaged copy for reservations, and the reservation stays pending without a word to staff. Koha's default is Allow. | Brief 044 |
| System preference `itemBarcodeInputFilter` | Empty | A return with "Damaged" ticked first finds the copy by its barcode exactly as typed, while Koha's return applies this filter. With a filter, the two could find different copies, or none. | Brief 044 |
| System preference `finesMode` | Calculate and charge | Koha charges overdue fines, at night and at the return, only in this mode. With it off, no overdue fine is charged, and a type's fine per day has no effect. | Briefs 022, 037 |
| System preference `RenewAccruingItemWhenPaid` | Don't renew | With it on, Koha renews a late book as soon as a payment settles its growing fine, which brief 021, rule 4, forbids. | Brief 037 |
| System preference `CalculateFinesOnReturn` | Do | At the return, Koha adds the fine of the return day to the fine that the nightly job has built up. | Briefs 022, 037 |
| System preference `MaxFine` | Empty | With a value below a copy's price, Koha's fine for that copy would stop below the price, and the copy would never count as lost (brief 037, rule 4). | Brief 037 |
| System preference `finesCalendar` | Use the calendar (`noFinesWhenClosed`) | The maintainer decided that a closed day costs no fine. | Brief 022 |
| The library's closed days (Tools, Calendar) | The weekly closing days and every holiday, entered by the maintainer | Koha moves due dates and skips fines only on the days that the calendar marks closed. Minioasis cannot change the calendar (`limitation.md`). | Briefs 007, 021, 022 |
| Loans already due on a new holiday (Tools, Batch extend due dates) | After adding a holiday, the maintainer moves every loan due from its first to its last day to the first open day after it: "Due date from" and "Due date to" are the holiday's first and last day, and "Hard due date" is the first open day after it. | The maintainer decided that a due date never falls on a holiday, also for a book lent before the holiday was added. Koha does not move an existing due date when the calendar changes, and Minioasis cannot change a due date without a renewal. | Briefs 007, 021 |
| Koha's nightly job `fines.pl` | Runs every day at 00:05, in the time zone that `MINIOASIS_TIME_ZONE` names. The maintainer removes the line `koha-foreach --chdir --enabled /usr/share/koha/bin/cronjobs/fines.pl` from `/etc/cron.daily/koha-common`, where Koha's Debian package runs it in the early morning, and runs the same command at 00:05 from a file in `/etc/cron.d`. | The maintainer decided on 2026-12-15 that Koha updates every late book's fine each night, so that "Owes" includes the fines of books still at home for the whole day, and a patron is suspended on them (brief 030). | Brief 037 |
| System preference `ReservesMaxPickUpDelay` | 3 | The days that a book ready for pickup waits, for a patron type without its own pickup days. | Brief 023 |
| System preference `ExpireReservesMaxPickUpDelay` | Allow | Koha's nightly job cancels a reservation that is not collected in time. | Brief 023 |
| System preference `ExpireReservesAutoFill` | Do | When the nightly job cancels such a reservation, Koha sets the book aside for the next patron in the queue. | Brief 023 |
| System preference `ExpireReservesMaxPickUpDelayCharge` | 0 | A patron who does not collect a book is not charged. | Brief 023 |
| System preference `maxreserves`, and "Holds allowed (daily)" in the default rule | Not lower than the highest reservation limit of a patron type | Otherwise Koha refuses a reservation that Minioasis allows. | Brief 023 |
| "Maximum total holds allowed (count)" in the default policy for each patron category | Empty | Otherwise Koha refuses a reservation at that number, whatever the type's reservation limit in Minioasis is. | Brief 023 |
| Koha's nightly job `cancel_expired_holds.pl` | Runs every day. The daily cron of Koha's Debian package runs it. | Without it, a reservation ready for pickup is never cancelled. Whether the test Koha's server runs it is not known. | Brief 023 |

## Catalogue

| What is needed | Value | Why | Needed by |
| --- | --- | --- | --- |
| Koha's MARC flavour (system preference `marcflavour`) | MARC 21 | Minioasis writes each title as a MARC 21 record. | Brief 013 |
| Item types (Administration, Item types) | One item type for each material type, such as Book and Magazine. The maintainer adds a new one here when the library needs it. | Staff choose a title's material type from this list. With none, staff cannot add a title. Koha's REST API can only read item types, so Minioasis cannot add or rename one (the maintainer's decision of 2026-12-13). | Brief 013 |
| Authorised value category `LANG` (Administration, Authorized values) | Only the languages that the library holds, each with its MARC language code as the value, such as `chi` with the description "Chinese" | Staff choose a title's language from this list. Koha installs about 490 languages, so the maintainer deletes those that the library does not need. | Brief 013 |
| Vendors of the types `Publisher`, `Source`, `Series`, and `Tag` (Acquisitions, Vendors) | Staff keep them on the page "Catalogue lists". The maintainer does not edit them in Koha. | Minioasis keeps these four lists as Koha vendors, and titles and copies hold a vendor's number. A vendor of another type never appears in Minioasis. | Briefs 026, 032, 033 |
| Koha's own mappings in the default framework (Administration, Koha to MARC mapping) | Unchanged: `245 $a` to `biblio.title`, `100 $a` to `biblio.author`, `020 $a` to `biblioitems.isbn`, `022 $a` to `biblioitems.issn`, `264 $b` to `biblioitems.publishercode`, `490 $a` to `biblio.seriestitle`, and `942 $c` to `biblioitems.itemtype` | Minioasis finds titles by the title, author, ISBN, ISSN, publisher, series, and material type that Koha copies from these places into its columns. Without a mapping, a search by that field finds nothing. | Briefs 010, 025, 032, 048 |
| Koha to MARC mapping (Administration, Koha to MARC mapping), default framework | `biblioitems.collectiontitle` mapped to `690 $a` | Titles hold their tags in `690 $a`, which no column of Koha holds by default. With the mapping, Koha copies the tags into `collection_title`, where Minioasis can find the titles that use a tag. Without it, a search by tag finds nothing, and a tag in use can be removed. | Briefs 032, 033 |

## History

| What is needed | Value | Why | Needed by |
| --- | --- | --- | --- |
| System preferences `CataloguingLog`, `IssueLog`, `ReturnLog`, and `RenewalLog` | Log | Koha writes a row of its log for each change of a title or copy, each loan, each return, and each renewal. The page "History" shows these rows. | Brief 034 |

## Koha's server

| What is needed | Value | Why | Needed by |
| --- | --- | --- | --- |
| Koha's time zone | The time zone that `MINIOASIS_TIME_ZONE` names | Koha decides that a patron has expired by its own date, and Minioasis by the date in `MINIOASIS_TIME_ZONE`. With two different zones, the two disagree for some hours each day. | Brief 028 |

## Choices that Minioasis works with

Minioasis works with any value of these settings, and the maintainer chooses.

| Setting | Effect |
| --- | --- |
| `AutoEmailNewUser` | On: Koha emails a welcome to a new patron who has an email address. |
| `EmailPatronRegistrations` | On: Koha emails the library about each new patron. |
| `uppercasesurnames` | On: Koha stores the last name in upper case, and Minioasis shows it so. |
| `EnhancedMessagingPreferences` | On: a new patron gets the default messaging preferences of the patron category. |
| `CheckPrevCheckout` | On: a patron who borrowed the same title before is refused a loan. |
| `CircConfirmItemParts` | On: a book with accompanying materials is refused. |
| `AllowMultipleIssuesOnABiblio` | Off: a patron cannot borrow a second copy of a title. |
| `AutoReturnCheckedOutItems` | On: a book on loan to another patron is returned from that patron and lent. Off: it is refused. |
| `IssueLostItem` | `confirm` or `block`: a lost book is refused. `alert` or `nothing`: it is lent, and Koha clears its lost status. |
| `OverduesBlockCirc` | `block` or `confirmation`: a patron with an overdue book is refused a loan. |
| `OverduesBlockRenewing` | `block`: every renewal is refused while the patron has an overdue book. |
| `RestrictionBlockRenewing` | On: every renewal is refused while the patron has a restriction. |
| `AllowRenewalIfOtherItemsAvailable` | On: a reserved book can be renewed when another copy of the title can fill the reservation. |
| `ManualRenewalPeriodBase` | Whether a renewal's days count from the loan's due date or from the day of the renewal. |
| `FinesIncludeGracePeriod` | On: once a book is later than the grace period, the fine counts the grace days too. |
| The rental charge of an item type (Administration, Item types) | Above 0: Koha charges the patron at each loan and at each renewal, and Minioasis does not show the charge. |
| `UpdateItemLostStatusWhenPaid`, `UpdateItemLostStatusWhenWriteoff`, and `MarkLostItemsAsReturned` | When staff pay or waive a lost-book charge, Koha can change the book's lost status or end its loan. |

After brief 028 is transferred, the maintainer may delete the values of the authorised value category `Bsort1`, because Minioasis no longer reads them.

## The test Koha only

The test Koha checks (`docs/running.md`) need these records. Do not delete them.

| Record | Value | Why |
| --- | --- | --- |
| The library and the item type `TEST`, and the language `chi` in `LANG` | As they are | The checks add copies of this item type at this library, and titles in this language. |
| The service account's category `TEST` | Category type "Staff" | Checks confirm that a "Staff" category is left out of the patron types. |
| Patron type `FREE` | Enrolment fee 0, 12 months, no checkout charge limit | Checks add their patrons to it. |
| Patron type `SPIKE` | Enrolment fee 30, 12 months, category type "Adult". Rules for all libraries and all item types: current checkouts allowed 3, loan period 21 days, renewals allowed 2, renewal period 14, fine amount 0.5, fine charging interval 1, holds allowed (total) 5, and holds pickup period 3. | The checks of brief 004 change its rules and set them back to these values, because Koha's REST API cannot delete a category that a check would create. Other checks use it as a yearly type with a fee and a fine. |
| Patron types `RESCHECK`, `MONTHCHECK`, and `DEPCHECK` | Created by the checks of briefs 023, 029, and 030 when they are missing | They are a type that allows one reservation, a type of 1 month, and a type with a deposit. |
