- **Access:** Level 1
- **Last Updated:** 2026-12-15

# 037 — Nightly fines from Koha

- **Status:** approved
- **Size:** normal. It changes what staff see as owed and which copies count as lost, so it is not small. It is not risky, because Minioasis writes nothing new to Koha: Koha's own nightly job writes the fines.
- **Changes data in Koha:** no new kind of write. `payFines` now also settles the fines of books still at home (step 3).
- **Related:** brief 022 (fines and payments), brief 030 (suspension on what the patron owes), brief 031 (a late copy that counts as lost), brief 036 (rejected by this brief).

## 1. Goal

Koha updates the fine of every late book once a night, a few minutes after midnight, so that "Owes" is correct for the whole day and includes the fines of books still at home. Minioasis stops calculating fines itself and shows Koha's amounts. A patron is then suspended as soon as "Owes" reaches the deposit (brief 030, rule 2, unchanged), whether the late books are back or not.

## 2. What staff do and see

1. **"Owes"** on the patron's page and on the Fines tab includes the fine so far of each late book still at home. A book due yesterday shows its first day's fine from 00:05 today.
2. **The table "Charges"** of the Fines tab (brief 022, step 8) shows the fine of a book still at home as the charge "Overdue fine (book not returned)", with its amount so far. When the book is returned, Koha fixes the amount, and the charge shows "Overdue fine" as before.
3. **Paying** (brief 022, steps 3 and 4) takes the whole of "Owes", fines of books still at home included. From the next night, the new days' fines are owed again. This is the recommendation of 2026-12-15 on a decision card that tundx has not yet answered; accepting this brief decides it.
4. **Waiving.** A charge "Overdue fine (book not returned)" has no "Waive" button. It can be waived once the book is returned (tundx, 2026-12-15, decision card). A book that never comes back therefore never has its fine waived. "Defer" (brief 030, step 7) stays on such a charge, and a deferred growing fine stays deferred as it grows, until a payment settles it. The Date column of such a charge shows when the nightly job last raised it.
5. **The table "Late books not yet returned"** of brief 022, step 10, and its line "These amounts are estimates…" are removed, because "Charges" now lists those fines.
6. **Books on loan, and the copies of a title.** A late book keeps its red row and "Overdue" (brief 024). It shows "Lost" (brief 031, step 5) when Koha's fine so far for that loan has reached the copy's price.
7. **When Koha cannot be reached,** each page fails as it does today.

## 3. The API and the rules

No route is added. `contracts/minioasis.openapi.json` changes as follows, in the first commit of the build, because the change breaks the frontend's type check until the frontend follows it (brief 015, decision 6):

- `PatronFines` loses `lateBooks` and `lateBooksEstimate`, and the schema `LateBook` is removed.
- `Charge` gains `stillOnLoan`, a boolean: true when Koha's status of the debit is `UNRETURNED` and its `checkout_id` is not null.
- `waiveCharge` gains the 409 code `fines.book_not_returned`, with the title "Book not returned" and the detail "This fine is still growing, because the book has not been returned. Waive it after the return."

**Koha operations,** all reads, added to those of briefs 022, 030, and 031: `GET /patrons/{id}/account/debits` with `q={"type":"OVERDUE","status":"UNRETURNED"}` and `_per_page=-1` (the key is `type`; `debit_type` answers 500 on the test Koha), for `listPatronLoans`, and for `getTitle` once for each patron who has a copy of the title on loan. The reads of fine rules, `FinesIncludeGracePeriod`, and `closed_dates` that only the fine calculation used are removed. No patron data is logged.

**Rules the backend enforces:**

1. Minioasis calculates no fine. The code of brief 022, rule 7, and brief 031, rule 6, is removed.
2. `Charge.stillOnLoan` is true exactly when Koha's `status` of the debit is `UNRETURNED` and its `checkout_id` is not null. An `OVERDUE` debit without a loan, such as one added by hand or by the data migration, is not still on loan and can be waived.
3. `waiveCharge` refuses a debit that is still on loan (rule 2) with `fines.book_not_returned`, before it writes to Koha, after the checks of brief 022, rule 2.
4. A copy on loan **counts as lost** when its price is above 0 and the `amount` (not the amount outstanding, which a payment lowers) of Koha's `UNRETURNED` overdue debit whose `checkout_id` is that loan's is equal to or above the price. This replaces brief 031, rule 5. Otherwise it does not count as lost. Nothing is written to Koha.

## 4. Decisions

1. **Koha's nightly job `fines.pl` runs every day at 00:05** (tundx, 2026-12-15, in the thread "Add library holidays"), in place of brief 022's choice of 2026-12-11 that Koha charges a fine only at the return. Reason: one calculation, in Koha, cannot disagree with another, and "Owes" then counts every late book. The job runs at 00:05 so that the day's fine is in place before the library opens. Evidence (Koha's source at `v26.11.00`): `misc/cronjobs/fines.pl` calls `UpdateFine` with the fine up to the time it runs, which creates or raises one `OVERDUE` debit with status `UNRETURNED` for each late loan; it skips a day when the library is closed. At the return, `C4/Circulation.pm`, `_FixOverduesOnReturn`, sets the status to `RETURNED`.
2. **The setting in Koha** (`koha-config.md`): the maintainer removes the line `koha-foreach --chdir --enabled /usr/share/koha/bin/cronjobs/fines.pl` from `/etc/cron.daily/koha-common`, where Koha's Debian package runs it in the early morning, and runs the same command at 00:05 from `/etc/cron.d`, in the time zone that `MINIOASIS_TIME_ZONE` names. Leaving the package's line in place would be harmless, because a second run on the same day changes no amount, but removing it keeps one schedule. A file in `/etc/cron.d` runs in the server's time zone, which must therefore be the one that `MINIOASIS_TIME_ZONE` names. `finesMode` stays "Calculate and charge" and `CalculateFinesOnReturn` stays on, so that a return after a night when the job did not run still charges the full fine. `RenewAccruingItemWhenPaid` must be off: with it on, Koha renews a late book as soon as a payment settles its growing fine (`Koha/Account/Line.pm`, `apply`), which brief 021, rule 4, forbids.
3. **A waiver before the return would not last.** When the job raises a fine, `Koha/Account/Line.pm`, `adjust`, adds the increase to the amount still owed, so a waived growing fine is owed again from the next night. Therefore waiving waits for the return (step 4). When a paid growing fine later falls, for example after a past day is marked closed or a due date is extended, `adjust` creates an `OVERPAYMENT` credit, which brief 022 shows as unapplied credit; this is rare, and the maintainer settles it.
4. **`MaxFine` stays empty, and the overdue fines cap of the default rule stays empty** (`koha-config.md`). With either set below a copy's price, Koha's fine would stop below the price, and the copy would never count as lost (rule 4).
5. **Brief 036 is rejected.** Its reason, fines of books still at home not counting towards the deposit, disappears when Koha writes those fines every night.

**Test Koha checks** (`TS-013`). `FinesTestKohaChecks` and `LostCopyTestKohaChecks` lose their checks of the removed calculation. A new check creates a growing fine with `POST /patrons/{id}/account/debits`, type `OVERDUE`, and the `checkout_id` of a loan that it makes, and shows rules 2 to 4 against it: `stillOnLoan` is true, a waiver is refused, and the copy counts as lost when the amount reaches its price. The test Koha cannot make a loan late (brief 031), so the nightly job itself is not seen there.

## Acceptance
