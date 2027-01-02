- **Access:** Level 1
- **Last Updated:** 2027-01-02

# 063 — One English name for every patron

- **Status:** draft
- **Size:** normal. The feature writes to Koha, so it is not small. It is not risky, because every write is still the one Koha call of briefs 003 and 009, and staff can repeat it as those briefs say.
- **Changes data in Koha:** yes
- **Related:** It changes the names in briefs 003, 005, 006, 008, 009, 016, 017, 022, 023, 025, 027, 043, 049, 052, 061, and 062. Those briefs keep their words; this brief states the change, as brief 054 did for "ID".

## 1. Goal

Staff record the English name of a patron in one field, "English name", instead of in "First name" and "Last name". tundx asked for this on 2027-01-02. Staff then never have to decide which part of a name is the first name and which is the last name.

## 2. What staff do and see

1. **Add patron and the patron's page** have one required field, "English name", in the place of "First name" and "Last name". "Chinese name" stays as it is: a separate, optional field. An empty English name shows "This field is required." below the field.
2. **The advanced search on Patrons** has one field, "English name", in the place of "First name" and "Last name". It finds a patron when the English name contains every word that staff typed, in any order. The simple search does not change: "tan mei" still finds "Tan Mei Ling".
3. **The Patrons list and the title of the patron's page** write the English name without a comma: "Tan Mei Ling 陈美玲 (0123)" in the list, and "Tan Mei Ling 陈美玲" as the title. The summary card of the patron's page, the recent patrons on the home page, and the heading above an enlarged portrait change in the same way.
4. **Every other place that names a patron** keeps its form and shows the English name: "Tan Mei Ling (0123)". These places are the check-in pages, "Ready for pickup", History, the home page, the borrower of a copy, the pages Money and Telegram, and the questions on the patron's page that name the patron.
5. **A patron who was imported from the old system** already has the whole name in one part (decision 3). The page shows it unchanged in "English name", and staff can save the patron without typing another name.
6. **A patron who was added with a first name and a last name** shows the last name, a space, and the first name. "Mei Ling" and "Tan" show as "Tan Mei Ling", on every page. The next save of the patron's details stores that text, or what staff changed it to, as the one English name. A patron whom nobody saves keeps both parts in Koha and looks the same to staff.

## 3. The API and the rules

**API names.** The routes and status codes do not change. These names change in `contracts/minioasis.openapi.json`:

| Where | Old names | New name |
| --- | --- | --- |
| `NewPatron`, `PatronUpdate`, and `Patron` (required, a string) | `firstName`, `lastName` | `englishName` |
| `PatronRecord` and `PatronSummary` (required, a string or `null`) | `firstName`, `lastName` | `englishName` |
| `PatronAdvancedSearch` (a string or `null`) | `firstName`, `lastName` | `englishName` |
| Error code, 400 | `patrons.invalid_first_name`, `patrons.invalid_last_name` | `patrons.invalid_english_name` |

`englishName` takes the place of `firstName` in the order of the properties, so the backend checks it first, as it checks the first name today. In a request it has 1 to 255 characters after the white space around it is removed; in the advanced search it has at most 100, as the two old fields have. An answer may hold a longer name, when rule 2 joins two long parts.

The error `patrons.invalid_english_name` has the title "Invalid English name" and the detail "The English name must have from 1 to 255 characters."

The field `name` of `ReturnPerson`, `ReadyPatron`, `HistoryPatron`, `TelegramLinkPatron`, and the patron of brief 061's page Money keeps its name and type. Its description says "the English name (brief 063, rule 2)". In `ReturnPerson` and `ReadyPatron`, which allow no `null`, a patron without a name keeps an empty string, as today. The description of the patron search says that the order with a text is the English name, then the Koha number.

**Koha.** The operations do not change: create a patron (`POST /patrons`, write), update a patron (`PUT /patrons/{patron_id}`, write), and the reads that return a patron. The name is returned only to signed-in staff and is never logged, as before.

