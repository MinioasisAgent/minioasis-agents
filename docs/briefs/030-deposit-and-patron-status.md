- **Access:** Level 1
- **Last Updated:** 2026-12-12

# 030 — Deposit, deferred fines, and the patron's status

- **Status:** draft
- **Size:** risky. Termination handles money and makes up to two writes to Koha, and the new status decides who may borrow.
- **Changes data in Koha:** yes
- **Related:** brief 028 (membership dates and the edit that keeps patron attributes), brief 029 (upgrade and renewal, which this brief extends), brief 022 (the Fines tab), brief 016 (the Patrons list), and briefs 007, 021, and 023 (check out, renew a loan, and reservations, which gain a refusal).

## 1. Goal

Each patron type has a deposit. A patron who owes at least the deposit, or whose membership has expired, is suspended. A patron who withdraws the deposit or breaks the rules is terminated. Staff can defer a fine, which stays owed. Staff see each patron's status on the patron's page and on the Patrons list.

## 2. What staff do and see

1. **The deposit of a patron type.** The Patron types page gains the column "Deposit". Add patron type gains the required field "Deposit", an amount from 0 with two decimal places. Change shows the deposit and does not allow staff to change it, as for the enrolment fee.
2. **Add patron.** Below the enrolment fee line, the form shows "Deposit: {deposit}" and "Collect {fee + deposit} from the patron." The panel "Patron added" adds the line "Deposit: {deposit}, collected." Minioasis does not record the deposit in Koha (decision 2).
3. **Upgrade and renewal** (brief 029) settle the deposit difference. When the new type has a higher deposit, the dialog adds "Extra deposit: {difference}" and "Collect {amount + difference} from the patron." When a renewal chooses a type with a lower deposit, it adds "Hand back {difference} of the deposit."
4. **The status.** Every patron has one of three statuses:
   - **Terminated:** staff terminated the patron (step 8).
   - **Suspended:** the membership has expired, or the patron owes at least the deposit of their type.
   - **Active:** all other patrons.
5. **The patron's page.** The row "Status" shows a dot and one of: "Active" (green); "Suspended: membership expired" (yellow); "Suspended: owes {owed}, deposit {deposit}" (yellow); "Terminated on {date}: deposit withdrawn" or "Terminated on {date}: rules broken" (red).
6. **The Patrons list.** It gains the column "Status". A suspended patron's row is yellow and a terminated patron's row is red; this replaces the red row for an expired membership of brief 016. The line below the total says "A yellow row is a suspended patron. A red row is a terminated patron."
7. **Defer a fine.** On the Fines tab, each owed charge has the button "Defer", and a deferred charge shows "Deferred" with the button "Undo". A deferred charge stays owed and counts toward the deposit. Above the charges, "Owes" adds "of which deferred: {amount}" when that amount is above 0. On the Check out tab, a patron who owes charges that are not deferred gets the notice "This patron owes {amount}. Take payment on the Fines tab, or defer the charges." The notice does not stop the checkout.
8. **Terminate.** The summary card gains the button "Terminate", shown for patrons who are not terminated. The dialog asks for the reason, "Deposit withdrawn" or "Rules broken".
   - **Deposit withdrawn:** the dialog shows the deposit, what the patron owes, and either "Hand back {deposit − owed}. The fines are paid from the deposit." or, when the patron owes more than the deposit, "Collect {owed − deposit}. The deposit pays the rest." The button is "Terminate".
   - **Rules broken:** the dialog says "The library keeps the deposit. The fines stay owed." The button is "Terminate".
   - While the patron has books on loan, the dialog says "Return the patron's {n} books first." and the button is disabled.
9. **A terminated patron** cannot borrow, renew a loan, place a reservation, or upgrade. Staff can still edit the patron's details, take payments, and waive charges. Renew membership lets the patron rejoin: the new term starts today, the patron pays the fee and the deposit again, and the termination ends.

## 3. The API and the rules

**Routes and fields.**

- `PatronType` and `NewPatronType` gain `deposit`, which is `null` when Koha holds none.
- `PatronRecord` gains `status`: the state (`active`, `suspended`, or `terminated`), the reason of a suspension (`expired` or `owes`), the amount owed, the deposit, and the date and reason of a termination. `PatronSummary` gains the state.
- The charges of `listPatronCharges` gain `deferred`. `getPatronFines` gains `deferredOwed`.
- The upgrade and renewal options of brief 029 gain the deposit difference.
- New: `POST` and `DELETE /api/v1/patrons/{id}/fines/charges/{chargeId}/deferral` (`deferCharge`, `undeferCharge`), answering 204.
- New: `POST /api/v1/patrons/{id}/termination` (`terminatePatron`) with `reason` (`deposit_withdrawn` or `rules_broken`) and `owed`, the amount that the dialog showed. It answers 200 with the payment state of brief 003 and the step at which it stopped (`null` when it finished).

| Case | Status | Code | Title / detail |
| --- | --- | --- | --- |
| A terminated patron tries to check out, renew a loan, reserve, or upgrade | 409 | `patrons.terminated` | "Patron terminated" / "This patron has been terminated." |
| A patron who owes at least the deposit tries to check out, renew a loan, or reserve | 409 | `patrons.owes_deposit` | "Owes the deposit" / "The patron owes {owed}, which is at least the deposit of {deposit}. Take payment first." |
| A charge that is already deferred, or not deferred | 409 | `fines.already_deferred`, `fines.not_deferred` | "Already deferred" / "This charge is already deferred." and "Not deferred" / "This charge is not deferred." |
| Terminate with books on loan | 409 | `patrons.books_on_loan` | "Books on loan" / "Return the patron's books first." |
| Terminate a patron who is already terminated | 409 | `patrons.terminated` | As above |
| The amount owed differs from `owed` | 409 | `patrons.owed_changed` | "The amount owed has changed" / "Check the new amounts." |
| A deposit that is not an amount from 0 to 99999.99 with at most two decimal places | 400 | `patron_types.invalid_deposit` | "Invalid deposit" / "The deposit must be an amount from 0 to 99999.99." |

