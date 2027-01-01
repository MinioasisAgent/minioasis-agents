- **Access:** Level 1
- **Last Updated:** 2027-01-01

# 060 — Record every deposit movement

- **Status:** built
- **Size:** risky. The feature records money in Koha, and most actions make several writes that can stop half-way.
- **Changes data in Koha:** yes
- **Related briefs:** 003 (add patron), 022 and 037 (the Fines tab), 029 (upgrade and renewal), 030 (deposit and termination), and 038 (the bot's notices). This brief replaces brief 030, decision 2, the last sentence of its decision 9, and the last sentence of its rule 9. The build edits the affected sentences of these briefs in place.

- **Changed during the build (2026-12-31):** the check showed that Koha can record an entry after the backend stopped waiting for it. Therefore the buttons of the Fines tab also stay hidden, and the three membership buttons stay disabled, for one minute after an action that stopped half-way (part 2, step 6), and `finishDeposit` gains the refusal `deposits.cannot_finish` (part 3; part 5, "A late write").
- **Changed on 2027-01-01:** brief 061 adds corrections (part 3, `deposits.cannot_finish` and rules 5, 6, and 7; part 5, "Until it is paid or finished" and "A late write").

## 1. Goal

Every deposit that the library collects, hands back, keeps, or receives as a donation has its own permanent entry in the patron's account in Koha, so that the ledger of patron money is complete. A fine paid from the deposit no longer looks like cash.

A later brief adds the page "Money", with totals and deposits held across all patrons, and the button "Correct".

## 2. What staff do and see

"The deposit held" is what the ledger holds for one patron (rule 1). "The deposit due" is the deposit of the patron's type, or of the booked type when one is booked (brief 029, rule 8).

1. **Add patron, upgrade, renew, and rejoin** record the deposit money that staff collect or hand back. The difference is the deposit of the chosen type minus the deposit held. The dialogs keep the texts of brief 030, steps 2, 3, and 9. When the difference of an upgrade is below 0, its dialog also shows "Hand back {difference} of the deposit."
2. **The Fines tab** shows the line "Deposit held: {held}" below "Owes".
   - When the patron is not terminated and the deposit held differs from the deposit due, the line adds "The deposit due is {due}." and the button "Collect {due − held}" or "Hand back {held − due}". The button asks "Record {amount} of deposit collected from {name}?" or "Record {amount} of deposit handed back to {name}?", with "Record" and "Cancel".
   - When a deposit movement stopped half-way (rule 6), a yellow warning says "A deposit movement was not finished. Press Finish before you take payment or hand back money." with the button "Finish". Collect, Hand back, Pay, and Waive are hidden until it is finished.
   - While a deposit charge is unpaid, Collect and Hand back are hidden, and Pay takes the deposit too.
   - While the warning of brief 022, step 13, shows (credit that Koha has not applied), Finish, Collect, and Hand back are hidden as Pay and Waive are.
3. **"Charges"** shows the new kinds "Deposit collected", "Deposit handed back", "Donation", and "Deposit kept". They have no "Waive" button. It gains the column "Note": the calculation of an upgrade fee, such as "185 days left: 76.03 − 50.68", the broken rule of a kept deposit, and "—" otherwise.
4. **"Payments and waivers"** shows the new kinds "Taken from the deposit" and "Deposit held at opening".
5. **Terminate** uses the deposit held in place of the type's deposit in every amount and limit of brief 030, step 8. For "Rules broken", the dialog says "The library keeps the deposit of {held}. The fines stay owed." "Deposit donated" is not offered when the patron owes at least the deposit held. While the patron has an unpaid deposit charge, the dialog says "Take payment of the deposit on the Fines tab first." and the button is disabled.
6. **Refusals and failures** show as in briefs 022, 029, and 030, with the texts of parts 3 and 5. After a failure of Collect, Hand back, or Finish, all buttons of the tab that write are hidden for one minute, as brief 022, step 7, says. The same holds after an upgrade, a renewal, or a termination that stopped half-way or whose answer was lost, and after Add patron stopped half-way. As in brief 022, the minute ends early when staff load the page again, leave it, or open the patron in a new tab; after Add patron, it survives a reload. While the buttons are hidden, the tab says "Koha may still be recording the last entry. The buttons appear again after one minute." During that minute, "Upgrade", "Renew membership", and "Terminate" on the summary card are disabled, because they would use a deposit held that Koha may still be changing. They are also disabled while "Finish" runs.

## 3. The API and the rules

The build's first commit makes these changes in `contracts/minioasis.openapi.json`, because they break the frontend's type check until the frontend follows them. Every amount is a number with at most two decimal places.

| Schema or route | Change |
| --- | --- |
| `PatronFines` | Gains the required object `deposit` with the required fields `held` (number), `due` (number, 0 for a terminated patron), `unpaid` (number, the owed amount of `DEPOSIT` charges), and `unfinished` (boolean) |
| `POST /api/v1/patrons/{id}/deposit/settlement`, `settleDeposit` | New. Body: the required number `difference`, due minus held as the screen showed it: above 0 collects, below 0 hands back. 204 on success. |
| `POST /api/v1/patrons/{id}/deposit/completion`, `finishDeposit` | New. No body. 204 on success. |
| `Charge` | `kind` gains `deposit_collected`, `deposit_handed_back`, `donation`, and `deposit_kept`. Gains the required field `note`: Koha's `internal_note` of an `UPGRADE` or `DEPOSIT_KEPT` debit, trimmed, or `null` when it is empty and for every other kind. |
| `Credit` | `kind` gains `from_deposit` and `opening_deposit` |
| `MembershipChange` | Gains the required number `depositDifference`, as the dialog showed it |
| `UpgradeResult`, `RenewalResult`, `TerminationResult` | `stoppedAt` gains `deposit` |
| The answer of `addPatron` | Gains the required field `stoppedAt`: `deposit`, `payment`, or `null` |
| `PatronStatus` | Unchanged. `deposit` stays the type's deposit. The Terminate dialog reads the deposit held from `getPatronFines`. |
| `Termination` | Gains the required number `held`, as the dialog showed it |

| Case | Status | Code | Title / detail |
| --- | --- | --- | --- |
| `payFines`, `waiveCharge`, `settleDeposit`, `upgradeMembership`, `renewMembership`, or `terminatePatron` while a movement is unfinished | 409 | `deposits.unfinished` | "Deposit not finished" / "A deposit movement was not finished. Press Finish on the Fines tab first." |
| `settleDeposit`, an upgrade, a renewal, or a termination while a `DEPOSIT` charge is unpaid | 409 | `deposits.unpaid` | "Deposit not paid" / "Take payment of the deposit on the Fines tab first." |
| `settleDeposit` with another difference than Koha gives, or when the difference is 0; `terminatePatron` with another `held` | 409 | `deposits.changed` | "The deposit has changed" / "Check the new amounts." |
| `settleDeposit` for a terminated patron | 409 | `patrons.terminated` | As brief 030 |
| `finishDeposit` when nothing is unfinished | 409 | `deposits.nothing_to_finish` | "Nothing to finish" / "Every deposit movement is complete." |
| `finishDeposit` when the outstanding `DEPOSIT_OUT`, `DONATION`, and `DEPOSIT_KEPT` debits together exceed the deposit held, or when a terminated patron has a correction without its reversing credit (brief 061, rule 5) | 409 | `deposits.cannot_finish` | "Cannot be finished" / "The unfinished deposit entries are more than the deposit held. Press Correct on the entry that was recorded twice. If it has no Correct button, tell the maintainer." |
| `settleDeposit` or `finishDeposit` while the patron has unapplied credit, before any write | 409 | `fines.unapplied_credit` | As brief 022, rule 3 |
| `waiveCharge` for one of the four new kinds | 409 | `fines.not_waivable` | "Cannot be waived" / "A deposit entry cannot be waived." |

An upgrade or a renewal whose `depositDifference` differs answers `membership.changed` (brief 029). The backend checks in this order: 400 and 404, then `fines.unapplied_credit` where the operation has it, then `deposits.unfinished`, then `patrons.terminated`, then `deposits.unpaid`, and then every other 409. A failed Koha write of `settleDeposit` or `finishDeposit`, at any step, answers the error of brief 001.

**Koha requests.** Read: those of briefs 022, 029, and 030, and `GET /patrons/{id}/account/debits` and `/credits` with `q` on `type` and `_per_page=-1`. Write: `POST /patrons/{id}/account/debits` and `/credits`. No patron data is logged, and neither is a note.

**The new types in Koha** (`koha-config.md`):

| Code | Kind | Meaning | Cash |
| --- | --- | --- | --- |
| `DEPOSIT` | Debit | Deposit collected; a `PAYMENT` settles it | In, by that payment |
| `DEPOSIT_OUT` | Debit | Deposit handed back | Out |
| `DONATION` | Debit | Donation from the deposit | None |
| `DEPOSIT_KEPT` | Debit | Deposit kept after broken rules | None |
| `FROM_DEPOSIT` | Credit | Taken from the deposit; settles fines and the three debits above | None |
| `DEPOSIT_OPENING` | Credit | Settles the `DEPOSIT` of a patron who paid before the opening | None |

**Rules the backend enforces:**

1. **The deposit held** is the sum over the `DEPOSIT` debits of amount minus amount outstanding, minus the sum of the `FROM_DEPOSIT` credits. It is never read from the patron type.
2. **Collecting** records a `DEPOSIT` debit and then a `PAYMENT`. When the same action also charges a fee, one `PAYMENT` covers both, names both debits in `account_lines_ids`, and comes last. `addPatron` finds the enrolment fee's debit, which Koha creates, by reading the new patron's debits.
3. **Handing back** records a `DEPOSIT_OUT` debit and then a `FROM_DEPOSIT` credit of the same amount that names it in `account_lines_ids`.
4. **The order in brief 029's actions** is: the fee's debit, the change of the membership, for a rejoining patron the deletion of `TERMINATED`, then for a higher deposit the `DEPOSIT` debit, then the `PAYMENT`, and last, for a lower deposit, the two writes of rule 3. An amount of 0 skips its debit. The upgrade's debit carries its calculation as its `internal_note`: "{days} days left: {cost of the new type} − {credit}", such as "185 days left: 76.03 − 50.68". The same form serves an upgrade from 1 month to 1 year.
5. **Termination** writes `TERMINATED` first (brief 030, rule 6), and then moves the whole deposit held:
   - *Withdrawn or donated:* a `DONATION` debit of the donated amount, if any; a `DEPOSIT_OUT` debit of what is left after the fines and the donation, if above 0; a `FROM_DEPOSIT` credit of the whole deposit held, which names every owed debit except an owed `DEPOSIT` debit; and, when the patron owes more than the deposit held, a `PAYMENT` of the rest.
   - *Rules broken:* a `DEPOSIT_KEPT` debit of the deposit held, with the explanation as its `internal_note`, and a `FROM_DEPOSIT` credit that names only that debit. The fines stay owed.
   - A deposit held of 0 skips these writes; for "withdrawn", the `PAYMENT` of what the patron owes stays.
6. **Unfinished** means that a `DEPOSIT_OUT`, `DONATION`, or `DEPOSIT_KEPT` debit is outstanding, that a terminated patron has a deposit held above 0, or that the `DEPOSIT` debit of a correction is outstanding (brief 061, rule 5).
7. **`finishDeposit`** repeats only what is missing. For a terminated patron, it works out the debits of rule 5 again from the reason, the donated amount, and the explanation in `TERMINATED`, adds what is missing of each (a second debit for the difference when an outstanding one is too small), and adds the `FROM_DEPOSIT` credit. It never records a `PAYMENT`. For another patron, it adds the `FROM_DEPOSIT` credit for the outstanding `DEPOSIT_OUT` debit. Before either, it completes an unfinished correction, except for a terminated patron whose correction lacks its reversing credit (brief 061, rule 5).
8. **`payable`** (brief 037) excludes `DEPOSIT_OUT`, `DONATION`, and `DEPOSIT_KEPT`, and includes `DEPOSIT`. The amount `owed` of `Termination` excludes the same three.
9. **Suspension** (brief 030, rule 2) and the fine cap (brief 051) keep using the type's deposit.
10. **The notices of brief 038** state the deposit held in place of the type's deposit, and a rejoining patron's notice states the deposit collected. Collect, Hand back, and Finish send no notice.

**Test Koha checks (`TS-013`):** one patron joins, upgrades to a higher deposit, renews to a lower one, terminates with a fine and a donation, and rejoins. After each action the check reads the account and confirms the entries, the deposit held, and a balance of 0. Other patrons are terminated for broken rules while owing a fine, and with fines above the deposit held. `finishDeposit` settles a `DEPOSIT_OUT` debit without its credit, and a termination that stopped after `TERMINATED`.

## 4. Decisions

1. **The ledger is the patron's account in Koha** (tundx, 2026-12-31, decision card). Reason: Koha already holds the fees, fines, and payments there, and a second record of the same money could disagree with it. Consequence: Minioasis still has no database of library records.
2. **Patrons pay only in cash** (tundx, 2026-12-31, decision card). Every `PAYMENT` is therefore cash, and no way of payment is recorded.
3. **Every movement out of the deposit is a debit and a `FROM_DEPOSIT` credit.** Reason: Koha's REST API has no refund route, and a lone credit would settle unrelated charges or block payments (brief 022, rule 3). The debit comes first, because a debit that waits for its credit can be found and finished.
4. **The difference uses the deposit held, not the old type's deposit.** Reason: the amount asked then always brings the patron to the deposit due. Consequence: if the maintainer raises a type's deposit, the Fines tab of every patron of that type shows "Collect" at once, and the patron pays the difference then or at the next renewal.
5. **Entries are never changed or deleted.** Minioasis has no route that does either. The maintainer does not void payments in Koha, does not schedule a clean-up of charges or logs, and terminates a patron with money entries instead of deleting them, because a deletion in Koha separates the entries from the patron (`accountlines_ibfk_borrowers`, `ON DELETE SET NULL`, `kohastructure.sql` at `v26.11.00`).
6. **`FinesLog` and `BorrowersLog` stay on.** `FinesLog` writes a second copy of each entry to Koha's log, the only place where the REST API lists money entries of all patrons. The test Koha showed this on 2026-12-31, for deleted patrons too. The later page "Money" needs it from the first day.
7. **Rejoining still deletes `TERMINATED`.** The donation and the explanation now stay in the account.
8. **Each present patron starts with the deposit set for their patron type** (tundx, 2026-12-31, decision card). The data migration, not Minioasis, records it as a `DEPOSIT` debit and a `DEPOSIT_OPENING` credit; a patron imported as terminated gets neither. Consequence: the total of deposits is wrong for each patron who really paid another amount.

**Evidence.** On the test Koha (2026-12-31), the API accepted all six types and kept a debit's note, one of 171 characters with Chinese and accented letters included. Rule 1 gave the right deposit held after each step: an opening deposit, an upgrade with one `PAYMENT` for both debits, a hand-back, a termination with a fine and a donation, a termination that owed 10 more than the deposit, and a deposit kept while a fine of 5 stayed owed. Koha's log held every entry.

**Not included:** corrections, the page "Money", money not linked to a patron, and other ways of payment.

## 5. Failure and retry

After a write fails or times out, Minioasis makes no further write. When the first write of an action fails, the answer is the error of brief 001.

| Stopped at | What staff see | What staff do |
| --- | --- | --- |
| The `DEPOSIT` debit of a joining, upgrade, or renewal | "The deposit could not be recorded. On the Fines tab, press Pay for what is owed, then Collect if the tab still shows it." | As the text says. If Koha recorded the debit despite the failure, Pay takes the deposit too, and Collect is not shown. |
| The `PAYMENT` | The texts of briefs 003, 029, and 030 | Press Pay, which takes the fee and the deposit. |
| Handing back, or the deposit of a termination | "The deposit could not be recorded. Open the Fines tab. If it shows Finish, press Finish; if it shows Hand back, press Hand back." | As the text says. |
| A lost answer | The failure, and the buttons hidden for one minute | After the minute, the tab shows what Koha recorded. A repeat is refused or offers only what is missing. |
| Rejoining, at the deletion of `TERMINATED` | The text of brief 030, part 5, and, when a deposit was to be collected, "When the maintainer has corrected this, press Pay and then Collect on the Fines tab." | As the text says. |

After a stop at the `PAYMENT`, a deposit still to be handed back, or a termination's remaining fines, are settled with Hand back or Pay. In brief 030, part 5, the text for a stop at the attribute becomes "Reload the page and check the status. If it shows Terminated, open the Fines tab and press Finish before you hand back money."

**Until it is paid or finished,** a deposit entry counts in "Owes" and towards the suspension of brief 030, rule 2. An unpaid `DEPOSIT` charge is paid with Pay or, when it was recorded by mistake, settled with Correct (brief 061). Until then, the patron cannot be terminated.

**Unapplied credit.** Koha stores a credit and applies it in a second step (brief 022, part 5). If that step fails, the deposit held already counts the credit, so a second one would be wrong. The routes therefore refuse with `fines.unapplied_credit`, and the maintainer applies the credit in Koha.

**A late write.** Koha can record an entry after the 10-second limit of brief 001 has passed. If staff repeated the action before that, Koha would hold the entry twice. The hidden and disabled buttons prevent this for a write that Koha finishes within the minute, as in brief 022, part 5, unless the minute ends early (part 2, step 6). If Koha finishes the write only after that, and staff have repeated the action, Koha holds a second entry. Staff repair it with Correct (brief 061, part 5): a second unpaid `DEPOSIT` debit, a second hand-back, or a second donation or kept deposit. When the deposit held cannot cover a second hand-back, `finishDeposit` answers `deposits.cannot_finish` and writes nothing. Staff then press Correct on the entry that waits, and then Finish if the tab still shows it.

**Order of deployment:** the six types must exist in a Koha before this brief runs against it, and in the test Koha before the build's checks.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
