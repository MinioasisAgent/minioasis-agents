- **Access:** Level 1
- **Last Updated:** 2026-12-26

# 030 — Deposit, deferred fines, and the patron's status

- **Status:** built
- **Size:** risky. Termination handles money and makes up to two writes to Koha, and the new status decides who may borrow.
- **Changes data in Koha:** yes
- **Changed on 2026-12-26:** termination gains the reason "Deposit donated", and "Rules broken" gains a typed explanation (part 2, steps 5 and 8; part 3, rule 6; decisions 3, 9, and 10). This change is built (2026-12-26) and waits for the transfer from the branch `ready/030-termination-reasons`, after `ready/030-deposit-and-patron-status`.
- **Related:** briefs 003 and 004 (add patron and patron types, which gain the deposit), briefs 017 and 020 (the "Status" row), brief 028 (membership dates and the edit that keeps patron attributes), brief 029 (upgrade and renewal, which this brief extends), brief 022 (the Fines tab), brief 016 (the Patrons list), and briefs 007, 021, and 023 (check out, renew a loan, and reservations, which gain a refusal).

## 1. Goal

Each patron type has a deposit. A patron who owes at least the deposit, or whose membership has expired, is suspended. A patron who withdraws the deposit, donates it, or breaks the rules is terminated. Staff can defer a fine, which stays owed. Staff see each patron's status on the patron's page and on the Patrons list.

## 2. What staff do and see

1. **The deposit of a patron type.** The Patron types page gains the column "Deposit". Add patron type gains the required field "Deposit", a whole amount from 0 to 99999. A type without a deposit in Koha shows "Not set", which counts as 0. Change shows the deposit and does not allow staff to change it, as for the enrolment fee.
2. **Add patron.** Below the enrolment fee line, the form shows "Deposit: {deposit}" and "Collect {fee + deposit} from the patron." The answer of `addPatron` gains the deposit, and the panel "Patron added" adds the line "Deposit: {deposit}, collected." Minioasis does not record the deposit in Koha (decision 2).
3. **Upgrade and renewal** (brief 029) settle the deposit difference. When the new type has a higher deposit, the dialog adds "Extra deposit: {difference}" and "Collect {amount + difference} from the patron." When a renewal chooses a type with a lower deposit, it adds "Hand back {difference} of the deposit."
4. **The status.** Every patron has one of three statuses:
   - **Terminated:** staff terminated the patron (step 8).
   - **Suspended:** the membership has expired, or the patron owes at least the deposit of their type.
   - **Active:** all other patrons.
5. **The patron's page.** The row "Status" (briefs 017 and 020) shows, in place of "Active" and "Expired", a dot and one of: "Active" (green); "Suspended: membership expired" (yellow); "Suspended: owes {owed}, deposit {deposit}" (yellow); "Terminated on {date}: deposit withdrawn", "Terminated on {date}: deposit donated, {donated}", or "Terminated on {date}: rules broken. {explanation}" (red). A patron whose termination for broken rules holds no explanation shows "Terminated on {date}: rules broken."
6. **The Patrons list.** The column "Status" (brief 016) shows "Active", "Suspended", or "Terminated". A suspended patron's row is yellow and a terminated patron's row is red; this replaces the red row for an expired membership of brief 016. The line below the total says "A yellow row is a suspended patron. A red row is a terminated patron."
7. **Defer a fine.** On the Fines tab, each owed charge has the button "Defer", and a deferred charge shows "Deferred" with the button "Undo". A deferred charge stays owed and counts toward the deposit. Above the charges, "Owes" adds "of which deferred: {amount}" when that amount is above 0. On the Check out tab, a patron who owes charges that are not deferred gets the notice "This patron owes {amount}. Take payment on the Fines tab, or defer the charges.", where the amount counts only the charges that are not deferred. The notice does not stop the checkout.
8. **Terminate.** The summary card gains the button "Terminate", shown for patrons who are not terminated. The dialog asks for the reason: "Deposit withdrawn", "Deposit donated", or "Rules broken".
   - **Deposit withdrawn:** the dialog shows the deposit, what the patron owes, and either "Hand back {deposit − owed}. The fines are paid from the deposit." or, when the patron owes more than the deposit, "Collect {owed − deposit}. The deposit pays the rest." The button is "Terminate".
   - **Deposit donated:** the patron leaves and gives all or part of the deposit to the library. The dialog shows the deposit and what the patron owes, and says "The fines are paid from the deposit." It has the required field "Donated", an amount from 0.01 to {deposit − owed} with at most two decimal places, filled in with {deposit − owed}. Below the field, the dialog says "Hand back {deposit − owed − donated}." An amount outside that range shows "Type an amount from 0.01 to {deposit − owed}." below the field, and the button is disabled. The button is "Terminate". The reason is not offered when the patron owes at least the deposit, because nothing is left to donate.
   - **Rules broken:** the dialog says "The library keeps the deposit. The fines stay owed." It has the required field "What rule was broken?", a text box of several lines for 1 to 200 characters. Until staff type it, the button "Terminate" is disabled and the line beside it says "Type the rule that was broken." Text longer than 200 characters shows "Type at most 200 characters." below the field.
   - While the patron has books on loan or reservations, the dialog says "Return the patron's books and cancel the reservations first." and the button is disabled.
