- **Access:** Level 1
- **Last Updated:** 2026-12-21

# 051 — Each book's fine stops at the deposit per book

- **Status:** draft
- **Size:** normal. The feature changes a write to Koha and the amount of every late fine, so it is not small. It is not risky, because it adds one rule to a Koha write that already exists, that write either sets all the rules of a patron type or sets none, and staff can save again.
- **Changes data in Koha:** yes
- **Related briefs:** This brief changes brief 004 (the patron types page and the rules that Minioasis saves for a type), brief 030 (the deposit), and brief 037, rule 4 (a late book that counts as lost), which itself replaced brief 031, rule 5. Brief 037 still decides that Koha alone calculates fines.

## 1. Goal

The late fine of each book stops growing at the deposit per book: the patron type's deposit divided by its book limit. For example, a type with a deposit of 60.00 and a book limit of 3 has a fine cap of 20.00, so the fine of each late book is at most 20.00.

## 2. What staff do and see

1. **The patron types page** (briefs 004 and 030) gains the column "Fine cap" after "Fine per day". It shows the cap that Koha holds for the type with two decimals, such as "20.00", or "None" when the type has no cap. A type with a deposit shows "None" until staff save its limits once (decision 5).
2. **Add patron type and Change** keep their fields. Below each form is the line "The fine of each book stops at the deposit divided by the book limit." When staff save, the cap is set or changed with the other limits. A type whose deposit is 0 has no cap.
3. **Late fines.** From the next night, Koha raises the fine of each late book only up to the cap of the patron's type, and never above the copy's price (brief 031). The Fines tab, "Owes", the suspension of brief 030, and the payments of brief 022 show and use Koha's fine as they do today.
4. **A late book that counts as lost.** A late book shows "Lost" (brief 037, step 6) once its fine has stopped growing: when the fine has reached the type's cap, or the copy's price if that is lower.
5. **A change of the cap.** When staff change a type's book limit, or a patron changes type (brief 029), Koha uses the new cap from the next night for every book that the patron still has. A growing fine that is above a lower cap falls to the cap. A fine of a returned book does not change.
6. **When Koha cannot be reached,** or a save fails, each page fails as it does today (brief 004, part 8).

## 3. The API and the rules

No route changes. In the first commit of the build, the contract changes as brief 015, decision 6, describes:

- `PatronType` gains `fineCap`, a number or `null`, after `finePerDay`: the cap that Koha holds for the type (rule 3).
- The descriptions of `addPatronType` and `setPatronTypeLimits` say that the save also sets the cap of rule 1.
- The description of `Loan.lost` states rule 4.

No new error code. No patron data is involved beyond what `listPatronLoans` and `getTitle` already read.

**Koha calls:** `addPatronType` and `setPatronTypeLimits` add the rule `overduefinescap` to the one `PUT /circulation_rules` (write) that they already send. `listPatronTypes` reads it from the `GET /circulation_rules` that it already sends. The decision about lost books (rule 4) also reads the type's cap (read): the patron's category and the type's rules, unless the operation already holds them.

**Rules the backend enforces** (each has a test):

1. **The cap of a type** is the deposit divided by the book limit, rounded down to whole cents, and above 0 only when the deposit is above 0. For example, a deposit of 50 and a book limit of 3 give 16.66. The deposit is the category's `no_issues_charge` (brief 030, rule 1), and the book limit is the one in the request.
2. **The save.** `addPatronType` and `setPatronTypeLimits` send the cap as `overduefinescap` in the one `PUT /circulation_rules` of brief 004, part 3, for the type, all libraries, and all item types. When the cap is not above 0, they send `overduefinescap` as `null`, which removes the type's own cap from Koha, so that the default rule, whose cap is empty, applies. `setPatronTypeLimits` takes the deposit from the patron categories that it already reads.
3. **The list.** `fineCap` is the value of `overduefinescap` in the type's own rule entry, read in the same way as the fine per day (brief 004, part 3), when it is above 0. Otherwise it is `null`.
4. **A copy on loan counts as lost** when the `amount` of Koha's `UNRETURNED` overdue debit of that loan is equal to or above its limit. The limit is the lower of the copy's price and the cap of the patron's type (rule 3), counting only those that are above 0. When neither is above 0, the copy does not count as lost. This replaces brief 037, rule 4. Nothing is written to Koha.

