- **Access:** Level 1
- **Last Updated:** 2026-12-31

# 029 — Upgrade and renew a membership

- **Status:** built
- **Size:** risky. Each action handles money and makes up to three writes to Koha, and it can stop between them.
- **Changes data in Koha:** yes
- **Changed on 2026-12-28:** the credit of an upgrade uses the fee that the patron paid, which Minioasis keeps in the patron attribute `TERM_FEE` (part 3, rules 3 and 11; decision 8; part 5). Built on 2026-12-28.
- **Related:** brief 028 (membership lengths, `MINIOASIS_TIME_ZONE`, and the edit that keeps patron attributes), brief 022 (the Fines tab, whose Pay and Waive repair a half-finished action), brief 003 (how the enrolment fee is recorded as paid), briefs 017, 020, and 024 (the summary card, which gains two buttons and a row), brief 030 (the deposit), and brief 060 (how the deposit difference of an upgrade or a renewal is recorded).

## 1. Goal

Staff can upgrade a patron's membership during its term, paying only the difference, and can renew a membership at any time, with the same type or another one. This follows the model of the main subscription services: unused days of the old type count as credit.

## 2. What staff do and see

1. **Two buttons.** The patron's summary card gains "Upgrade" and "Renew membership" beside the membership dates. When a type change is booked, the card shows the row "Next patron type": "{type} from {date}".
2. **Upgrade.** The dialog lists the types that count as an upgrade for this patron (rule 1), each with the amount to pay. When there is none, it says "No upgrade is possible for this patron type." For an expired membership it says "The membership has expired. Use Renew membership." When another type is already booked from a later date, it says "{type} is booked from {date}. Upgrade after that date."
3. **The calculation.** When staff choose a type, the dialog shows how the amount is calculated, line by line. On 12/12/2026, for a yearly type with a fee of 100.00, 200 days left, and a new yearly type with a fee of 150.00:

   | Line | Value |
   | --- | --- |
   | Days left, today included | 200 |
   | Credit for the days left | 100.00 × 200 ÷ 365 = 54.79 |
   | The new type for the same days | 150.00 × 200 ÷ 365 = 82.19 |
   | To pay | 82.19 − 54.79 = 27.40 |
   | Expiration date | unchanged, 29/06/2027 |

   For a monthly type with a fee of 10.00 and 12 days left, and a new yearly type with a fee of 100.00, the lines are: credit 10.00 × 12 ÷ 30 = 4.00; the new type 100.00 for one year from today; to pay 100.00 − 4.00 = 96.00; new expiration date {today plus 364 days}. Above the button is "Collect {amount} from the patron. Upgrade records it as paid." The button is "Upgrade and record payment".
4. **Renew membership.** The dialog shows the patron type list, set to the type of the last booked term, and for the chosen type: the new term "{start} to {end}", the fee, and "Collect {fee} from the patron. Renew records it as paid." When the membership has not expired and the chosen type differs from the current one, it adds: "The patron stays {current type} until {date}. {New type} starts on {date}." The button is "Renew and record payment".
5. **After success,** the dialog closes, the summary card shows the new values, and a line above the card says "Upgraded to {type}. {amount} recorded as paid." or "Membership renewed to {date}. {fee} recorded as paid."
6. **A refusal** (part 3) is shown in the dialog with its detail text, and nothing was written. When the membership changed, the dialog shows the new calculation, and staff choose again.
7. **A failure part-way** is shown in the dialog with the text of part 5, which tells staff what was done and what to do.

## 3. The API and the rules

**Routes.**

| Method | Path | Operation | Answer |
| --- | --- | --- | --- |
| GET | `/api/v1/patrons/{id}/membership/upgrade-options` | `listUpgradeOptions` | 200 with the reason why no upgrade is possible (`expired`, `type_booked`, or `null`), and the possible upgrades, each with every value of step 3 |
| POST | `/api/v1/patrons/{id}/membership/upgrade` | `upgradeMembership` | 200 with the new type, the new expiration date, the amount, the payment state, and the step at which it stopped (`null` when it finished) |
| GET | `/api/v1/patrons/{id}/membership/renewal-options` | `listRenewalOptions` | 200 with the type of the last booked term, and for each usable type: start, end, fee, and whether the type changes at once or on the start date |
| POST | `/api/v1/patrons/{id}/membership/renewal` | `renewMembership` | 200 with the new expiration date, the booked type and date if any, the fee, the payment state, and the step at which it stopped |

Both POST requests hold `patronTypeId`, `amount`, `depositDifference`, and `expiryDate`: the amount, the deposit difference (brief 060), and the current expiration date that the dialog showed. The payment state is `none` (the amount is 0), `recorded`, or `not_confirmed`, as in brief 003. `PatronRecord` gains `nextPatronTypeId` and `nextPatronTypeFrom`, both `null` when no change is booked.

