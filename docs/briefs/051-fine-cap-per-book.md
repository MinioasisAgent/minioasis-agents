- **Access:** Level 1
- **Last Updated:** 2026-12-21

# 051 — Each book's fine stops at the deposit per book

- **Status:** approved
- **Size:** normal. The feature changes a write to Koha and the amount of every late fine, so it is not small. It is not risky, because it adds one rule to a Koha write that already exists. A failed save can leave that write half done, but staff see it and can save again (part 5).
- **Changes data in Koha:** yes
- **Related briefs:** This brief changes brief 004 (the patron types page and the rules that Minioasis saves for a type), brief 030 (the deposit), brief 031, decision 6 (the fine stops at the copy's price), and brief 037, rule 4 (a late book that counts as lost), which itself replaced brief 031, rule 5. Brief 037 still decides that Koha alone calculates fines.

## 1. Goal

The late fine of each book stops growing at the deposit per book, which is the patron type's deposit divided by its book limit. For example, a type with a deposit of 60.00 and a book limit of 3 has a fine cap of 20.00, so the fine of each late book is at most 20.00, whatever the book costs. A type without a deposit has no cap, and the fine of each of its late books stops at the book's price.

## 2. What staff do and see

1. **The patron types page** (briefs 004 and 030) gains the column "Fine cap per book" after "Fine per day". The column shows the cap that Koha holds for the type, with two decimals, such as "20.00", or "None" when Koha holds no cap for the type.
2. **A cap that is not up to date.** When the cap that Koha holds differs from the cap of rule 1, the column adds, in yellow, "Change and save to set {cap of rule 1}", or "Change and save to remove" when rule 1 gives no cap. When the cap is up to date but the type's price limit (rule 2) is not, the column adds, in yellow, "Change and save to stop fines at the book's price" for a type without a cap, or "Change and save to stop fines at the cap" for a type with a cap. These lines appear for every type that existed before this brief, for a type whose save failed half-way, and for a type whose deposit the maintainer changed in Koha. For such a type, "Save" in the Change form is enabled although no field has changed, as an exception to `FE-007`.
3. **Add patron type and Change** keep their fields. Below each form is the line "The fine of each book stops at the deposit divided by the book limit." Each save sets the cap and the price limit together with the other limits. A type whose deposit is 0 has no cap, and its fines stop at the copy's price.
4. **Late fines.** From the first night after the save, Koha's nightly job raises the fine of each late book only up to the cap of the patron's type, whatever the copy costs. For a type without a cap, it raises the fine only up to the copy's price. The Fines tab, "Owes", the suspension of brief 030, and the payments of brief 022 show and use Koha's fine as they do today.
5. **A late book that counts as lost.** A late book shows "Lost" (brief 037, step 6) once its fine has stopped growing, which is when the fine has reached the type's cap, or, for a type without a cap, the copy's price.
6. **A change of the cap.** When staff change a type's book limit, or a patron changes type (brief 029), Koha uses the new cap from the next night for every book that the patron still has. A growing fine that is above a lower cap falls to the cap, and a growing fine that had stopped at a lower cap grows again up to a higher one. The fine of a returned book does not change.
7. **When Koha cannot be reached,** or a save fails, each page fails as it does today (brief 004, part 8).

## 3. The API and the rules

No route changes. In the first commit of the build, the contract changes as brief 015, decision 6, describes:

- `PatronType` gains four required properties after `finePerDay`: `fineCap`, a number or `null`, which is the cap that Koha holds (rule 3); `fineCapToSet`, a number or `null`, which is the cap of rule 1; `fineStopsAtPrice`, a boolean, which is the price limit that Koha holds (rule 3); and `fineStopsAtPriceToSet`, a boolean, which is the price limit of rule 2. In the 201 answer of `addPatronType`, `fineCap` and `fineCapToSet` are both the cap of rule 1 that the request sent, and `fineStopsAtPrice` and `fineStopsAtPriceToSet` are both the price limit that the request set.
- The descriptions of `addPatronType` and `setPatronTypeLimits` say that the save also sets the cap and the price limit of rule 2.
- The description of `Loan.lost` states rule 4.

There is no new error code. No patron data is added to any answer.

**Koha calls:** `addPatronType` and `setPatronTypeLimits` add the rules `overduefinescap` and `cap_fine_to_replacement_price` to the one `PUT /circulation_rules` (`setCirculationRules`, write) that they already send. `listPatronTypes` reads both rules from the `GET /circulation_rules` (`listCirculationRules`, read) that it already sends. For rule 4, `listPatronLoans` and `getTitle` also read `listCirculationRules`, and `getTitle` also reads the borrower's category with `GET /patrons/{id}` (`getPatron`, read), unless the operation already holds them.

**Rules the backend enforces** (each has a test):

1. **The cap of a type** is the deposit divided by the book limit, rounded up to whole cents. A type has a cap only when its deposit is above 0. For example, a deposit of 50 and a book limit of 3 give 16.67. The deposit is the category's `no_issues_charge` (brief 030, rule 1).
2. **The save.** `addPatronType` and `setPatronTypeLimits` send the cap as `overduefinescap` in the one `PUT /circulation_rules` of brief 004, part 3, for the type, all libraries, and all item types, using the book limit of the request. For a type without a cap, they send `overduefinescap` as `null`, which removes the type's own cap from Koha, so that the default rule, whose cap is empty, applies. In the same request they send the price limit as `cap_fine_to_replacement_price`: `1` for a type without a cap, so that Koha stops its fines at the copy's price, and `null` for a type with a cap, which removes the type's own price limit, so that the default rule, where "Cap fine at replacement price" is not ticked (`koha-config.md`), applies. `setPatronTypeLimits` takes the deposit from the patron categories that it already reads.
3. **The list.** `fineCap` is the value of `overduefinescap` in the type's own rule entry (brief 004, part 3), when it is a usable amount above 0, by the same test of the text as for the fine per day. Unlike the fine per day, it does not depend on `lengthunit` or `chargeperiod`, because Koha applies the cap whatever they hold. Otherwise `fineCap` is `null`. `fineCapToSet` is the cap of rule 1 with the book limit that Koha holds for the type, and `null` when the type has no cap or no usable book limit. `fineStopsAtPrice` is true when the type's own rule entry holds `cap_fine_to_replacement_price` as a true value, and false otherwise. `fineStopsAtPriceToSet` is true when the type's deposit is not above 0.
4. **A copy on loan counts as lost** when the `amount` of Koha's `UNRETURNED` overdue debit of that loan is equal to or above its limit. The limit is the cap that Koha holds for the patron's type (rule 3) when it is above 0, and otherwise the copy's price when it is above 0. When neither is above 0, the copy does not count as lost. This replaces brief 037, rule 4. Nothing is written to Koha.

**Test Koha check (`TS-013`).** The check saves the limits of the type `DEPCHECK` (deposit 50) with a book limit of 3, and reads back `overduefinescap` 16.67, no `cap_fine_to_replacement_price`, `fineCap` 16.67, `fineCapToSet` 16.67, and `fineStopsAtPrice` false. It then creates a type with a deposit of 0, writes a cap for it with `PUT /circulation_rules`, saves its limits through `setPatronTypeLimits`, and finds that its own `overduefinescap` is gone, its `cap_fine_to_replacement_price` is true, and `fineStopsAtPrice` is true. The check of brief 037 that creates a growing fine for a loan also shows rule 4: a copy priced above the cap counts as lost when the fine equals the cap, and not when it is one cent below; a copy priced below the cap does not count as lost when the fine equals its price. The test Koha cannot make a loan late (brief 031), so Koha's nightly job stopping at the cap is not seen there. That is "not proven", and it rests on Koha's source (decision 2).

## 4. Decisions

tundx asked on 2026-12-21 that the fine of each book be capped at the averaged deposit, for example 20.00 when the averaged deposit of each book is 20.00. tundx answered three decision cards on 2026-12-21 (decisions 1, 3, and 4), decided later that day that "Cap fine at replacement price" is not ticked (decision 7), and answered one more card on what then happens to a type without a deposit (decision 3). The agent decided the rest.

Evidence marked "Koha source" is from Koha's source at the tag `v26.11.00`.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. The averaged deposit is the type's deposit divided by its book limit. | Another average. | tundx's answer. A patron type holds one deposit and one book limit, and nothing else to average. |
| 2. Koha applies the cap, through its rule "Overdue fines cap" (`overduefinescap`) for each patron type. | Minioasis calculates or lowers fines itself. | Brief 037 made Koha the only place that calculates fines. Koha source: `C4/Overdues.pm`, `CalcFine`, lowers the fine to `overduefinescap` when that rule is above 0, and then to the copy's price when the rule "Cap fine at replacement price" (`cap_fine_to_replacement_price`) is on. `UpdateFine` adjusts the fine of a book still out each night, down as well as up. `Koha/CirculationRules.pm` allows both rules for one patron category, and `set_rule` deletes a rule when its value is `null`, which `limitation.md` also records from the test Koha (2026-12-04). A type without its own cap falls back to the default rule's cap, which stays empty. |
| 3. A type with a deposit of 0 has no cap, and its fine stops at the copy's price, because Minioasis sets "Cap fine at replacement price" for that type alone (rule 2). | No fine at all for such a type. Or a fine without any limit. | tundx's answers of 2026-12-21. Without a fine, a patron who paid no deposit could keep a book for ever, and brief 030 already suspends such a patron for any debt. Without a limit, the fine of a book never returned would grow for ever. Koha also treats a cap of 0 as no cap (Koha source, as in decision 2). |
| 4. A late book counts as lost when its fine stops growing: at the cap, or at the price for a type without a cap (rule 4). | It counts as lost only when its fine reaches the price, which a cap below the price would never allow. Or it counts as lost only when staff mark it lost (brief 039). | tundx's answer. "Lost" keeps its meaning from brief 031: the book has been out so long that its fine no longer grows. A copy without a price now counts as lost when its fine reaches the cap. A copy of a type without a cap and without a price never counts as lost by itself, and staff mark it lost (brief 039). |
| 5. Minioasis writes the cap only when staff save a type, and the page shows a type whose cap is not up to date (step 2). | A step at startup, or a job, that writes the cap of every type. Or the maintainer sets the caps in Koha by hand. | It keeps the one write path that brief 004 already has and tests. The marker also covers a failed save and a deposit that the maintainer changed in Koha, and Save is enabled for such a type, so staff need not change a field to repair it. After the transfer, the maintainer opens each marked type and saves it once. |
| 6. The cap is rounded up to whole cents. | Rounded down, or to the nearest cent. | When every book of a patron has reached the cap, the patron owes at least the deposit and is suspended (brief 030, rule 2), as with a deposit that divides exactly. With 50 and 3 books, three capped fines make 50.01. Rounded down, they would make 49.98, and the patron would not be suspended. |
| 7. A type with a cap has no price limit: the fine of each book stops at the cap, even when the book costs less. "Cap fine at replacement price" is not ticked in the default rule, and Minioasis removes it from a type with a cap (rule 2). | The fine stops at the lower of the cap and the copy's price. | tundx decided on 2026-12-21 that the box must not be ticked in the default rule. For example, with a deposit of 60.00 and a book limit of 3, the fine of a book that costs 10.00 stops at 20.00. A late fine can therefore be higher than the book's price. This replaces brief 031, decision 6. |

**`koha-config.md` and brief 037.** In the default rule, the overdue fines cap stays empty, because each patron type with a deposit has its own cap, and "Cap fine at replacement price" is not ticked (decision 7). `MaxFine` stays empty, because with a value a fine could stop below the cap, and the copy would never count as lost (rule 4). This replaces the reason of brief 037, decision 4.

**Not included:** a cap on the total of a patron's fines (Koha's `MaxFine` stays empty); a cap on other charges, such as a lost book's charge (brief 039); a warning in the Change form that a new book limit changes the fines of books still out.

## 5. Failure and retry

The cap travels in the one `PUT /circulation_rules` that brief 004 already sends. Koha stores the rules of that request one after another, without a transaction (Koha source: `Koha/CirculationRules.pm`, `set_rules`; brief 004, part 8). After a failure or a timeout, Koha can therefore hold the new book limit with the old cap, the old book limit with the new cap, or a cap and a price limit that do not belong together. Staff see the failure panel of brief 004, part 8, and the reloaded list then shows a cap or a price limit that is not up to date (step 2). Staff may save again, and a complete save repairs it. No other write changes.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