9. **A terminated patron** cannot borrow, renew a loan, place a reservation, or upgrade; the Upgrade dialog says "This patron has been terminated. Use Renew membership to rejoin." Staff can still edit the patron's details, take payments, and waive charges. Renew membership lets the patron rejoin: the new term starts today, the dialog says "Collect {fee + deposit}: the fee and the deposit.", and the termination ends.

## 3. The API and the rules

**Routes and fields.**

- `PatronType` and `NewPatronType` gain `deposit`, which is `null` when Koha holds none.
- `PatronRecord` gains `status`: the state (`active`, `suspended`, or `terminated`), the reason of a suspension (`expired` or `owes`), the amount owed, the deposit, and the date, reason, explanation, and donated amount of a termination. `PatronSummary` gains the state.
- The charges of `listPatronCharges` gain `deferred`. `getPatronFines` gains `deferredOwed`.
- The upgrade and renewal options of brief 029 gain the deposit difference.
- New: `POST` and `DELETE /api/v1/patrons/{id}/fines/charges/{chargeId}/deferral` (`deferCharge`, `undeferCharge`), answering 204.
- New: `POST /api/v1/patrons/{id}/termination` (`terminatePatron`) with four fields: `reason` (`deposit_withdrawn`, `deposit_donated`, or `rules_broken`); `owed`, the amount that the dialog showed; `donated`, the amount donated, only for `deposit_donated`; and `explanation`, the text that staff typed, only for `rules_broken`. Rule 6 states the checks of `donated` and `explanation`. It answers 200 with the payment state of brief 003 and the step at which it stopped (`null` when it finished).

| Case | Status | Code | Title / detail |
| --- | --- | --- | --- |
| A terminated patron tries to check out, renew a loan, reserve, or upgrade | 409 | `patrons.terminated` | "Patron terminated" / "This patron has been terminated." |
| A patron who owes at least the deposit tries to check out, renew a loan, or reserve | 409 | `patrons.owes_deposit` | "Owes the deposit" / "The patron owes {owed}, which is at least the deposit of {deposit}. Take payment first." |
| A charge that is already deferred, or not deferred | 409 | `fines.already_deferred`, `fines.not_deferred` | "Already deferred" / "This charge is already deferred." and "Not deferred" / "This charge is not deferred." |
| Terminate with books on loan or reservations | 409 | `patrons.loans_or_reservations` | "Books on loan or reservations" / "Return the patron's books and cancel the reservations first." |
| Terminate a patron who is already terminated | 409 | `patrons.terminated` | As above |
| The amount owed differs from `owed` | 409 | `patrons.owed_changed` | "The amount owed has changed" / "Check the new amounts." |
| A deposit that is not a whole number from 0 to 99999 | 400 | `patron_types.invalid_deposit` | "Invalid deposit" / "The deposit must be a whole amount from 0 to 99999." |

