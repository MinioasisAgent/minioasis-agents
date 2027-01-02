- **Access:** Level 1
- **Last Updated:** 2027-01-01

# 061 — The page "Money" and corrections

- **Status:** built
- **Size:** risky. "Correct" records money in Koha, and one of its forms makes two writes that can stop half-way. The page "Money" only reads.
- **Changes data in Koha:** yes
- **Related briefs:** 022 (the Fines tab), 034 (History, which reads the same log), and 060 (the deposit entries, whose terms this brief uses). The build edits in place the sentences of briefs 022 and 060 that this brief changes: the columns and kinds of both tables of the Fines tab; brief 022, rules 6 and 8 and part 5; and brief 060, rules 5, 6, and 7 and part 5, "A late write" and "Until it is paid or finished".
- **Changed during the build (2027-01-01):** rule 5 and part 5 ("A correction that Koha records after a termination") say what happens when the patron was terminated in the meantime. Without this exception, Finish would give a terminated patron a deposit again. "Deposits held" also lists a patron whose sum is below 0 (rule 8).

## 1. Goal

Staff see all money that the library received and handed back in any period, and the deposits that it holds on any date, so that they can compare the cash drawer with the records. Staff repair a wrong entry by adding an opposite entry with a reason; the wrong entry stays.

## 2. What staff do and see

**The page "Money"** (`/money`) is the last entry of the sidebar group "Circulation".

1. "From" and "To" are two dates, both today at first. A change loads the page again. A "From" after the "To" shows the refusal of part 3.
2. **The totals** of the period:
   - "Cash received", "Cash handed back", and "Cash in the drawer changed by", which is the first minus the second. Staff compare the last one with the drawer.
   - "Donated from deposits", "Deposits kept", and "Waived".
   - "Deposits held at the end of {To}".
3. **"Entries"** is a table, newest first: "When", "Entry", "Patron", "Amount", "Cash", and "Deposit". "Cash" and "Deposit" show how the entry changes each, such as "+50.00" or "−20.00", or "—". "Patron" is "{name} ({card number})" and links to the patron's page. A patron who was deleted in Koha is shown as "Deleted patron {number}".
4. **"Deposits held"** is a table of the patrons who hold a deposit at the end of "To", the largest first: "Patron", "Deposit held", and "Owes today". Below it stands: "A deposit counts from the moment it is recorded. If the patron still owes money, open the Fines tab to see whether the deposit was paid."
5. Both tables are paged (`FE-008`) and have column handles (`FE-009`). A failure to load shows as in brief 003, part 2, step 9, with "Try again".

**"Correct" on the Fines tab.**

6. Both tables gain the first column "No.", Koha's number of the entry. The button "Correct" stands in the last column of every entry that rule 1 allows. It is hidden whenever "Waive" is, with two exceptions: while the warning of brief 022, step 13 (credit not applied), shows, it stays on payments and waivers; while "Finish" is offered, it stays on entries that wait for their credit.
7. The dialog "Correct entry {No.}" shows one of these texts, the required field "Reason" (as for a waiver, brief 022, step 5), and the confirmation by typing "confirm":

| Entry | Text | Afterwards |
| --- | --- | --- |
| Payment | "Use this when the money was not received, or when you give it back. {name} will owe the amount again." with the field "Amount", which starts at the part not yet corrected | "Charges" shows "Payment reversed", which the patron owes |
| Waiver | "{name} will owe {amount} again." | "Charges" shows "Waiver reversed", which the patron owes |
| Deposit collected, not paid | "Use this when the deposit was recorded by mistake. {name} will no longer owe it." | The charge is settled, and the deposit held does not change |
| Deposit handed back | "Use this when the money was not handed back." | See rule 4 |
| Donation, Deposit kept | "Use this when the entry is wrong." | See rule 4 |

8. When it succeeds, the tab says "Entry {No.} corrected." and loads again. Refusals and failures show as in brief 022, steps 6 and 7. After a failure, every button that writes is hidden for one minute, as in brief 060, step 6.
9. **To give back money that the patron should not have paid,** staff correct the payment by that amount, hand over the cash, and waive the new charge "Payment reversed". The "Waive" dialog of that charge adds: "Do not waive it if the payment was for a deposit. Use Hand back or Terminate to give back a deposit."
10. **To undo a correction,** staff press "Pay" for a "Payment reversed" and take cash only for what the patron really owes, or "Waive" for a "Waiver reversed". After a corrected hand-back, they press "Hand back".