**Rules the backend enforces:**

1. Adding a patron sends the English name as `surname`, and sends no value for `firstname` or `preferred_name`. `[K]`, through the adapter that adds a patron, because that adapter today refuses an answer without a `firstname` after Koha has stored the patron.
2. Wherever Minioasis reads a patron's English name from Koha, it is `surname`, a space, and `firstname`. If Koha holds only one of them, the English name is that one. If Koha holds neither, it is `null`, or an empty string in the two schemas named above. This also applies to Koha's answer to an add, in which `firstname` is now `null`. A part that is empty or only white space counts as not held.
3. Updating a patron sends the English name as `surname`, and sends `firstname` and `preferred_name` as `null`, so that Koha keeps no old part. `[K]`, with a patron who holds both parts before the update.
4. In the advanced search, every word of `englishName` must be contained in `surname` or `firstname`, without regard to letter case. One word may be in `surname` and another in `firstname`. `[K]`, with a patron who holds both parts, and with one search by English name and ID together.
5. The simple search (brief 006, rule 2.4) and the order of a search with a text (brief 016, part 3, rule 3) do not change. They read `surname` and `firstname`, in that order, which is the order of the English name.

`[K]` marks a rule that a test Koha check shows (`TS-013`). An upgrade or a renewal of a membership still sends the stored `surname` unchanged and no `firstname`, so it changes no name.

## 4. Decisions

1. **One English name, without parts.** tundx decided this on 2027-01-02. It replaces the decision of 2026-12-04 in brief 003. The Chinese name stays separate, because tundx asked only about the English name, and staff search and read the two names separately.
2. **Koha's `surname` holds the whole name.** Koha requires `surname` and does not require `firstname`. Test Koha, 2027-01-02: a patron created with only the `surname` "ZZ063 Tan Mei Ling" was stored unchanged, with `firstname` and `preferred_name` `null`, and a search by two words of the name found it; an update that sent `firstname` and `preferred_name` as `null` removed both old values. The alternative, writing the whole name to `firstname`, is not possible, because Koha refuses a patron without a `surname`. Koha's setting `uppercasesurnames`, which is off by default, must stay off: when it is on, Koha turns the whole name into capital letters. This pull request adds the setting to `koha-config.md`.
3. **No program converts existing patrons.** The patron import of the migration package (UAT 9) writes the old system's whole name to `surname` and leaves `firstname` empty, so imported patrons already have the new form, and the package does not change. Only patrons who were added in Minioasis hold two parts, and rule 2 shows them correctly. A conversion would write to every such patron without any visible gain.
4. **The last name comes first when two parts are joined.** "Tan Mei Ling" is the usual order of a Chinese name in English letters, it is the order that the Patrons list shows now, and it is Koha's sort order, so a list of patrons with one-part names is in alphabetical order of what staff read. The alternative, "Mei Ling Tan", would list that patron under T. Consequence: the check-in pages, History, and the home page, which now show "Mei Ling Tan", show "Tan Mei Ling". A Western name added as "John" and "Smith" shows as "Smith John" until staff correct it once.
5. **Two public error codes become one new code.** This departs from `ER-003`, which never renames a published code. Reason: no brief has been transferred, and the frontend is the only client of the API. Briefs 015 and 054 did the same.
6. **The contract changes in the build pull request.** This departs from `docs/process.md`, section 2. Reason: with the changed contract in this pull request, CI would regenerate the frontend's API types, and the frontend would no longer compile. Consequence: on the build branch, the coordinator commits the contract change first, exactly as part 3 names it, as for brief 054, decision 7.
7. **This feature is built after brief 061.** The page Money of brief 061 also shows patron names, and its build is a pull request that is not merged yet. The build of this brief starts from the `master` that holds it, and applies rule 2 there too.

## 5. Failure and retry

Nothing changes from briefs 003 and 009. Each add and each save is one Koha call that stores the whole patron or stores nothing, and staff may repeat it as those briefs say.

## Acceptance
