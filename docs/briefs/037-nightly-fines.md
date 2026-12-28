- **Access:** Level 1
- **Last Updated:** 2026-12-28

# 037 — Nightly fines from Koha

- **Status:** built
- **Size:** normal. It changes what staff see as owed and which copies count as lost, so it is not small. It is not risky, because Minioasis writes nothing new to Koha: Koha's own nightly job writes the fines.
- **Changes data in Koha:** no new kind of write. `payFines` now names the charges that it pays, so that it never pays the fine of a book still at home (rule 5).
- **Changed on 2026-12-28:** the fine counts closed days too, and the nightly job updates it on a closed day too (decision 1; `koha-config.md`). Nothing is built for this change: tundx sets the two Koha settings.
- **Changed on 2026-12-27:** brief 030 no longer lets staff defer a charge, so steps 1, 3, and 4 no longer mention deferred charges. This change is built (2026-12-27) with brief 030's change of the same date.
- **Related:** brief 022 (fines and payments), brief 030 (suspension on what the patron owes), brief 031 (a late copy that counts as lost), brief 036 (rejected by this brief).

## 1. Goal

Koha updates the fine of every late book once a night, a few minutes after midnight, so that "Owes" is correct for the whole day and includes the fines of books still at home. Minioasis stops calculating fines itself and shows Koha's amounts. A patron is then suspended as soon as "Owes" reaches the deposit (brief 030, rule 2, unchanged), whether the late books are back or not.

## 2. What staff do and see

1. **"Owes"** on the patron's page and on the Fines tab includes the fine so far of each late book still at home. A book due yesterday shows its first day's fine from 00:05 today. On the Fines tab, "Owes" adds "of which for books not yet returned: {amount}" when that amount is above 0.
2. **The table "Charges"** of the Fines tab (brief 022, step 8) shows the fine of a book still at home as the charge "Overdue fine (book not returned)", with its amount so far. When the book is returned, Koha fixes the amount, and the charge shows "Overdue fine" as before.
3. **Paying** (brief 022, steps 3 and 4) takes every charge that is owed except the fines of books still at home, which are paid after the return (decision 6). The button shows that amount, "Pay {payable}", and is shown only when it is above 0. The dialog says "Record a payment of {payable} from {first name} {last name}? This pays every charge below that is owed, except the fines of books not yet returned." When the patron owes only fines of books still at home, the tab shows "Fines of books not yet returned are paid after the return." in place of the button. On the Check out tab, the amount of brief 030, step 7, counts only the charges that can be paid now, which is the amount `payable`.
4. **Waiving.** A charge "Overdue fine (book not returned)" has no "Waive" button. It can be waived once the book is returned (tundx, 2026-12-15, decision card). A book that never comes back therefore never has its fine waived. The Date column of such a charge shows when the nightly job last raised it.
5. **The table "Late books not yet returned"** of brief 022, step 10, and its line "These amounts are estimates…" are removed, because "Charges" now lists those fines.
6. **Books on loan, and the copies of a title.** A late book keeps its red row and "Overdue" (brief 024). It shows "Lost" (brief 031, step 5) when Koha's fine so far for that loan has reached the copy's price.
7. **When Koha cannot be reached,** each page fails as it does today.

## 3. The API and the rules

No route is added. `contracts/minioasis.openapi.json` changes as follows, in the first commit of the build, because the change breaks the frontend's type check until the frontend follows it (brief 015, decision 6):

- `PatronFines` loses `lateBooks` and `lateBooksEstimate`, and the schema `LateBook` is removed. `PatronFines` gains `payable`: the amount owed of every charge that is not still on loan (rule 2), which is the amount that "Pay" takes.
- `Charge` gains `stillOnLoan`, a boolean: true when Koha's status of the debit is `UNRETURNED` and its `checkout_id` is not null.
- `payFines` compares the amount sent with `payable`, not with the whole amount owed. Its 409 `fines.nothing_owed` now means that `payable` is 0, with the detail "This patron has nothing to pay now. Fines of books not yet returned are paid after the return." Its 409 `fines.amount_changed` gets the detail "The amount to pay is now {payable}. Check the charges and pay again."
- `waiveCharge` gains the 409 code `fines.book_not_returned`, with the title "Book not returned" and the detail "This fine is still growing, because the book has not been returned. Waive it after the return."

**Koha operations,** all reads, added to those of briefs 022, 030, and 031: `GET /patrons/{id}/account/debits` with `q={"type":"OVERDUE","status":"UNRETURNED"}` and `_per_page=-1` (the key is `type`; `debit_type` answers 500 on the test Koha), for `listPatronLoans`, and for `getTitle` once for each patron who has a copy of the title on loan. The reads of fine rules, `FinesIncludeGracePeriod`, and `closed_dates` that only the fine calculation used are removed. No patron data is logged.

**Rules the backend enforces:**

