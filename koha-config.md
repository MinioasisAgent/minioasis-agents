- **Access:** Level 2
- **Last Updated:** 2026-12-21

# Koha configuration

This file is the maintainer's checklist for setting up a Koha that Minioasis uses, the test Koha and production Koha alike. The settings of Minioasis itself, such as `MINIOASIS_KOHA_BASE_URL`, are in `docs/running.md`. What Minioasis cannot do because of Koha is in `limitation.md`.

The file has three kinds of section:

- **"Set in Koha"** (the first nine sections). The maintainer sets each of these in Koha's staff interface or on Koha's server. Where a table has the column "Koha's default", a row whose default already equals the value needs no change on a new Koha, but the maintainer checks it.
- **"Set by Minioasis".** Minioasis writes these into Koha when staff work. The maintainer does not set or change them in Koha.
- **"The maintainer's choice"** and **"The test Koha only".** Minioasis works with any value of the first, and the second applies to the test Koha alone.

In production Koha, the maintainer changes `AllFinesNeedOverride`, `noissuescharge`, `FineNoRenewals`, and `maxoutstanding` only when brief 030 is transferred, because Minioasis must already refuse services to a suspended patron when Koha stops doing so.

`.github/CODEOWNERS` lists this file, so a change to it is Level 2. A brief that needs a new Koha setting adds its row here in the brief's own pull request. A row is removed only when no feature needs it any more. The project uses Koha 26.11, and every "Koha's default" is from Koha's source at `v26.11.00`.

## Set in Koha: the web installer

| Step | Value | Why | Needed by |
| --- | --- | --- | --- |
| MARC flavour | MARC 21 | Minioasis writes each title as a MARC 21 record. | Brief 013 |
| Optional data (MARC 21) | Tick only "MARC 21 matching rules". The maintainer may also tick the default authorised values, for the maintainer's own work in Koha's screens. Leave every other option unticked. | Minioasis uses none of the optional data. The sample patron categories would appear to staff as patron types, and the sample currency is USD. | Brief 004 |
| The first circulation rule | Library "All", patron category "All", and item type "All". This is the default rule of the section "Set in Koha: circulation and fine rules". | A first rule for one library would override every rule that Minioasis sets for a patron type. | Brief 004 |
| The administrator patron | A patron category of the type "Staff", and a card number that is not only digits, such as `ADMIN` | The same reason as for the service account, in the section "Set in Koha: patrons and patron categories". | Briefs 003, 006, 047 |

## Set in Koha: system preferences

All rows are in Administration, System preferences.