*Example.* Staff recorded a payment of 30.00 twice by mistake. They press "Correct" on the second payment and type "Recorded twice". The cash of that day falls by 30.00, and both payments stay in the list.

## 3. The API and the rules

The build's first commit makes these changes in `contracts/minioasis.openapi.json`, as in brief 060.

| Route | Operation | Body and answer |
| --- | --- | --- |
| `POST /api/v1/money/search` | `searchMoney` | `from`, `to` (dates), `page`, `pageSize`. 200: `totals` with the numbers `received`, `handedBack`, `cash`, `donated`, `kept`, `waived`, and `depositsHeld`; `total`; and `entries`, each with `at`, `kind`, `amount`, `cash` and `deposit` (signed numbers, 0 for "—"), and `patron` |
| `POST /api/v1/money/deposits/search` | `searchDepositsHeld` | `on` (a date), `page`, `pageSize`. 200: `total` and `deposits`, each with `patron`, `held`, and `owes` (`null` for a deleted patron) |
| `POST /api/v1/patrons/{id}/fines/charges/{chargeId}/correction` | `correctCharge` | `reason`. 204 |
| `POST /api/v1/patrons/{id}/fines/credits/{creditId}/correction` | `correctCredit` | `reason`, `amount`, and `correctable` as the screen showed it. 204 |

`patron` is an object with `id`, `cardNumber`, and `name`; the last two are `null` for a deleted patron. The `kind` of a money entry is that of `Charge` or `Credit`. `Charge` gains the required boolean `correctable`, and `Credit` the required number `correctable`, 0 when it cannot be corrected. `Charge.kind` gains `payment_reversed` and `waiver_reversed`; `Credit.kind` gains `hand_back_reversed` ("Hand-back reversed"), `donation_reversed` ("Donation reversed"), and `deposit_kept_reversed` ("Kept deposit reversed"). `Charge.note` and `Credit.reason` also hold the note of every correcting entry.

| Case | Status | Code | Title / detail |
| --- | --- | --- | --- |
| A bad date or body; an `amount` that is not above 0, has more than two decimals, is above `correctable`, or, for a waiver, differs from it; a `reason` outside 1 to 200 characters | 400 | `invalid_request` | As brief 022 |
| A bad page | 400 | `money.invalid_page` | As `history.invalid_page` |
| `from` after `to` | 400 | `money.invalid_date_range` | As `history.invalid_date_range` |
| No such charge of this patron | 404 | `fines.charge_not_found` | As brief 022 |
| No such credit of this patron | 404 | `fines.credit_not_found` | "Entry not found" / "This patron has no such payment or waiver." |
| Rule 1 does not allow the entry, or a charge was already corrected | 409 | `fines.not_correctable` | "Cannot be corrected" / "This entry cannot be corrected, or it was corrected already." |
| `correctable` differs from what Koha gives | 409 | `fines.correction_changed` | "Amount changed" / "{amount} of this entry can still be corrected. Check the entries." |

The checks run in this order: 400, 404, `fines.unapplied_credit` (only `correctCharge`), `deposits.unfinished` (both operations, except for a charge that waits for its credit), `deposits.unpaid` (only the two-write form of rule 4), `fines.not_correctable`, and `fines.correction_changed`. `patrons.terminated` applies to neither operation. A payment or waiver that is already wholly corrected answers `fines.correction_changed`.

**New types in Koha:**

| Code | Kind | Meaning | Cash | Deposit |
| --- | --- | --- | --- | --- |
| `PAYMENT_REVERSED` | Debit | A payment, or a part of it, was not received or was given back | − | None |
| `WAIVER_REVERSED` | Debit | A waiver was wrong | None | None |
| `OUT_REVERSED` | Credit | A hand-back did not happen | + | None |
| `DONATION_REVERSED` | Credit | A donation was wrong | None | None |
| `KEPT_REVERSED` | Credit | A kept deposit was wrong | None | None |

With brief 060: `PAYMENT` is cash +, `DEPOSIT_OUT` is cash −, `DEPOSIT` is deposit +, and `FROM_DEPOSIT` is deposit −. Every other type changes neither.