| Case | Status | Code | Title / detail |
| --- | --- | --- | --- |
| The type is not an upgrade for this patron | 409 | `membership.not_an_upgrade` | "Not an upgrade" / "Choose a dearer type of the same length, or a yearly type for a monthly membership." |
| The membership has expired (upgrade only) | 409 | `membership.expired` | "Membership expired" / "The membership has expired. Use Renew membership." |
| Another type is booked (rule 8) | 409 | `membership.type_booked` | "Another type is booked" / "{type} is booked from {date}." |
| The amount, the deposit difference, or the expiration date differs (rule 4) | 409 | `membership.changed` | "The membership has changed" / "The membership has changed. Check the new calculation." |
| The body is not valid | 400 | `invalid_request` | "Invalid request" / "The request is not in the form that Minioasis expects." |
| The credit is larger than the new fee | 409 | `membership.credit_exceeds_fee` | "Upgrade not possible" / "The credit is larger than the fee of the new type." |
| An unknown type, or one that is not usable | 400 | `patrons.invalid_patron_type`, `patrons.unusable_membership_length` | As in briefs 003 and 028 |

**Koha operations.** Read: `GET /patrons/{id}` with its extended attributes, and `GET /patron_categories`. Write: `POST /patrons/{id}/account/debits`, `PUT /patrons/{id}`, `POST` and `DELETE` on `/patrons/{id}/extended_attributes`, and `POST /patrons/{id}/account/credits`.

**Rules the backend enforces:**

1. **What counts as an upgrade.** The new type has the same length as the current one and a higher enrolment fee today, or the current type is 1 month and the new type is 1 year. No other change is possible during a term.
2. **Days left** are the days from today to the expiration date, both included. Today is the date of brief 028.
3. **The credit** is the fee paid (rule 11) × days left ÷ the current length in days (30 or 365). For the same length, the amount is the new fee × days left ÷ the length, minus the credit, and the expiration date is unchanged. From 1 month to 1 year, the amount is the new fee minus the credit, and the expiration date becomes today plus 364 days. Each line is rounded to two decimal places, half away from zero, and the amount is the difference of the rounded lines.
4. **The guard.** A POST whose `amount` or `depositDifference` differs from the calculation in cents, or whose `expiryDate` differs from Koha's, answers `membership.changed` and writes nothing. The date also stops a renewal that is repeated after a lost answer, because the first renewal changed it.
5. **The upgrade writes in this order:** a debit of the amount with the debit type `UPGRADE`; `PUT /patrons/{id}` with the new `category_id` and, from 1 month to 1 year, the new `expiry_date`; for a higher deposit, the `DEPOSIT` debit; then one `PAYMENT` credit for these debits; and last, for a lower deposit, the two writes that hand back the difference (brief 060, rules 2 to 4). An amount of 0 skips its debit, and the payment is skipped when there is no debit to pay.
6. **A renewal's term** starts on the day after the expiration date, or today when the membership has expired. It lasts the chosen type's length, with both ends included (brief 028). The fee is the chosen type's whole enrolment fee.
7. **The renewal writes in this order:** a debit of the fee with Koha's debit type `ACCOUNT_RENEW`; when a booked type is needed (rule 8), the attribute `NEXT_TYPE` with the value "{type code} {start date as YYYY-MM-DD}"; `PUT /patrons/{id}` with the new `expiry_date`, `date_renewed` set to today, and, for an expired membership, the new `category_id`; for a higher deposit, the `DEPOSIT` debit; then one `PAYMENT` credit for these debits; and last, for a lower deposit, the two writes that hand back the difference (brief 060, rules 2 to 4). A fee of 0 skips its debit, and the payment is skipped when there is no debit to pay.
8. **Booked types.** A renewal of an unexpired membership with a different type books that type from the start of the new term, and the current type stays until then. Only one booked type can exist. While one is booked, a renewal must use the booked type (`membership.type_booked`), and an upgrade is refused (`membership.type_booked`).
9. **Switching to a booked type.** `getPatron` checks `NEXT_TYPE`. When its date is today or earlier, it writes the new `category_id` with `PUT /patrons/{id}` and then deletes the attribute. `getPatron` therefore writes to Koha. If either write fails, it still answers with the record as Koha holds it, logs the failure, and tries again on the next read.
10. A POST for a patron whose record cannot be read answers as `getPatron` does (`patrons.not_found`, or the Koha error of brief 001).
11. **The fee paid.** The patron attribute `TERM_FEE` holds "{type code} {fee}": the patron type that the patron last paid for, and that type's enrolment fee on the day of the payment, with two decimal places, such as `ADULT 100.00`. `addPatron` (brief 003) sends it in its `POST /patrons`, with the ID. An upgrade and a renewal save it after their last write, by deleting the old entry and adding the new one; a renewal that books a type saves the booked type. The fee paid is the fee in `TERM_FEE` when its type code is the patron's current type. Otherwise, and when the attribute is missing or cannot be read, the fee paid is the current type's enrolment fee today. `currentFee` in the answer of `listUpgradeOptions` holds the fee paid, so the dialog's credit line shows it; the contract's fields do not change. If the save fails, the backend logs the failure and answers as if it had succeeded (part 5). The test Koha check adds a patron, upgrades, and renews, and reads `TERM_FEE` after each.