| Preference | Set to | Koha's default | Why | Needed by |
| --- | --- | --- | --- | --- |
| `RESTOAuth2ClientCredentials` | Enable | Disable | Minioasis signs in to Koha's REST API with the OAuth 2.0 client credentials grant. | Every feature |
| `autoMemberNum` | Do | Don't | Koha gives each new patron the next card number. Minioasis sends no card number, so with the preference off a new patron gets none and Minioasis answers the add with an error. | Brief 003 |
| `ExtendedPatronAttributes` | Enable | Enable | It turns on patron attributes, which hold the IC and the three marks of the section "Set in Koha: patron attribute types". | Briefs 003, 029, 030 |
| `RequirePaymentType` | Don't require | Don't require | Minioasis records every payment without a payment type. With the preference on, Koha's source shows that Koha refuses such a payment, so a new patron would still owe the enrolment fee. This has not been tried. | Briefs 003, 022 |
| `FeeOnChangePatronCategory` | Don't charge | Charge | Minioasis charges an upgrade itself, and a booked type starts without a fee. With the preference on, Koha charges the new type's enrolment fee as well, and Minioasis neither shows nor records it. | Briefs 009, 029 |
| `AllFinesNeedOverride` | Don't require | Require | A patron who owes less than the deposit may borrow. With the preference on, Koha asks for a confirmation for any debt, and Minioasis refuses every loan that needs a confirmation. | Briefs 007, 030 |
| `noissuescharge`, `FineNoRenewals`, and `maxoutstanding` | Empty | 5, 100, and 5 | Minioasis alone decides whether debt stops a patron. An empty value makes Koha skip its own debt check for loans, renewals, and reservations. The type's checkout charge limit still applies. | Brief 030 |
| `useDaysMode` | Use the calendar to push the due date to the next open day (`Datedue`) | Use the calendar to skip days the library is closed (`Calendar`) | The maintainer decided on 2026-12-15 that a due date never falls on a closed day, at check-out and at renewal. The default would instead make every loan longer by each closed day inside it. | Briefs 007, 021 |
| `finesMode` | Calculate and charge | Don't calculate | Koha charges overdue fines, at night and at the return, only in this mode. With it off, no overdue fine is charged, and a type's fine per day has no effect. | Briefs 022, 037 |
| `CalculateFinesOnReturn` | Do | Do | At the return, Koha adds the fine of the return day to the fine that the nightly job has built up. | Briefs 022, 037 |
| `finesCalendar` | Ignore the calendar (`ignoreCalendar`) | Use the calendar (`noFinesWhenClosed`) | The maintainer decided on 2026-12-20 that every calendar day after the due date costs a fine, a closed day included. A book due on 1 January and returned on 3 January costs 2 days, even when 2 January is a holiday. | Briefs 022, 037 |
| `MaxFine` | Empty | Empty | `MaxFine` limits the total of all of a patron's fines. Minioasis limits the fine of each book instead, through the patron type's fine cap (brief 051). With a value, a fine could stop below the cap, and the book would never show "Lost". | Briefs 037, 051 |
| `useDefaultReplacementCost` | Don't use | Don't use | With it on, Koha uses the item type's default cost as the price of a copy without a price. Minioasis knows only the copy's own price, so it would show "Lost" at a different amount from the one at which Koha's fine stops. | Briefs 031, 051 |
| `RenewAccruingItemWhenPaid` | Don't renew | Don't renew | With it on, Koha renews a late book as soon as a payment settles its growing fine, which brief 021, rule 4, forbids. | Brief 037 |
| `NoRefundOnLostReturnedItemsAge` | Empty | Empty | With a number of days, Koha keeps the whole charge of a book that turns up after that many days, and an unpaid charge would stay owed. | Brief 039 |
| `HoldsAutoFill` | Do | Don't | When a returned book is reserved, Koha sets it aside for the patron who reserved it in the same return, and Minioasis tells staff whom it is for. With the preference off, the reservation stays pending. | Briefs 008, 023 |
| `AllowHoldsOnDamagedItems` | Allow | Allow | A reserved copy that staff mark damaged at its return is still set aside for the patron who reserved it, and staff see both facts in one panel. With the preference off, Koha ignores a damaged copy for reservations, and the reservation stays pending without a word to staff. | Brief 044 |
| `itemBarcodeInputFilter` | Empty | Empty | A return with "Damaged" ticked first finds the copy by its barcode exactly as typed, while Koha's return applies this filter. With a filter, the two could find different copies, or none. | Brief 044 |
| `ReservesMaxPickUpDelay` | 3 | 7 | The days that a book ready for pickup waits, for a patron type without its own pickup days. | Brief 023 |
| `ExpireReservesMaxPickUpDelay` | Allow | Don't allow | Koha's nightly job cancels a reservation that is not collected in time. | Brief 023 |
| `ExpireReservesAutoFill` | Do | Don't | When the nightly job cancels such a reservation, Koha sets the book aside for the next patron in the queue. | Brief 023 |
| `ExpireReservesMaxPickUpDelayCharge` | 0 | 0 | A patron who does not collect a book is not charged. | Brief 023 |
| `maxreserves` | Not lower than the highest reservation limit of a patron type | 50 | Otherwise Koha refuses a reservation that Minioasis allows. | Brief 023 |
| `CataloguingLog`, `IssueLog`, and `ReturnLog` | Log | Log | Koha writes a row of its log for each change of a title or copy, each loan, and each return. The page "History" shows these rows. | Brief 034 |
| `RenewalLog` | Log | Don't log | Koha writes a row of its log for each renewal, which the page "History" shows. | Brief 034 |

## Set in Koha: circulation and fine rules

All rows are in Administration, Circulation and fine rules (`/cgi-bin/koha/admin/smart-rules.pl`). The page holds rules at three levels: for all patron categories (the default rule), for one patron category, and for one library or item type. Minioasis sets the rule of each patron category when staff save a patron type (the section "Set by Minioasis"). Every field that no row below names may stay blank. In short, the maintainer sets only the refund policy at the bottom of the page and deletes any rule for a single library.