**Test Koha check (`TS-013`).** The check saves the limits of the type `DEPCHECK` (deposit 50) with a book limit of 3 and reads back `overduefinescap` 16.66 and `fineCap` 16.66; it then saves a type with a deposit of 0 and finds no `overduefinescap` of its own. The check of brief 037 that creates a growing fine for a loan shows rule 4: a copy priced above the cap counts as lost once the fine equals the cap, and not one cent before. The test Koha cannot make a loan late (brief 031), so Koha's nightly job stopping at the cap is not seen there: it is "not proven", resting on Koha's source (decision 2).

## 4. Decisions

tundx asked on 2026-12-21 that the fine of each book be capped at the averaged deposit, for example 20.00 when the averaged deposit of each book is 20.00. The agent decided the rest, with tundx's answers to three questions (decisions 1, 3, and 4).

Evidence marked "Koha source" is from Koha's source at the tag `v26.11.00`.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. The averaged deposit is the type's deposit divided by its book limit. | Another average. | A patron type holds one deposit and one book limit, and nothing else to average. tundx confirmed it on a decision card. |
| 2. Koha applies the cap, through its rule "Overdue fines cap" (`overduefinescap`) for each patron type. | Minioasis calculates or lowers fines itself. | Brief 037 made Koha the only place that calculates fines. Koha source: `C4/Overdues.pm`, `CalcFine`, lowers the fine to `overduefinescap` when the rule is above 0, and then to the copy's price when "Cap fine at replacement price" is on; `UpdateFine` adjusts the fine of a book still out to the new amount each night, down as well as up; `Koha/CirculationRules.pm` lets this rule be set for one patron category. The default rule's cap stays empty (`koha-config.md`), so a type without its own rule has no cap. |
| 3. A type with a deposit of 0 has no cap. Its fine still stops at the copy's price. | No fine at all for such a type. | Without a fine, a patron who paid no deposit could keep a book for ever. Brief 030 already suspends such a patron for any debt. Koha also treats a cap of 0 as no cap (Koha source, as decision 2), so a cap of 0 could not stop fines anyway. tundx's answer on a decision card. |
| 4. A late book counts as lost when its fine stops growing, at the cap or the price, whichever is lower (rule 4). | It counts as lost only when its fine reaches the price, which a cap below the price would never allow; or only when staff mark it lost (brief 039). | "Lost" keeps its meaning from brief 031: the book has been out so long that its fine no longer grows. tundx's answer on a decision card. A copy without a price now counts as lost when its fine reaches the cap. |
| 5. Minioasis writes the cap when staff save a type's limits. The cap of an existing type is set the first time staff save it after the transfer. | A step at startup, or a job, that writes the cap of every type. | It keeps one write path, which brief 004 already has and tests. The patron types page shows "None" for a type with a deposit until it is saved, so staff can see which types still need it. The maintainer saves each such type once after the transfer. |
| 6. The cap is rounded down to whole cents. | Rounded to the nearest cent. | The caps of a patron's books together never exceed the deposit: 3 × 16.66 = 49.98, which is at most 50. |

**`koha-config.md`.** The build changes the row of the default rule: its overdue fines cap stays empty, because each patron type has its own cap, set by Minioasis, and a cap in the default rule would apply to every type without a deposit.

**Not included:** a cap on the total of a patron's fines (Koha's `MaxFine` stays empty, brief 037, decision 4); a cap on other charges, such as a lost book's charge (brief 039).

## 5. Failure and retry

The cap travels in the one `PUT /circulation_rules` that brief 004 already sends, which either sets every rule of the type or none. A failure, a timeout, and a repeated save are handled as brief 004, part 8, describes, and staff may save again. No other write changes.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
