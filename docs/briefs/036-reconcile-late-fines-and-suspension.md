- **Access:** Level 1
- **Last Updated:** 2026-12-15

# 036 — Reconciliation of late fines and suspension

- **Status:** rejected. tundx decided on 2026-12-15 that Koha's nightly job `fines.pl` updates every late book's fine each night (brief 037). "Owes" then includes the fines of books still at home, so brief 030, rule 2, already suspends on them, and this brief is not needed.
- **Size:** normal. The feature writes nothing to Koha, so it is not risky. It is not small, because it decides who may borrow and adds reads of Koha to the patron's page, the Patrons list, and every check-out, renewal, and reservation.
- **Changes data in Koha:** no
- **Related:** brief 030 (deposit and status), brief 022 (the fine so far of late books), brief 031 (that fine stops at the copy's price), brief 016 (the Patrons list).

## 1. Goal

This brief reconciles two earlier rules: brief 022 writes a late fine into what the patron owes only at the return, and brief 030 suspends a patron only on what they owe. Together, they never suspended a patron for books still at home.

A patron is suspended when what they owe, together with the fines so far of the late books that they have not yet returned, reaches the deposit of their patron type. Staff can then no longer lend to such a patron, even though Koha writes the fines into the patron's account only when the books are returned.

## 2. What staff do and see

1. **The status.** A patron is suspended when the membership has expired, or when what the patron owes plus the fine so far of their late books (the total of the table "Late books not yet returned" on the Fines tab, brief 022) is above 0 and at least the deposit. This replaces brief 030, step 4, "Suspended", and rule 2. Expired still wins when both apply.
2. **The patron's page.** The row "Status" keeps "Suspended: owes {owed}, deposit {deposit}" when "Owes" alone reaches the deposit. When only the sum reaches it, the row shows "Suspended: owes {owed} and {late} so far for late books, deposit {deposit}" (yellow), where {late} is that amount: the fine the late books would bring if they were returned today.
3. **The Patrons list.** A patron suspended by step 1 has a yellow row and the status "Suspended", as in brief 030, step 6.
4. **Check out, renew, and reserve.** When "Owes" alone reaches the deposit, staff see the refusal `patrons.owes_deposit` of brief 030, unchanged. When only the sum reaches it, staff see "Late books reach the deposit" / "The patron owes {owed} and {late} so far for late books not yet returned, which together reach the deposit of {deposit}. Take the late books back and take payment first." Nothing is written to Koha.
5. **When the patron returns the late books,** Koha writes their fines into "Owes", the fine so far of late books falls to 0, and the status follows the sum again. Nothing else changes for staff.
6. **When Koha cannot be reached** for a read that the status needs, the patron's page, the Patrons list, check-out, renewal, and reservation fail as they do today when the patron's account cannot be read: staff see the error of brief 001 and try again.

## 3. The API and the rules

No route is added. `contracts/minioasis.openapi.json` changes as follows. The change is committed first on the build branch, from `/mnt/project-files/brief-036/contract-036.patch`, because it breaks the frontend's type check until the frontend follows it (brief 015, decision 6).

- `PatronStatus` gains `lateFinesSoFar`, the amount of rule 1, rounded to two decimal places, and `suspendedBecause` gains the value `late_books`.
- `checkOutBook`, `renewLoan`, `renewLoanByBarcode`, and `placeReservation` gain the 409 code `patrons.late_books_reach_deposit`, with the title and detail of step 4. Its detail has the placeholders `owed`, `late`, and `deposit`, each with two decimal places.

**Koha operations,** all reads: those of brief 030, rule 2, and those of the fine so far of brief 022, rule 7, and brief 031, rule 6. For the Patrons list, the backend reads the late loans of every patron on the page in one `GET /checkouts` request with `_per_page=-1`, `x-koha-embed: item` for the copy's price, and `q={"patron_id":{"-in":[...]},"due_date":{"<":"<start of today as an RFC 3339 date-time>"}}`, and then reads the fine rules once for each patron category on the page and the closed days once. Evidence: Koha's source at `v26.11.00` (`Koha/REST/V1/Checkouts.pm`, `list`, and `Koha/REST/Plugin/Query.pm`) passes `q` to the search and allows `-in` and `<`; on the test Koha on 2026-12-15, the same filter on returned loans selected the right rows, and a plain date answered 400. Without `_per_page=-1`, Koha answers only 20 loans. The build's test Koha check lends books to two patrons and filters with a cut-off after their due dates, because the test Koha cannot make a loan late (brief 031). No patron data is logged.

**Rules the backend enforces:**

1. **The fine so far of late books** of a patron is the sum, over the patron's loans due before today, of the fine that Koha would charge if the book were returned today, computed exactly as `getPatronFines` computes its total (brief 022, rule 7, and brief 031, rule 6). It is 0 when no loan is late.
2. **The status.** A patron with the attribute `TERMINATED` is terminated. Otherwise the patron is suspended with the reason `expired` when the expiration date is before today; otherwise with the reason `owes` when `owed` is above 0 and at least the deposit; otherwise with the reason `late_books` when `owed` plus the fine so far of late books is above 0 and at least the deposit. Otherwise the patron is active. `getPatron` and `searchPatrons` use this rule.
3. `checkOutBook`, `renewLoan`, `renewLoanByBarcode`, and `placeReservation` refuse a patron suspended with the reason `owes` with `patrons.owes_deposit`, and a patron suspended with the reason `late_books` with `patrons.late_books_reach_deposit`, before they write to Koha. The refusal of a terminated patron and of an expired membership stays as it is.
4. The fine so far of late books is computed when the request arrives. Minioasis stores nothing.

## 4. Decisions

1. **The fine so far of late books counts towards the deposit** (tundx, 2026-12-15, in the thread "Add library holidays"). Reason: a patron who keeps books long past their due date must be suspended before the books come back, and Koha writes a fine into the patron's account only at the return (brief 022, decision 6). A nightly job that writes fines every night was the alternative; it would undo the choice of 2026-12-11 and change briefs 022, 030, and 031.
2. **Koha's own check-out block stays as it is.** Koha refuses a loan when the charged balance is above the category's checkout charge limit (brief 030, decision 1), and it does not know the fine so far of late books. Minioasis's refusal of rule 3 comes first, so staff see Minioasis's reason.
3. **Two codes, not one,** so that the text staff see names the late books only when they are the reason.
4. **A failed read now stops more.** Today a failed read of the fine rules, the closed days, or `FinesIncludeGracePeriod` only makes the Fines amounts "Not available". After this brief, for a patron with a late loan, it also fails the patron's page, the Patrons list page, check-out, renewal, and reservation (step 6). Reason: a status that ignored the late books would let a suspended patron borrow. Return books still works.
5. **The rule depends on Koha's nightly job `fines.pl` not running** (`koha-config.md`). If it ran, a late book's fine would be counted once in what the patron owes and once in the fine so far of late books, and the patron would be suspended at about half the deposit.
6. **Left out:** the Check out tab's notice of brief 030, step 7, does not mention late books, because the refusal of step 4 already names them.

## Acceptance