| What | Value | Why | Needed by |
| --- | --- | --- | --- |
| The default rule (library "All", patron category "All", item type "All") | Optional. Every field may stay blank, apart from the rows below. Koha's web installer asks for a first rule; it must be for library "All", patron category "All", and item type "All". | Koha uses the default rule only for what a patron type's own rule lacks. A type that staff saved in Minioasis has its own book limit, loan period, renewals, fine, reservation limit, pickup days, fine cap, and price limit. A type that was never saved shows "Not set" in Minioasis, and its patrons can borrow and reserve only as far as the default rule allows; with a blank default rule they cannot. Staff therefore save every patron type once. | Briefs 004, 023, 051 |
| In the default rule: fine grace period, hard due date, and "No renewal before" | Blank, or the maintainer's choice | Minioasis does not set them, so the default rule's values apply to every patron type. Blank means no grace period, no hard due date, and no earliest renewal day. | Brief 004 |
| In the default rule: "Holds per record (count)" and "Holds allowed (daily)" | Blank, or for the daily limit, not lower than the highest reservation limit of a patron type | Koha's source (`C4/Reserves.pm`, `v26.11.00`) treats a blank "Holds per record (count)" as 1, which is what Minioasis expects, and a blank daily limit as no limit. A daily limit lower than a type's reservation limit would refuse a reservation that Minioasis allows. | Brief 023 |
| In the default rule: "Overdue fines cap (amount)" | Blank | Each patron type with a deposit has its own cap, which Minioasis sets (brief 051). A cap in the default rule would apply to a type without a deposit. | Briefs 037, 051 |
| In the default rule: "Cap fine at replacement price" | Not ticked. Leave it as Koha installs it. | The maintainer decided on 2026-12-21 that a late book's fine stops at the patron type's fine cap (brief 051), whatever the book costs. For example, with a deposit of 60.00 and a book limit of 3, the fine of a book that costs 10.00 stops at 20.00, not at 10.00. Once the amended brief 051 is transferred, Minioasis sets this box for every type that staff save: on for a type without a deposit, off for every other type (the section "Set by Minioasis"). The default rule then matters only for a type that was never saved in Minioasis. Until that transfer, the default rule decides for every type, and with the box not ticked a type without a deposit has no limit on its fines. | Briefs 031, 037, 051 |
| "Total current checkouts allowed" and "Maximum total holds allowed (count)", in the default policy and in the policy of each patron category | Empty | Otherwise Koha refuses a loan or a reservation at that number, whatever the type's limit in Minioasis is. Minioasis can neither set nor show them. | Briefs 004, 023 |
| A rule for a single library, or for a single item type | None, at any level | Koha prefers a rule that names the library to every rule for all libraries, so such a rule would override the rules that Minioasis sets for every patron type without showing in Minioasis. A rule for one item type would do the same, and it stops the book limit from being a total. | Brief 004 |
| "Default lost item fee refund on return policy" | "Refund lost item charge (only if unpaid)" | When staff mark a lost book found, Koha removes what the patron still owes for it and keeps any money already paid. Koha's default, "Refund lost item charge", would turn money already paid into credit, which stops staff from taking payments in Minioasis (brief 022, step 13). | Brief 039 |

## Set in Koha: patrons and patron categories

| What | Value | Why | Needed by |
| --- | --- | --- | --- |
| The service account (Patrons) | One patron that only Minioasis uses, with the permission "superlibrarian" | Every call to Koha runs with this account's permissions, and a superlibrarian has every permission that a feature needs. | Every feature |
| The service account's API key (the patron's page, More, Manage API keys) | One active key. Its client ID and secret are the values of `MINIOASIS_KOHA_CLIENT_ID` and `MINIOASIS_KOHA_CLIENT_SECRET`. | They are the credentials of the client credentials grant. They are secrets and are never written in the repository. | Every feature |
| Every patron who is not a library patron, such as the service account and the administrator patron of the web installer (Administration, Patron categories) | A patron category of the type "Staff", and a card number that is not only digits, such as `ADMIN` | Minioasis leaves categories of the type "Staff" out of the patron types, and their patrons out of every patron search, so staff never see these accounts. The present patrons keep card numbers of 1 to 4 digits when they are imported, and Koha refuses a second patron with the same card number. | Briefs 003, 006, 047 |
| Patron categories for library patrons | None created in Koha. Staff create every patron type in Minioasis. | A category made in Koha lacks the rules and the deposit that Minioasis sets. A category that comes from the import of the present patrons must follow the rows of the section "Set by Minioasis". | Briefs 004, 028, 030 |
| The present patrons, imported before production use | Each card number a plain number without leading zeros. Each IC in the attribute `IC`, in upper case, without spaces or hyphens. | Koha continues the card numbers from the highest number that it holds, and Minioasis recognizes a returning patron only by an IC in this form. | Brief 003 |

## Set in Koha: patron attribute types

All rows are in Administration, Patron attribute types.