1. Minioasis calculates no fine. The code of brief 022, rule 7, and brief 031, rule 6, is removed.
2. `Charge.stillOnLoan` is true exactly when Koha's `status` of the debit is `UNRETURNED` and its `checkout_id` is not null. An `OVERDUE` debit without a loan, such as one added by hand or by the data migration, is not still on loan and can be waived.
3. `waiveCharge` refuses a debit that is still on loan (rule 2) with `fines.book_not_returned`, before it writes to Koha, after the checks of brief 022, rule 2.
4. A copy on loan **counts as lost** when its price is above 0 and the `amount` (not the amount outstanding, which a payment lowers) of Koha's `UNRETURNED` overdue debit whose `checkout_id` is that loan's is equal to or above the price. This replaces brief 031, rule 5. Otherwise it does not count as lost. Nothing is written to Koha.
5. `payFines` reads the patron's owed debits through `GET /patrons/{id}/account/debits` immediately before the write, keeps those that are not still on loan (rule 2), and compares their total with the amount sent, in cents. It then sends one `POST .../account/credits` with `credit_type` `PAYMENT`, `amount`, `library_id`, and `account_lines_ids` listing exactly those debits, so that Koha applies the payment to them only. This replaces brief 022, rule 4. When a book is returned after staff opened the Fines tab, the total changes, and `payFines` answers `fines.amount_changed` and writes nothing.

## 4. Decisions

1. **Koha's nightly job `fines.pl` runs every day at 00:05** (tundx, 2026-12-15, in the thread "Add library holidays"), in place of brief 022's choice of 2026-12-11 that Koha charges a fine only at the return. Reason: one calculation, in Koha, cannot disagree with another, and "Owes" then counts every late book. The job runs at 00:05 so that the day's fine is in place before the library opens. Evidence (Koha's source at `v26.11.00`): `misc/cronjobs/fines.pl` calls `UpdateFine` with the fine up to the time it runs, which creates or raises one `OVERDUE` debit with status `UNRETURNED` for each late loan. The fine counts closed days too, because `finesCalendar` ignores the calendar, and the job also updates the fine on a closed day, because `ChargeFinesOnClosedDays` is "Charge" (tundx, 2026-12-20 and 2026-12-28; `koha-config.md`). At the return, `C4/Circulation.pm`, `_FixOverduesOnReturn`, sets the status to `RETURNED`.
2. **The setting in Koha** (`koha-config.md`): the maintainer removes the line `koha-foreach --chdir --enabled /usr/share/koha/bin/cronjobs/fines.pl` from `/etc/cron.daily/koha-common`, where Koha's Debian package runs it in the early morning, and runs the same command at 00:05 from `/etc/cron.d`, in the time zone that `MINIOASIS_TIME_ZONE` names. Leaving the package's line in place would be harmless, because a second run on the same day changes no amount, but removing it keeps one schedule. A file in `/etc/cron.d` runs in the server's time zone, which must therefore be the one that `MINIOASIS_TIME_ZONE` names. `finesMode` stays "Calculate and charge" and `CalculateFinesOnReturn` stays on, so that a return after a night when the job did not run still charges the full fine. `RenewAccruingItemWhenPaid` must be off: with it on, Koha renews a late book as soon as a payment settles its growing fine (`Koha/Account/Line.pm`, `apply`), which brief 021, rule 4, forbids.
3. **A waiver before the return would not last.** When the job raises a fine, `Koha/Account/Line.pm`, `adjust`, adds the increase to the amount still owed, so a waived growing fine is owed again from the next night. Therefore waiving waits for the return (step 4).
4. **`MaxFine` stays empty, and the overdue fines cap of the default rule stays empty** (`koha-config.md`). With either set below a copy's price, Koha's fine would stop below the price, and the copy would never count as lost (rule 4).
5. **Brief 036 is rejected.** Its reason, fines of books still at home not counting towards the deposit, disappears when Koha writes those fines every night.
6. **Only final charges can be paid** (tundx, 2026-12-15, in the thread "Add library holidays"). Every charge is final except the fine of a book still at home (rule 2), which becomes final when the book is returned. Reason: the fine of a book still at home grows every night, so a payment would settle only part of it, and a paid fine that later falls would leave the patron with a credit. Consequence: a patron who is suspended because of the fines of books still at home must return the books before paying those fines.

**Test Koha checks** (`TS-013`). `FinesTestKohaChecks` and `LostCopyTestKohaChecks` lose their checks of the removed calculation. A new check creates a growing fine with `POST /patrons/{id}/account/debits`, type `OVERDUE`, and the `checkout_id` of a loan that it makes, and shows rules 2 to 4 against it: `stillOnLoan` is true, a waiver is refused, and the copy counts as lost when the amount reaches its price. The same check pays the patron with a second, ordinary debit owed and shows that the payment settles that debit and leaves the growing fine owed (rule 5). The test Koha cannot make a loan late (brief 031), so the nightly job itself is not seen there.

## Acceptance
