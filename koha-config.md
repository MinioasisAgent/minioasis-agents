- **Access:** Level 2
- **Last Updated:** 2027-01-02

# Koha configuration

Set everything below in the test Koha and in production Koha. Each line reads "setting → value", followed by the reason. "(default)" means that a new Koha already has this value, so check it but change nothing.

In production, change `AllFinesNeedOverride`, `noissuescharge`, `FineNoRenewals`, and `maxoutstanding` only when brief 030 is transferred. Minioasis must refuse a suspended patron before Koha stops doing so.

`.github/CODEOWNERS` lists this file, so a change to it is Level 2. A brief that needs a new Koha setting adds its line here in the brief's own pull request.

## 1. Koha's web installer

- MARC flavour → MARC 21. Minioasis writes every title as a MARC 21 record.
- Optional data → tick only "MARC 21 matching rules". The default authorised values may also be ticked. The sample patron categories would appear to staff as patron types, and the sample currency is USD.
- First circulation rule → library "All", patron category "All", item type "All". A rule for one library would override the rules of every patron type.
- Administrator patron → a patron category of the type "Staff", and a card number that is not only digits, such as `ADMIN`. Minioasis hides "Staff" patrons from staff, and imported patrons use card numbers of 1 to 4 digits.

## 2. System preferences

Search for each name at `/cgi-bin/koha/admin/preferences.pl`.

**Access and patrons**

- `RESTOAuth2ClientCredentials` → Enable. Minioasis signs in to Koha's API with this grant.
- `autoMemberNum` → Do. Minioasis sends no card number, so Koha must give one.
- `ExtendedPatronAttributes` → Enable (default). Patron attributes hold the patron's ID and Minioasis's marks.
- `RequirePaymentType` → Don't require (default). Minioasis records payments without a payment type.
- `FeeOnChangePatronCategory` → Don't charge. Minioasis charges an upgrade itself.
- `uppercasesurnames` → Don't (default). Koha's surname holds the whole English name, which Koha would otherwise turn into capital letters (brief 063).

**Debt**

- `AllFinesNeedOverride` → Don't require. Otherwise Koha asks for a confirmation for any debt, and Minioasis refuses such a loan.
- `noissuescharge`, `FineNoRenewals`, and `maxoutstanding` → empty. Minioasis alone decides when debt stops a patron.

**Due dates and fines**

- `useDaysMode` → "Use the calendar to push the due date to the next open day". A due date never falls on a closed day, and a loan is not lengthened by the closed days inside it.
- `finesMode` → Calculate and charge. Otherwise Koha charges no overdue fine.
- `CalculateFinesOnReturn` → Do (default). Koha adds the fine of the day of the return.
- `ManualRenewalPeriodBase` → "the current date". A renewal adds the patron type's renewal days to the day of the renewal, not to the old due date (brief 021, decision 7).
- `NoRenewalBeforePrecision` → "date". "No renewal before" then counts whole days; the default, "exact_time", counts from the time of day of the due date.
- `finesCalendar` → Ignore the calendar. Closed days cost a fine too (decided on 2026-12-20).
- `MaxFine` → empty (default). Minioasis caps the fine of each book through its patron type instead.
- `useDefaultReplacementCost` → Don't use (default). Minioasis knows only each copy's own price.
- `RenewAccruingItemWhenPaid` → Don't renew (default). Paying a late book's fine must not renew it.
- `NoRefundOnLostReturnedItemsAge` → empty (default). Otherwise a found book's unpaid charge stays owed.

**Reservations**

- `HoldsAutoFill` → Do. A reserved book is set aside at its return, and Minioasis tells staff for whom.
- `AllowHoldsOnDamagedItems` → Allow (default). A copy marked damaged at its return still fills a reservation.
- `itemBarcodeInputFilter` → empty (default). Minioasis and Koha must find the same copy from a barcode.
- `ExpireReservesMaxPickUpDelay` → Allow. Koha cancels a reservation that is not collected in time.
- `ExpireReservesAutoFill` → Do. The book then goes to the next patron in the queue.
- `ExpireReservesMaxPickUpDelayCharge` → 0 (default). A patron who does not collect a book pays nothing.
- `maxreserves` → at least the highest reservation limit of any patron type. The default is 50. A lower value refuses reservations that Minioasis allows.
- `RecordLocalUseOnReturn` → Don't record (default). "Set aside" on "Ready for pickup" uses a check-in of a copy that is not on loan, which would otherwise count as a use in the library.
- `UpdateItemLocationOnCheckin` → empty (default). Otherwise "Set aside" could move the copy to another shelf location.