`deferCharge` and `undeferCharge` answer `fines.charge_not_found` and `fines.already_settled` as `waiveCharge` does, and `terminatePatron` answers `fines.unapplied_credit` as `payFines` does (brief 022).

**Koha operations.** Read: `GET /patrons` with `x-koha-embed: account_balance, extended_attributes`, `GET /patrons/{id}` with `extended_attributes`, `GET /patrons/{id}/account`, `GET /patron_categories`, `GET /patrons/{id}/account/debits/{id}`, and the patron's checkouts and holds. Write: `POST /patron_categories` with `no_issues_charge`, `POST` and `DELETE` on `/patrons/{id}/extended_attributes`, and `POST /patrons/{id}/account/credits`.

**Rules the backend enforces:**

1. **The deposit** of a patron type is the category's `no_issues_charge`, a whole number in Koha, and 0 when Koha holds none. `addPatronType` sends the deposit as `no_issues_charge`.
2. **The status.** A patron with the attribute `TERMINATED` is terminated. Otherwise the patron is suspended when the expiration date is before today (brief 028), or when the patron's balance in Koha (`account_balance` on the list, `balance` of `GET /patrons/{id}/account` elsewhere) is above 0 and at least the deposit of the patron's type. Otherwise the patron is active.
3. `checkOutBook`, `renewLoan`, `renewLoanByBarcode`, and `placeReservation` refuse a terminated patron with `patrons.terminated` and a patron who owes at least the deposit with `patrons.owes_deposit`, before they write to Koha. Their existing refusals for an expired membership stay. `renewals.patron_owes` and `reservations.patron_owes` can no longer occur, because Koha's own debt checks are off (`koha-config.md`, section 12).
4. `upgradeMembership` refuses a terminated patron with `patrons.terminated`.
5. **Deferral.** `deferCharge` adds the attribute `DEFERRED` with the charge number as its value. `undeferCharge` deletes every `DEFERRED` attribute with that value. A `DEFERRED` value that names a settled charge, or a charge of another patron, is ignored. `payFines` and `waiveCharge` delete the `DEFERRED` attributes of the charges that they settle, after Koha has settled them; a failure there is logged and changes neither the answer nor what staff see.
6. **Termination** is refused while the patron has a loan or a reservation. It first adds the attribute `TERMINATED` with the value "{today as YYYY-MM-DD} withdrawn", "{today as YYYY-MM-DD} donated {donated with two decimal places}", or "{today as YYYY-MM-DD} rules {explanation}". Before any write, the backend refuses the request with `invalid_request` in each of these cases:
   - `reason` is `deposit_donated` and `donated` is missing, below 0.01, has more than two decimal places, or is above the deposit minus `owed`. The last case depends on the deposit in Koha and would normally be a conflict (409); it is answered 400, because the dialog limits the amount and only a change of the deposit while the dialog is open can cause it.
   - `reason` is `rules_broken` and `explanation`, after trimming, is missing, empty, or longer than 200 characters.
   - `donated` or `explanation` is given (not `null`) for another reason.

   The backend stores the trimmed explanation with every line break replaced by a space. For "deposit withdrawn" or "deposit donated", when the amount owed is above 0, it then records a `PAYMENT` credit of the whole amount owed, as `payFines` does. A value "{date} rules" without an explanation, written before explanations existed, is read as "rules broken" with no explanation.
7. **The amount guard.** `owed` is the amount owed of brief 022. `terminatePatron` answers `patrons.owed_changed` and writes nothing when Koha's amount differs from `owed`, compared in cents.
8. **Rejoining.** For a terminated patron, `renewMembership` (brief 029) starts the new term today and changes the type at once. After the `PUT /patrons/{id}` of brief 029, rule 7, it deletes the attribute `TERMINATED`, and then records the payment.
9. **Deposit difference.** The upgrade and renewal options carry the new deposit minus the current one, and for a terminated patron the whole deposit of the chosen type. `listUpgradeOptions` answers `terminated` as the reason for a terminated patron. Minioasis records no deposit money in Koha.

