- **Access:** Level 2
- **Last Updated:** 2026-12-15

# Limitations

This file records what Minioasis cannot do because of a system that it depends on. Each entry states the limitation, the evidence for it, the consequence for staff, and the decision that the maintainer took. The section "Accepted risks" at the end records what can go wrong because of such a system, where the maintainer decided that Minioasis takes no measure against it. Changing this file is a Level 2 change (`CLAUDE.md`, section 4, item 5), because `.github/CODEOWNERS` lists it.

Add an entry when a limitation of another system changes what Minioasis can offer. Remove an entry only when the limitation no longer exists, and name the evidence in the pull request.

## Koha

### A patron category cannot be changed or deleted through the REST API

**Limitation.** The REST API of Koha 26.11 can list patron categories and create a patron category. It has no route that changes a patron category and no route that deletes one. Koha's own staff interface can do both. The gap is in the REST API, and Minioasis reaches Koha only through the REST API.

**Evidence.** `contracts/official_koha_openapi.json` holds two operations for the path `/patron_categories`: `get` and `post`. It holds no path for a single patron category. Koha's public source code agrees: the file `api/v1/swagger/paths/patron_categories.yaml` holds only `listPatronCategories` and `addCategory`, both at the tag `v26.11.00` and on the development branch `main` (read on 2026-12-04). On the test Koha (Koha 26.11, 2026-12-04), `PUT /patron_categories/SPIKE` and `DELETE /patron_categories/SPIKE` both answered 404.

**Consequence.** A member type in Minioasis is a Koha patron category together with Koha circulation rules. The patron category holds the name, the enrolment fee, and the membership length of the member type. Since brief 030 the category also holds the deposit, as its checkout charge limit (`no_issues_charge`). Minioasis can therefore set these four values when a member type is created, and cannot change them afterwards. Minioasis also cannot delete a member type. The book limit, the loan length, the number of renewals, the length of a renewal, and the overdue fine per day are circulation rules, which the REST API can change at any time (`PUT /circulation_rules`), so this limitation does not affect them. Brief 004 (`docs/briefs/004-manage-member-types.md`) describes the capability.

**Decision (the maintainer, 2026-12-04).** The maintainer changes the name, the enrolment fee, or the membership length of an existing member type in Koha's staff interface, and deletes a member type there. Minioasis reads member types from Koha on every request, so it shows a changed value without any further step. The reason is that these values change rarely, and the alternatives, a Koha plugin that adds the missing routes or storage of member types in Minioasis, add software that must be maintained permanently. The consequence is that staff depend on the maintainer for these changes.

**When to review.** Review this entry when the project moves to a Koha version whose REST API can change or delete a patron category.

### Koha counts a membership only in calendar months

**Limitation.** Koha calculates a patron's expiration date from the patron category as a number of calendar months, or as a fixed date. It cannot count a membership in days.

**Evidence.** Koha's source at `v26.11.00`, `Koha/Patron/Category.pm`, `get_expiry_date`: the date is the start date plus `enrolmentperiod` months, or `enrolmentperioddate`.

**Consequence.** A month in Minioasis is 30 days and a year is 365 days (brief 028), so Minioasis calculates the expiration date itself and sends it to Koha. Koha's own renewal in its staff interface would use calendar months, so the maintainer does not renew patrons there.

**Decision (the maintainer, 2026-12-12).** Minioasis calculates every membership date (brief 028, decision 1).

**When to review.** Review this entry when Koha can count an enrolment period in days.

### The library calendar cannot be changed through the REST API

**Limitation.** The REST API of Koha 26.11 can read the days on which a library is closed, and cannot add or delete a holiday. Koha's own staff interface can do both.

**Evidence.** `contracts/official_koha_openapi.json` holds one operation for the calendar: `get` on `/libraries/{library_id}/closed_dates`, which answers a list of dates without names. Koha's bug 42311, "REST API CRUD endpoints for library calendar", proposes the missing routes; on 2026-12-15 its status was "Failed QA".