**History**

- `CataloguingLog`, `IssueLog`, and `ReturnLog` → Log (default). The page "History" shows these logs.
- `RenewalLog` → Log. The page "History" shows renewals.

**Money records (brief 060)**

- `FinesLog` and `BorrowersLog` → Log. Koha's log then keeps a second copy of every money entry and of every change to a patron.
- Payments and charges → never void, cancel, or edit them in Koha, and never schedule `cleanup_database.pl` with `--fees` or `--logs`. The entries are the library's permanent record.
- A patron who has money entries → terminate them in Minioasis, and do not delete them in Koha. A deletion separates the entries from the patron.

## 3. Circulation and fine rules

Go to `/cgi-bin/koha/admin/smart-rules.pl`. Leave every field blank, apart from these:

- "Default lost item fee refund on return policy", at the bottom of the page → "Refund lost item charge (only if unpaid)". Koha's default turns money already paid into credit, which blocks payments in Minioasis.
- Every rule for a single library or a single item type → delete it. Such a rule overrides the rules that Minioasis sets for each patron type.

- "No renewal before" in the default rule (all libraries, all patron categories, all item types) → the number of days before the due date from which a book can be renewed, such as 3. It applies to every patron type whose own rule holds no "No renewal before" (brief 021, decision 7). Keep it no larger than the smallest renewal days of any patron type; otherwise a renewal made on its first day moves the due date earlier. A patron type whose rule was saved on this Koha page holds a blank "No renewal before" of its own and does not take this number: on the test Koha, `3BOOKS` and `5BOOKS` hold a blank value, and a `3BOOKS` book was renewed on the day of its check-out (2026-12-28). Type the same number in the rule of each such type. A type whose limits were saved only in Minioasis holds no value of its own.

Optional: a fine grace period and a hard due date in the default rule apply to every patron type.

## 4. Patrons

- The service account → create one patron that only Minioasis uses. Give it a patron category of the type "Staff", a card number that is not only digits, and the permission "superlibrarian" at `/cgi-bin/koha/members/member-flags.pl?member=<its number>`. Every call from Minioasis runs as this patron.
- Its API key → create one at `/cgi-bin/koha/members/apikeys.pl?patron_id=<its number>`. Put the client ID and secret in `MINIOASIS_KOHA_CLIENT_ID` and `MINIOASIS_KOHA_CLIENT_SECRET`. They are secrets, so never write them in the repository.
- Patron attribute types, at `/cgi-bin/koha/admin/patron-attr-types.pl` → create these four codes:
  - `IDNUMBER`: "Unique identifier" ticked, "Repeatable" not ticked. It holds the patron's ID, such as an identity card or passport number. Koha then refuses a second patron with the same ID. Every version of Minioasis before brief 054 keeps the ID in the type `IC` instead, with the same settings, so keep `IC` in a Koha until brief 054 runs against it.
  - `NEXT_TYPE`: not repeatable, not unique, not mandatory. It holds the patron type booked at a renewal.
  - `TERMINATED`: not repeatable, not unique, not mandatory. It marks a terminated patron.
  - `TERM_FEE`: not repeatable, not unique, not mandatory, no authorised value category. It holds the patron type and the fee that the patron last paid (brief 029, rule 11). Create it before the build of that rule runs: without it, Koha refuses every new patron.
- Every other patron attribute type → not mandatory. Minioasis sends only the ID when it adds a patron.
- The present patrons, when you import them → each card number a plain number without leading zeros, and each ID in the attribute `IDNUMBER`, in upper case, without spaces or hyphens. Koha continues card numbers from the highest one, and Minioasis finds a returning patron only by an ID in this form.

## 5. Library, debit type, item types, and MARC mapping