## 4. Decisions

1. **The upgrade rules** are tundx's (2026-12-12): unused days are credited; a yearly-to-yearly upgrade keeps the expiration date and charges the prorated difference; a monthly-to-yearly upgrade starts a new year and charges the yearly fee minus the credit; downgrades during a term and yearly-to-monthly changes are refused.
2. **A renewal is possible at any time, and a type change at renewal starts with the new term,** whether it is an upgrade or a downgrade (tundx, 2026-12-12, decision cards). An upgrade that should start at once uses Upgrade first.
3. **The booked type is stored in Koha, in the patron attribute `NEXT_TYPE`,** and Minioasis switches it on the first read of the patron after its date. Reason: Koha holds one category per patron and cannot schedule a change, and Minioasis keeps no records. Staff reach checkout, loan renewal, and reservations through the patron's page, which reads the patron first. Consequence: until someone opens the patron's page, the Patrons list shows the old type, and Koha charges a fine at a return with the old type's rate. A nightly job would avoid this, but it would be new infrastructure.
4. **Upgrade charges with a new debit type `UPGRADE`; renewal uses Koha's own `ACCOUNT_RENEW`,** which the Fines tab already shows as "Membership renewal fee" (brief 022). Koha's REST API accepts any existing debit type (`Koha/REST/V1/Patrons/Account.pm`, `add_debit`, at `v26.11.00`). Brief 022's list maps `UPGRADE` to a new value of `Charge.kind`, `membership_upgrade`, shown as "Membership upgrade fee".
5. **The charge comes before the change.** Reason: if the action stops after the charge, staff can repair it in Minioasis with Waive or Pay on the Fines tab. If the change came first and the charge failed, Minioasis would have no way to record the charge.
6. **The guard** protects against a calculation that changed between the dialog and the click, for example at midnight, as brief 022's guard does for payments.
7. **Money is rounded to two decimal places, half away from zero,** for each shown line, so that the lines on screen add up to the amount charged.

8. **The credit uses the fee that the patron paid, not today's fee** (tundx, 2026-12-28, by a decision card). Reason: when tundx changes a type's fee in Koha, today's fee gives a patron who paid the old fee too much or too little credit. Koha links no payment to a membership term (`borrowers` holds only the dates), and Minioasis keeps no records, so the fee is kept in a patron attribute, as `NEXT_TYPE` is. The type code in the value makes an out-of-date value harmless: while a booked type has not started, the code differs from the current type, and the credit uses today's fee, which is the rule before this change. A failed save leaves the attribute missing or unchanged; the credit then uses today's fee or, after a renewal with the same type, the fee of the earlier term. Consequences: tundx creates the attribute type `TERM_FEE` in each Koha (`koha-config.md`); a patron added or migrated before this change is credited with today's fee until the next renewal or upgrade; and when a patron renews early with the same type at a changed fee, an upgrade during the earlier term credits every day left at the later fee.

## 5. Failure and retry

Each Koha write has the deadline of brief 001. After a write fails or times out, Minioasis makes no further writes. When the first write failed, it answers with the error of brief 001. When a later write failed, it answers 200 with the step at which it stopped. The dialog says:

| Stopped at | What staff see | What staff do |
| --- | --- | --- |
| The first write | The error text of brief 001, and "Reload the page and look at the Fines tab before you try again. If the charge "{kind}" is there, Koha recorded it: waive it first." | Check, then try again. |
| The type or the expiration date, or `NEXT_TYPE` | "The fee was charged, but the {upgrade or renewal} was not saved. Waive the charge "{kind}" on the Fines tab, then try again." | Waive, then try again. If Koha saved the change despite the failure, the patron's page shows it after a reload, and staff only waive. |
| The payment | "The {upgrade or renewal} was saved, but the payment could not be recorded. Use Pay on the Fines tab." | Pay on the Fines tab. |
| The deposit | The texts of brief 060, part 5 | As brief 060, part 5, says. |

A renewal that stopped after `NEXT_TYPE` was written has booked the type without extending the membership. A repeated renewal with the same type is allowed by rule 8, and it extends the membership. A failed save of `TERM_FEE` (rule 11) is not shown to staff, because the charge, the change, and the payment are complete; the next upgrade then credits today's fee or the fee of the earlier term (decision 8). The notice of brief 038 is still sent. **Order of deployment:** the attribute type `TERM_FEE` must exist in a Koha before this change runs against it, and in the test Koha before the build's checks run. Without it, Koha refuses every `addPatron` with 400 `invalid_attribute_type`, and nothing is written. Staff never see the Koha error itself, as brief 001 requires.

## Acceptance