**Koha requests.** Read: `GET /action_logs`, `GET /patrons` with the embed `account_balance` for the patrons of one page, and the account reads of briefs 022 and 060. Write: `POST /patrons/{id}/account/debits` and `/credits`. No patron data and no reason is logged.

**Rules the backend enforces:**

1. **What can be corrected:** a `PAYMENT`, up to its amount minus its earlier corrections; a `WRITEOFF` that has no correction, as a whole; a `DEPOSIT` debit of which nothing is paid and that is not itself a correction; and a `DEPOSIT_OUT`, `DONATION`, or `DEPOSIT_KEPT` debit that either waits for its whole credit, or is settled, has no correction, and belongs to a patron who is not terminated. Nothing else.
2. **Every correcting entry has the note** "Corrects entry {No.}: {reason}". The backend finds earlier corrections by this beginning, only in the five new types and in `DEPOSIT` and `FROM_DEPOSIT`.
3. **One write** corrects a payment (`PAYMENT_REVERSED`), a waiver (`WAIVER_REVERSED`), an unpaid `DEPOSIT` (a `FROM_DEPOSIT` credit that names it, so that the deposit held stays the same), and a debit that waits for its credit (its reversing credit, `OUT_REVERSED`, `DONATION_REVERSED`, or `KEPT_REVERSED`, naming that debit).
4. **Two writes** correct a settled `DEPOSIT_OUT`, `DONATION`, or `DEPOSIT_KEPT`: a `DEPOSIT` debit of its amount, then its reversing credit, naming the new debit. Both carry the note. The deposit held rises by the amount.
5. **Unfinished** (brief 060, rule 6) also means that a `DEPOSIT` debit with the note of rule 2 is outstanding. `finishDeposit` then adds the credit of rule 4, with the same note. If the corrected entry already has its reversing credit, the debit was recorded twice, and `finishDeposit` settles it with a `FROM_DEPOSIT` credit instead. That debit does not count as unpaid. For a terminated patron, `finishDeposit` never adds the credit of rule 4: when the corrected entry has no reversing credit, it answers `deposits.cannot_finish` and writes nothing, because the credit would give the patron a deposit again and the termination would be recorded a second time.
6. `PAYMENT_REVERSED` and `WAIVER_REVERSED` are payable and can be waived. A correction sends the patron no Telegram notice.
7. **The page "Money" reads Koha's log:** the rows of module `FINES` and action `CREATE` for the new types, the six types of brief 060, `PAYMENT`, and `WRITEOFF`. The backend parses the row's text as Perl's `Data::Dumper` writes it, so that words inside a note are never read as a type or an amount: the keys come in any order, an amount is bare or quoted, and a note with a non-ASCII character is in double quotes with escapes such as `\x{6ca1}`. A row that it cannot read fails the page; it is never skipped.
8. **A day** is a day in the library's time zone. The deposits held on a date are the sum of every `DEPOSIT` minus every `FROM_DEPOSIT` from the first row to the end of that date, for each patron. "Deposits held" lists every patron whose sum is not 0, so that the list adds up to the total; a sum below 0 shows an entry that the maintainer must look at. Totals cover the whole period, not one page.
9. **The totals** are sums of the period. A reversal lowers the total of what it reverses, and a total can be below 0:

| Total | Adds | Subtracts |
| --- | --- | --- |
| `received` | `PAYMENT` | `PAYMENT_REVERSED` |
| `handedBack` | `DEPOSIT_OUT` | `OUT_REVERSED` |
| `cash` | `received` | `handedBack` |
| `donated` | `DONATION` | `DONATION_REVERSED` |
| `kept` | `DEPOSIT_KEPT` | `KEPT_REVERSED` |
| `waived` | `WRITEOFF` | `WAIVER_REVERSED` |

**Test Koha checks (`TS-013`):** each row of step 7 in its possible forms, with the deposit held, the balance, and the change in the totals of `searchMoney` after each; `finishDeposit` after the first write of rule 4; a patron with every kind of entry, for whom the log and the account give the same deposit held; and a reason with Chinese characters, both kinds of quotation mark, a backslash, `$`, and `@`. Each check brings the deposit held to 0 before it deletes its patron.

## 4. Decisions