**Consequence.** Staff cannot manage holidays in Minioasis. Koha still applies the calendar that the maintainer keeps: it moves a due date that falls on a closed day at check-out and at renewal (`useDaysMode`, `koha-config.md`), and it skips closed days when it charges a fine at the return (`finesCalendar`). Minioasis's fine estimate reads the same closed days (brief 022). A holiday added after a loan does not move that loan's due date. The maintainer therefore moves those due dates with Koha's tool "Batch extend due dates" each time a holiday is added (`koha-config.md`); the tool changes only the due date and does not count as a renewal (Koha's source at `v26.11.00`, `tools/batch_extend_due_dates.pl`).

**Decision (the maintainer, 2026-12-15).** The maintainer enters holidays in Koha's calendar. Holidays in Minioasis wait until bug 42311 is resolved and pushed to Koha's main branch (`docs/ROADMAP.md`).

**When to review.** Review this entry when the project moves to a Koha version whose REST API can add and delete holidays.

### A patron restriction cannot be added through the REST API

**Limitation.** Koha's patron restrictions (debarments) block checkouts, renewals, and reservations in Koha itself. The REST API of Koha 26.11 can read whether a patron is restricted (`restricted`, read-only), and has no route that adds or removes a restriction.

**Evidence.** `contracts/official_koha_openapi.json` has no path for patron restrictions. On the test Koha (Koha 26.11, 2026-12-12), `GET /patrons/1/restrictions` answered 404.

**Consequence.** A terminated patron is marked with the patron attribute `TERMINATED`, and Minioasis, not Koha, refuses services to that patron (brief 030, decision 6).

**Decision (the maintainer, 2026-12-12).** Accepted with brief 030.

**When to review.** Review this entry when Koha's REST API can add a patron restriction.

## Accepted risks

An accepted risk is a fault that can occur because of a system that Minioasis depends on, and against which the maintainer decided to take no measure. Each entry states the risk, the evidence for it, the consequence for staff, the decision, and when to review it.

### Koha can save the same member twice when two add requests with the same IC arrive at the same moment right after Koha restarts

**Risk.** Add member (brief 003, `docs/briefs/003-add-member.md`) relies on Koha to refuse a second member with the same IC. Koha enforces this by a check in its program and not by a unique key in its database. In normal operation the check holds, also for requests that arrive at the same moment. In one narrow situation it can fail: two add requests with the same IC reach Koha at the same moment, and Koha's cache of system preferences is empty in that moment, which happens right after Koha restarts or after a system preference is changed. Koha then holds the same person twice, with two card numbers.

**Evidence.** Koha's source code at the tag `v26.11.00`:

- `Koha/REST/V1/Patrons.pm`, `add`: the patron and its attributes are stored in one database transaction.
- `Koha/Patron.pm`, `store` and `fixup_cardnumber`: when `autoMemberNum` is on, Koha reads the counter row `autoMemberNumValue` with `SELECT ... FOR UPDATE`. A second add waits at this point until the first add has committed.
- `Koha/Patron/Attribute.pm`, `store` and `unique_ok`: Koha counts the attributes with the same code and value and refuses the attribute when the count is above zero. The second add counts after the first has committed, so it finds the first member's IC and is refused.
- `installer/data/mysql/kohastructure.sql`, table `borrower_attributes`: the table has no unique key, so nothing but this count prevents a second row.
- `Koha/Patron.pm`, `store`, and `C4/Context.pm`, `preference`: before the second add waits, it asks for the preference `autoMemberNum`. Koha answers from its cache, and reads the database only when the cache holds no value. With the default transaction isolation level of MySQL and MariaDB (REPEATABLE READ), a transaction sees the data as it was at its first ordinary read. If that read happens before the wait, the second add's count does not see the first member's IC, and both adds succeed.

On the test Koha (Koha 26.11, 2026-12-04), four add requests with the same IC that were sent at the same moment, repeated 15 times, created exactly one member each time and were refused 45 times. The failing situation itself has not been reproduced, and the transaction isolation level of the test Koha's database has not been read.

**Consequence.** If it happens, staff see two successful adds for one person, or one success and one "Internal error" whose repeat also succeeds. Loans and fees could then be recorded on either record. The maintainer removes the second record in Koha's staff interface.

**Decision (the maintainer, 2026-12-04).** Minioasis takes no measure against this risk. The reason is that it needs a restart of Koha and two simultaneous requests for the same person, which is very unlikely in a library with one staff member at the desk, and that a duplicate is easy to remove. The alternatives were a guard in Minioasis that refuses a repeated IC for one minute, which would be lost when the backend restarts, and a unique key added to Koha's database, which would change Koha itself. The consequence is that a duplicate member remains possible, and that the maintainer must notice and remove it.