| Code | Value | Why | Needed by |
| --- | --- | --- | --- |
| `IC` | "Unique identifier" ticked, "Repeatable" not ticked | It holds the patron's IC. "Unique identifier" makes Koha refuse a second patron with the same IC, which is the only protection against adding a patron twice. | Brief 003 |
| `NEXT_TYPE` | Not repeatable, not unique, not mandatory | It holds the patron type booked at a renewal and the day on which it starts. | Brief 029 |
| `TERMINATED` | Not repeatable, not unique, not mandatory | It marks a terminated patron, with the date and the reason. | Brief 030 |
| `DEFERRED` | Repeatable, not unique, not mandatory | It holds the number of each deferred charge. | Brief 030 |
| Any other code | Not mandatory | Minioasis sends only the IC when it adds a patron, and Koha refuses a new patron who lacks a mandatory attribute. | Brief 003 |

## Set in Koha: library, debit type, and item types

| What | Value | Why | Needed by |
| --- | --- | --- | --- |
| The library (Administration, Libraries) | The library that `MINIOASIS_KOHA_LIBRARY_ID` names. It is the service account's library, and its "Pickup location" is "Yes". | Every new patron and copy belongs to it, and every payment is recorded at it. Koha lists only the patron categories that this library may use. Reservations are picked up there, and Koha refuses a pickup library that is not a pickup location. | Briefs 003, 013, 022, 023 |
| Debit type `UPGRADE` (Administration, Debit types) | Code `UPGRADE`, description "Membership upgrade fee" | Minioasis charges an upgrade with it. A renewal uses Koha's built-in debit type `ACCOUNT_RENEW`. | Brief 029 |
| Item types (Administration, Item types) | One item type for each material type, such as Book and Magazine. The maintainer adds a new one when the library needs it. | Staff choose a title's material type from this list. With none, staff cannot add a title. Koha's REST API can only read item types, so Minioasis cannot add or rename one (the maintainer's decision of 2026-12-13). | Brief 013 |

## Set in Koha: Koha to MARC mapping

All rows are in Administration, Koha to MARC mapping, for the default framework.

| Mapping | Value | Why | Needed by |
| --- | --- | --- | --- |
| `biblioitems.collectiontitle` | Mapped to `690 $a`. Koha does not map it by default. | Titles hold their tags in `690 $a`. With the mapping, Koha copies the tags into `collection_title`, where Minioasis can find the titles that use a tag. Without it, a search by tag finds nothing, and a tag in use can be removed. | Briefs 032, 033 |
| `biblioitems.collectionvolume` | Mapped to `041 $a`. Koha does not map it by default. | Titles hold their languages in `041 $a`. With the mapping, Koha copies a title's language codes into `collection_volume`, joined with `" \| "`, each time the title is saved, where Minioasis can find the titles in a language. Without it, a search by language finds nothing. A title saved before the mapping is found only after it is saved again. | Brief 050 |
| Koha's own mappings | Unchanged: `245 $a` to `biblio.title`, `100 $a` to `biblio.author`, `020 $a` to `biblioitems.isbn`, `022 $a` to `biblioitems.issn`, `264 $b` to `biblioitems.publishercode`, `490 $a` to `biblio.seriestitle`, and `942 $c` to `biblioitems.itemtype` | Minioasis finds titles by the title, author, ISBN, ISSN, publisher, series, and material type that Koha copies from these places into its columns. Without a mapping, a search by that field finds nothing. | Briefs 010, 025, 032, 048 |

## Set in Koha: the calendar

| What | Value | Why | Needed by |
| --- | --- | --- | --- |
| The library's closed days (Tools, Calendar) | The weekly closing days and every holiday | Koha moves a due date only off the days that the calendar marks closed. Minioasis cannot change the calendar (`limitation.md`). | Briefs 007, 021 |
| Loans already due on a new holiday (Tools, Batch extend due dates) | After adding a holiday, the maintainer moves every loan due from its first to its last day to the first open day after it: "Due date from" and "Due date to" are the holiday's first and last day, and "Hard due date" is the first open day after it. | The maintainer decided that a due date never falls on a holiday, also for a book lent before the holiday was added. Koha does not move an existing due date when the calendar changes, and Minioasis cannot change a due date without a renewal. | Briefs 007, 021 |

## Set in Koha: Koha's server

| What | Value | Why | Needed by |
| --- | --- | --- | --- |
| Koha's time zone | The time zone that `MINIOASIS_TIME_ZONE` names | Koha decides that a patron has expired by its own date, and Minioasis by the date in `MINIOASIS_TIME_ZONE`. With two different zones, the two disagree for some hours each day. | Brief 028 |
| Koha's nightly job `fines.pl` | Runs every day at 00:05, in the time zone that `MINIOASIS_TIME_ZONE` names. The maintainer removes the line `koha-foreach --chdir --enabled /usr/share/koha/bin/cronjobs/fines.pl` from `/etc/cron.daily/koha-common`, where Koha's Debian package runs it in the early morning, and runs the same command at 00:05 from a file in `/etc/cron.d`. | The maintainer decided on 2026-12-15 that Koha updates every late book's fine each night, so that "Owes" includes the fines of books still at home for the whole day, and a patron is suspended on them (brief 030). | Brief 037 |
| Koha's nightly job `cancel_expired_holds.pl` | Runs every day. The daily cron of Koha's Debian package runs it. | Without it, a reservation ready for pickup is never cancelled. Whether the test Koha's server runs it is not known. | Brief 023 |

## Set by Minioasis: do not change in Koha

Minioasis writes these values into Koha when staff save a patron type or a catalogue list. The maintainer does not set them in Koha, except once for a patron category that comes from the import of the present patrons, where a row says so. They are listed so that the maintainer recognizes them in Koha's screens and leaves them alone.

| What, and where it shows in Koha | What Minioasis writes | Why it must not change in Koha | Needed by |
| --- | --- | --- | --- |
| The rule of each patron category (Administration, Circulation and fine rules, library "All", item type "All") | The type's book limit, loan period, number of renewals, renewal period, fine per day, reservation limit, pickup days, fine cap, and "Cap fine at replacement price". The fine cap is the deposit divided by the book limit. A type without a deposit has no fine cap, and its "Cap fine at replacement price" is ticked, so its fines stop at the book's price. For every other type the box is not ticked. | Staff set these values on the patron types page, and Minioasis checks them there. A value changed in Koha skips those checks, and a fine cap or price limit changed in Koha no longer matches the deposit. | Briefs 004, 023, 051 |
| The fine per day of each patron type | Set once, when staff add the type | Koha charges the rate that applies on the day of the return, so a change would alter the fine of every book on loan. Minioasis therefore locks it. | Brief 028 |
| The checkout charge limit of each patron category (Administration, Patron categories) | The type's deposit, a whole amount. An empty limit is a deposit of 0, so any debt suspends the patron. | Minioasis reads it as the deposit. Koha refuses a loan when the patron owes more than it, which agrees with Minioasis. An imported category needs it set once, by the maintainer. | Brief 030 |
| The enrolment period of each patron category | 1 month or 12 months | Minioasis offers only a month of 30 days and a year of 365 days. It shows a type with another length as "Not usable". An imported category needs one of the two. | Brief 028 |
| Vendors of the types `Publisher`, `Source`, `Series`, and `Tag` (Acquisitions, Vendors) | Staff keep them on the page "Catalogue lists". | Minioasis keeps these four lists as Koha vendors, and titles and copies hold a vendor's number. A vendor of another type never appears in Minioasis. | Briefs 026, 032, 033 |

## The maintainer's choice

Minioasis works with any value of these settings.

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

After brief 028 is transferred, the maintainer may delete the values of the authorised value category `Bsort1`, because Minioasis no longer reads them. After brief 050 is transferred, the same holds for the authorised value category `LANG`.

## The test Koha only

The test Koha checks (`docs/running.md`) need these records. Do not delete them.

| Record | Value | Why |
| --- | --- | --- |
| The library and the item type `TEST` | As they are | The checks add copies of this item type at this library. |
| A default circulation rule (library "All", patron category "All", item type "All") | Any values | The check of brief 004 (`PatronTypeTestKohaChecks`) expects a rule entry for all patron categories. |
| No rule for the library `TEST` | Delete the rule that the test Koha holds for it | It overrides the rules of every patron type, including the fine cap. |
| The service account's category `TEST` | Category type "Staff" | Checks confirm that a "Staff" category is left out of the patron types. |
| Patron type `FREE` | Enrolment fee 0, 12 months, no checkout charge limit | Checks add their patrons to it. |
| Patron type `SPIKE` | Enrolment fee 30, 12 months, category type "Adult". Rules for all libraries and all item types: current checkouts allowed 3, loan period 21 days, renewals allowed 2, renewal period 14, fine amount 0.5, fine charging interval 1, holds allowed (total) 5, and holds pickup period 3. | The checks of brief 004 change its rules and set them back to these values, because Koha's REST API cannot delete a category that a check would create. Other checks use it as a yearly type with a fee and a fine. |
| Patron types `RESCHECK`, `MONTHCHECK`, and `DEPCHECK` | Created by the checks of briefs 023, 029, and 030 when they are missing | They are a type that allows one reservation, a type of 1 month, and a type with a deposit. |