`deferCharge` and `undeferCharge` answer `fines.charge_not_found` and `fines.already_settled` as `waiveCharge` does (brief 022).

**Koha operations.** Read: `GET /patrons` and `GET /patrons/{id}` with `x-koha-embed: account_balance, extended_attributes`, `GET /patron_categories`, `GET /patrons/{id}/account/debits/{id}`, and the patron's checkouts. Write: `POST /patron_categories` with `no_issues_charge`, `POST` and `DELETE` on `/patrons/{id}/extended_attributes`, and `POST /patrons/{id}/account/credits`.

**Rules the backend enforces:**

1. **The deposit** of a patron type is the category's `no_issues_charge`, and 0 when Koha holds none. `addPatronType` sends the deposit as `no_issues_charge`.
2. **The status.** A patron with the attribute `TERMINATED` is terminated. Otherwise the patron is suspended when the expiration date is before today (brief 028), or when Koha's `account_balance` is above 0 and at least the deposit of the patron's type. Otherwise the patron is active.
3. `checkOutBook`, `renewLoan`, `renewLoanByBarcode`, and `placeReservation` refuse a terminated patron with `patrons.terminated` and a patron who owes at least the deposit with `patrons.owes_deposit`, before they write to Koha. Their existing refusals for an expired membership stay.
4. `upgradeMembership` refuses a terminated patron with `patrons.terminated`.
5. **Deferral.** `deferCharge` adds the attribute `DEFERRED` with the charge number as its value. `undeferCharge` deletes every `DEFERRED` attribute with that value. A `DEFERRED` value that names a settled charge, or a charge of another patron, is ignored. `payFines` and `waiveCharge` delete the `DEFERRED` attributes of the charges that they settle, after Koha has settled them; a failure there is logged and changes neither the answer nor what staff see.
6. **Termination** first adds the attribute `TERMINATED` with the value "{today} withdrawn" or "{today} rules". For "deposit withdrawn" and an amount owed above 0, it then records a `PAYMENT` credit of the whole amount owed, as `payFines` does.
7. **The amount guard.** `terminatePatron` answers `patrons.owed_changed` and writes nothing when Koha's amount owed differs from `owed`, compared in cents.
8. **Rejoining.** For a terminated patron, `renewMembership` (brief 029) starts the new term today and changes the type at once. After the `PUT /patrons/{id}` of brief 029, rule 7, it deletes the attribute `TERMINATED`, and then records the payment.
9. **Deposit difference.** The upgrade and renewal options and answers carry the new deposit minus the current one. Minioasis records no deposit money in Koha.

**Patron data.** The status and the amounts are returned only on the routes above, and none of them is logged.

## 4. Decisions

1. **One deposit per patron type** (tundx, 2026-12-12, decision card), **stored as the category's checkout charge limit** (`no_issues_charge`). Reason: Koha then refuses a loan by itself when the patron owes more than the deposit (`Koha/Patron.pm`, `is_patron_inside_charge_limits`, at `v26.11.00`), and no other storage is needed. Koha's REST API sets it only when a category is created (`limitation.md`), so the deposit of an existing type is changed by the maintainer in Koha. Rule 3 covers the case "owes exactly the deposit", which Koha allows.
2. **The deposit is not recorded in Koha's account.** Reason: Koha's account holds what a patron owes, and a deposit is the library's debt to the patron. Consequence: every patron is taken to have paid their type's deposit, and the panels tell staff what to collect or hand back. The deposit difference at a type change is settled at the desk (tundx, 2026-12-12, decision card).
3. **Unpaid fines are paid from the deposit when it is withdrawn** (tundx, 2026-12-12, decision card).
4. **A terminated patron may rejoin by renewing** (tundx, 2026-12-12, decision card).
5. **Deferral marks a charge; it does not change what the patron may do** (tundx, 2026-12-12, decision card). The marker is the repeatable attribute `DEFERRED`, because Koha's REST API cannot change a charge after it is created.
6. **Termination is the attribute `TERMINATED`.** Reason: Koha's REST API cannot add a patron restriction (the test Koha answered 404 to `GET /patrons/1/restrictions` on 2026-12-12, and the contract has no such route). Consequence: Minioasis, not Koha, refuses services to a terminated patron (rule 3). The expiration date stays as it was.
7. **The attribute comes before the payment.** If the payment fails, the patron is terminated and staff use Pay on the Fines tab before they hand back money. The reverse order could record the fines as paid for a patron who stays active.
8. **The Patrons list reads the status in its one Koha request** with `account_balance` and `extended_attributes` embedded, which the test Koha answered on 2026-12-12, plus the list of patron types.

## 5. Failure and retry

| Action | Stopped at | What staff see | What staff do |
| --- | --- | --- | --- |
| Terminate | The attribute | The error of brief 001 and "Nothing was changed." | Try again. |
| Terminate | The payment | "The patron is terminated, but the fines could not be recorded as paid. Use Pay on the Fines tab before you hand back any money." | Pay, then hand back. |
| Rejoin | Deleting `TERMINATED` | "The membership was renewed, but the patron is still terminated. Tell the maintainer." | The maintainer deletes the attribute in Koha. |
| Defer or Undo | The attribute | The error of brief 001. | Try again. |

A repeated Terminate of a patron who is already terminated is refused by `patrons.terminated` and writes nothing.

## Acceptance