**When to review.** Review this entry when Minioasis is used by several staff members at the same time, when a duplicate member is found in Koha, or when the project moves to a Koha version that enforces unique attributes in its database.

### Koha can store one circulation rule twice when two saves for the same member type overlap

**Risk.** Manage member types (brief 004, `docs/briefs/004-manage-member-types.md`) writes the limits of a member type as Koha circulation rules. Koha stores each rule by looking for its row and then updating or inserting it, without a transaction or a lock. When two requests for the same member type run in Koha at the same moment, and the type has no rule rows yet, both can insert, and Koha then holds the same rule twice. This needs a member type without rules of its own, which is a new type, a type whose add failed, or a migrated type, and two requests that overlap: a save that passed the 10 second deadline while Koha still worked on it, followed at once by a second save, or two browser windows that save at the same moment.

**Evidence.** Koha's source code at the tag `v26.11.00`:

- `Koha/CirculationRules.pm`, `set_rule`: a search for the row, then an update or an insert, with no transaction and no lock.
- `installer/data/mysql/kohastructure.sql`, table `circulation_rules`: the unique key is `(branchcode, categorycode, itemtype, rule_name)`. Minioasis writes rules for all libraries and all item types, whose `branchcode` and `itemtype` are `NULL`, and a unique key does not compare `NULL` values, so it does not stop a second row.
- `Koha/REST/V1/CirculationRules.pm`, `list_rules`, returns the highest of the values of such rows, compared as text, and `get_effective_rule` takes one row.

On the test Koha (Koha 26.11, 2026-12-04), with the rules of the category `SPIKE` removed, 12 identical `PUT /circulation_rules` requests that were sent at the same moment stored a rule twice in two of eight rounds. Six requests at the same moment did not, in four rounds. With a rule stored twice, a later request answered 200, the list still showed the old value, and a second identical request changed nothing. A request that set the rule to `null` removed one row each time.

**Consequence.** A save in Minioasis answers as saved, the list can keep showing the old value, and it is not defined which of the two values Koha applies to a loan. Staff cannot repair it in Minioasis. The maintainer removes the second row in Koha.

**Decision (the maintainer, 2026-12-04).** Minioasis takes no measure in its code against this risk. After a failure, the screen tells staff to wait one minute before they save again, so that Koha has finished the first request. The reason is that the fault needs a slow Koha and a quick repeat on a member type without rules, in a library with one staff member at the desk, and that a lock in Minioasis could not see a request that Koha is still working on. The consequence is that a rule can be stored twice, and that the maintainer must then repair it in Koha.

**When to review.** Review this entry when Minioasis is used by several staff members at the same time, when a limit in Minioasis and the limit that Koha applies are found to differ, or when the project moves to a Koha version that stores circulation rules in a transaction or with a unique key that covers these rows.

### Koha marks its check-in routes as experimental

**Risk.** Return books (brief 008, `docs/briefs/008-return-books.md`) uses Koha's `POST /checkins`. Koha 26.11 marks every `/checkins` route "EXPERIMENTAL - DO NOT RELY on this, it is subject to change". A later Koha version may change the request or the answer.

**Evidence.** Koha's source at `v26.11.00`, `api/v1/swagger/paths/checkins.yaml`. Two behaviors that brief 008 relies on are known from Koha's source only (`Koha/REST/V1/Checkins.pm`), not yet from the test Koha: a refused return (`checkin_blocked`), and the message `hold_auto_filled`, which needs `HoldsAutoFill` on in the test Koha (`koha-config.md`).

**Consequence.** After a Koha upgrade, returning books may stop working. The test Koha checks of brief 008 would then fail before production is upgraded.

**Decision (the maintainer, 2026-12-03).** The maintainer moved the project to Koha 26.11 for this route, because Koha 26.05 has no REST route that returns a book. The alternatives were SIP2, a Koha plugin, and Koha's old check-in script.

**When to review.** Before every Koha upgrade, run the test Koha checks of brief 008 against the new version. Review this entry when Koha removes the "EXPERIMENTAL" mark.