- The library, at `/cgi-bin/koha/admin/branches.pl` → the library that `MINIOASIS_KOHA_LIBRARY_ID` names, which is also the service account's library, with "Pickup location" set to "Yes". New patrons, copies, payments, and pickups all belong to it.
- Debit types, at `/cgi-bin/koha/admin/debit_types.pl` → add the code `UPGRADE` with the description "Membership upgrade fee". Minioasis charges an upgrade with it.
- Debit types for the deposit (brief 060), on the same page → add `DEPOSIT` "Deposit collected", `DEPOSIT_OUT` "Deposit handed back", `DONATION` "Donation from the deposit", and `DEPOSIT_KEPT` "Deposit kept". Create them before brief 060 runs against this Koha.
- Credit types for the deposit (brief 060), at `/cgi-bin/koha/admin/credit_types.pl` → add `FROM_DEPOSIT` "Taken from the deposit" and `DEPOSIT_OPENING` "Deposit held at opening", also before brief 060 runs.
- Types for corrections (brief 061) → add the debit types `PAYMENT_REVERSED` "Payment reversed" and `WAIVER_REVERSED` "Waiver reversed", and the credit types `OUT_REVERSED` "Hand-back reversed", `DONATION_REVERSED` "Donation reversed", and `KEPT_REVERSED` "Kept deposit reversed", on the same two pages. Create them before brief 061 runs against this Koha.
- Item types, at `/cgi-bin/koha/admin/itemtypes.pl` → one for each material type, such as Book and Magazine. Include the code `JOURNAL` with the description "Journal". Staff choose a title's material type from them, and Minioasis cannot add one.
- Koha to MARC mapping, at `/cgi-bin/koha/admin/koha2marclinks.pl`, default framework:
  - `biblioitems.collectiontitle` → `690 $a`. Without it, the search by tag finds nothing.
  - `biblioitems.collectionvolume` → `041 $a`. Without it, the search by language finds nothing. A title saved before the mapping is found after it is saved again.
  - Koha's own mappings of `245 $a`, `100 $a`, `020 $a`, `022 $a`, `264 $b`, `490 $a`, and `942 $c` → leave them unchanged (default). Minioasis searches titles through them.

## 6. Holidays

- The calendar, at `/cgi-bin/koha/tools/holidays.pl` → enter the weekly closing days and every holiday. Koha moves a due date off a closed day.
- After you add a holiday, go to `/cgi-bin/koha/tools/batch_extend_due_dates.pl` → "Due date from" and "Due date to" are the holiday's first and last day, and "Hard due date" is the first open day after it. Koha does not move the due dates of books already lent.

## 7. Koha's server

- Koha's time zone → the time zone that `MINIOASIS_TIME_ZONE` names. Otherwise Koha and Minioasis disagree for some hours each day on whether a membership has expired.
- The nightly job `fines.pl` → 00:05 each day, in that time zone. Remove the line `koha-foreach --chdir --enabled /usr/share/koha/bin/cronjobs/fines.pl` from `/etc/cron.daily/koha-common`, and run the same command at 00:05 from a file in `/etc/cron.d`. "Owes" then includes every whole day that a book is late.
- The nightly job `cancel_expired_holds.pl` → keep it in the daily cron, where Koha's Debian package runs it (default). Otherwise Koha never cancels an uncollected reservation.

## 8. Optional clean-up

- After brief 028 is transferred, delete the values of the authorised value category `Bsort1` at `/cgi-bin/koha/admin/authorised_values.pl`. After brief 050 is transferred, do the same for `LANG`. Minioasis no longer reads them.

## 9. The test Koha only

The test Koha checks (`docs/running.md`) need these records. Do not delete them.

- The library and the item type `TEST` → keep them. The checks add copies of this item type at this library.
- The service account's category `TEST` → keep it, of the type "Staff". A check confirms that a "Staff" category is not offered as a patron type.
- Patron type `FREE` → keep it, with enrolment fee 0, 12 months, and no checkout charge limit. The checks add their patrons to it.
- Patron type `SPIKE` → keep it, with enrolment fee 30, 12 months, and category type "Adult". Its rules for all libraries and all item types: current checkouts allowed 3, loan period 21 days, renewals allowed 2, renewal period 14, fine amount 0.5, fine charging interval 1, holds allowed (total) 5, and holds pickup period 3. The checks change these rules and set them back to these values.
- Patron types `RESCHECK`, `MONTHCHECK`, and `DEPCHECK` → keep them. The checks create them when they are missing.
- One circulation rule for library "All", patron category "All", and item type "All" → keep it, with any values but a blank "No renewal before". A check expects it. Other checks renew a book on the day of its check-out, so they fail when the test Koha holds a number there. The renewal checks set "No renewal before", the renewals allowed, and the renewal period in this rule for their run and put back what they found; `FREE` must hold none of these three in its own rule.
- The circulation rule for the library `TEST` → delete it. It overrides the rules of every patron type.