1. **Corrections are opposite entries** (tundx, 2026-12-31). Nothing is changed or deleted. Consequence: a correction counts on the day it is made. The day of the mistake keeps its wrong total, and the correcting day shows the opposite amount.
2. **"Correct" stands on the patron's Fines tab, not on "Money".** Reason: Koha's log does not hold the entry's number, and the amounts that decide whether a correction is right are on that tab. "Money" links there.
3. **A payment can be corrected in part; everything else only as a whole.** Reason: one payment covers several charges, and staff may have to give back the money for only one of them.
4. **"Money" is not split into fees and fines.** Reason: Koha's REST API does not say which charges a payment settled. The page lists no fees and fines for the same reason that it can total cash: it shows money that moved, and a charge is not yet money. Charges stay on each patron's Fines tab.
5. **An unpaid deposit counts as held on "Money", but not on the Fines tab.** Reason: the log does not show when a charge is paid. Almost always, both happen within a second. Step 4 tells staff how to check.
6. **Totals are calculated when the page opens.** Minioasis stores nothing. On the test Koha, 4,307 log rows took 2.7 seconds to read (2027-01-01). Only the types of rule 7 are read, so nightly fines do not slow the page. This departs from `EX-014`: the totals and the order of "Deposits held" need every row, and Koha cannot add them up.
7. **The migration records opening deposits only after the script that moves the old history,** because that script deletes every row of module `FINES` from Koha's log. Otherwise "Money" would show no opening deposits. Money of the old system is not in the log, so "Money" starts at the opening.

**Evidence** (test Koha, 2027-01-01, one patron made for this and deleted afterwards; the five new types do not exist there yet, so existing types stood in for them). `FROM_DEPOSIT` naming a second, unpaid `DEPOSIT` left the deposit held at 50 and the balance at 0. A credit of another type settled a second `DEPOSIT_OUT` and left the deposit held at 30. Rule 4 raised it from 30 to 50. A debit made the patron owe a reversed payment again. The log filtered by type and date, and kept the note. After the maintainer created the five types on the same day, a second patron confirmed each form of rules 3 and 4 with them: the API accepted every type, the deposit held and the balance were right after each step, and the log held every entry with its note.

**Not included:** correcting a fee or a fine (Waive does that), an opening deposit, an entry of an unknown type, or a correction; correcting a settled deposit entry of a terminated patron, because Finish would then record the same termination again (if that patron rejoins, it can be corrected); money that is not linked to a patron; counting the drawer; and export or printing.

## 5. Failure and retry

- **A correction with one write:** it is recorded or not. If the answer is lost, the tab shows after the minute what Koha holds. A repeat is refused by `fines.correction_changed` or `fines.not_correctable`.
- **Rule 4 stops after its first write:** the tab shows "Finish", which adds the missing credit (rule 5). Pay, Waive, and every other deposit button are hidden until then.
- **A payment or waiver recorded twice, when the patron owed nothing else:** Koha keeps the second one as unapplied credit, and no request of its API can apply it. "Correct" makes the balance and the cash right, but the warning of brief 022, step 13, stays until the maintainer applies the credit to the new charge in Koha. Before this brief, the maintainer had to repair the entry itself.
- **A late write** (brief 060, part 5) of a deposit entry is now repaired with "Correct": a second unpaid deposit, a second hand-back, or a second donation or kept deposit. `deposits.cannot_finish` changes its detail to "The unfinished deposit entries are more than the deposit held. Press Correct on the entry that was recorded twice. If it has no Correct button, tell the maintainer." Staff correct the entry that waits, or either of two settled entries, and then press Finish if it still shows.
- **A correction itself recorded twice,** because Koha needed more than a minute: for a payment, a waiver, or a hand-back whose deposit is still held, step 10 undoes it. Otherwise, and when Koha recorded a `FROM_DEPOSIT` credit twice, the maintainer adds the opposite entry in Koha. The maintainer never voids an entry, because "Money" does not see that.
- **A correction that Koha records after a termination:** Koha records the first write of rule 4 more than a minute late, and staff have terminated the patron meanwhile. Finish answers `deposits.cannot_finish`, and no entry has the button "Correct". The maintainer adds a `FROM_DEPOSIT` credit of the same amount in Koha and applies it to the waiting `DEPOSIT` debit. The entry that staff wanted to correct then stays uncorrected, also when the patron rejoins.

**Order of deployment:** the five types must exist in a Koha, and `koha-config.md` must name them, before this brief runs against it. They must exist in the test Koha before the build's checks. `koha-config.md` changes in its own pull request, because it needs the approving review of `GoldBeluga`.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