**Patron data.** None of the new values is logged.

## 4. Decisions

1. **One deposit per patron type** (tundx, 2026-12-12, decision card), **stored as the category's checkout charge limit** (`no_issues_charge`). Reason: Koha then refuses a loan by itself when the patron owes more than the deposit (`Koha/Patron.pm`, `is_patron_inside_charge_limits`, at `v26.11.00`), and no other storage is needed. Koha's REST API sets it only when a category is created (`limitation.md`), so the deposit of an existing type is changed by the maintainer in Koha. Rule 3 covers the case "owes exactly the deposit", which Koha allows.
2. **The deposit is not recorded in Koha's account,** because that account holds only what a patron owes. Every patron is taken to have paid their type's deposit, and the dialogs tell staff what to collect or hand back; a difference at a type change is settled at the desk (tundx, 2026-12-12, decision card). The deposit is a whole amount, because Koha stores `noissuescharge` as an integer (`installer/data/mysql/kohastructure.sql`, `v26.11.00`).
3. **Unpaid fines are paid from the deposit when it is withdrawn or donated** (tundx, 2026-12-12 and 2026-12-26, decision cards).
4. **A terminated patron may rejoin by renewing** (tundx, 2026-12-12, decision card).
5. **Deferral marks a charge; it does not change what the patron may do** (tundx, 2026-12-12, decision card). The marker is the repeatable attribute `DEFERRED`, because Koha's REST API cannot change a charge after it is created.
6. **Termination is the attribute `TERMINATED`.** Reason: Koha's REST API cannot add a patron restriction (the test Koha answered 404 to `GET /patrons/1/restrictions` on 2026-12-12, and the contract has no such route). Consequence: Minioasis, not Koha, refuses services to a terminated patron (rule 3). The expiration date stays as it was.
7. **The attribute comes before the payment,** so that the fines are never recorded as paid for a patron who stays active.
8. **The Patrons list reads the status in its one Koha request** with `account_balance` and `extended_attributes` embedded (test Koha, 2026-12-12). Koha allows `account_balance` only on the list, so a single patron's balance comes from `GET /patrons/{id}/account`.
9. **A donation is a third reason, not a part of "Deposit withdrawn"** (tundx, 2026-12-26, decision card). Reason: a patron who gives the whole deposit has not withdrawn it, so the status line stays true. Consequence: the donated amount is stored only in the attribute `TERMINATED`; Minioasis records no deposit money in Koha (decision 2). Rejoining (rule 8) deletes the attribute, and with it the record of the donation.
10. **Staff type the broken rule as free text** (tundx, 2026-12-26). The text is kept in the attribute `TERMINATED`, whose value Koha stores with at most 255 characters (`borrower_attributes.attribute`, `varchar(255)`, in `installer/data/mysql/kohastructure.sql` at `v26.11.00`); 200 characters for the text leave room for the date and the word "rules". Rejoining (rule 8) deletes the attribute, and with it the explanation. The build shows on the test Koha that the longest value, with non-ASCII letters, survives the termination and a later Edit patron (brief 028, rule 4).

## 5. Failure and retry

| Action | Stopped at | What staff see | What staff do |
| --- | --- | --- | --- |
| Terminate | The attribute | The error of brief 001 and "Reload the page and check the status before you try again. If it shows Terminated, use Pay on the Fines tab before you hand back money." | Check, then act. |
| Terminate | The payment | "The patron is terminated, but the fines could not be recorded as paid. Use Pay on the Fines tab before you hand back any money." | Pay, then hand back. |
| Rejoin | Deleting `TERMINATED` | "The membership was renewed, but the patron is still terminated. Tell the maintainer." | The maintainer deletes the attribute in Koha. |
| Defer or Undo | The attribute | The error of brief 001. | Try again. |


## Acceptance
