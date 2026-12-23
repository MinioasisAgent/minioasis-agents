- **Access:** Level 1
- **Last Updated:** 2026-12-23

# 054 — "ID" in place of "IC" for every patron

- **Status:** draft
- **Size:** normal. The feature writes to Koha, because the patron's identity number moves to a new patron attribute, so it is not small. It is not risky, because every write is still the one Koha call of briefs 003 and 009, and nothing else about adding, editing, or finding a patron changes.
- **Changes data in Koha:** yes
- **Related:** It changes texts and API names of briefs 003, 005, 006, 009, 016, 017, and 025, and the attribute that brief 028, rule 4, leaves out. Those briefs keep their words; this brief states the change, as brief 046 did for "Check in".

## 1. Goal

Staff record any identity document of a patron, such as a Malaysian identity card or a passport, under one name: "ID". tundx asked for this on 2026-12-23, because not every patron is Malaysian. The field already accepts a passport number; only the word "IC" is Malaysian. The word changes on every screen, in the API, in the code, and in Koha.

## 2. What staff do and see

Nothing that staff do changes. The ID is still required, and its check is unchanged: after every space and hyphen is removed and the letters are made upper case, it has 1 to 32 characters, and each is an ASCII letter or digit (brief 003, part 3). Only these texts change. Any other staff text that says "IC" says "ID" too.

| Where | Old text | New text |
| --- | --- | --- |
| Label of the field on Add patron and on the patron's page | IC | ID |
| Box of the advanced search on Patrons | IC | ID |
| Search field on Patrons | Card number, name, IC or mobile | Card number, name, ID or mobile |
| Column of the Patrons list | Name, gender and IC | Name, gender and ID |
| Message below the field | The IC must have from 1 to 32 letters and digits. | The ID must have from 1 to 32 letters and digits. |
| Add patron, after a server failure or no usable answer | … search for the IC in Patrons. … | … search for the ID in Patrons. … |

## 3. The API and the rules

**API names.** The routes and status codes do not change. These names change in `contracts/minioasis.openapi.json`:

| Where | Old name | New name |
| --- | --- | --- |
| Field of `NewPatron`, `PatronUpdate`, `PatronRecord`, `PatronSummary`, and `PatronAdvancedSearch` | `ic` | `idNumber` |
| Error code, 400 | `patrons.invalid_ic` | `patrons.invalid_id_number` |
| Error code, 409 | `patrons.ic_already_registered` | `patrons.id_number_already_registered` |

**Error texts** in `backend/Minioasis.Api/Resources/errors.en.json`:

| Code | Title | Detail |
| --- | --- | --- |
| `patrons.invalid_id_number` | Invalid ID | The ID must have from 1 to 32 letters and digits. |
| `patrons.id_number_already_registered` | ID already registered | Another patron already has this ID. |

The texts of the contract that say "IC" say "ID", and the example "The IC must be 12 digits." becomes the detail above.

**Koha.** Minioasis keeps the ID in the patron attribute `IDNUMBER` in place of `IC`. These operations change only the attribute code: create a patron and update a patron (`POST /patrons`, `PUT /patrons/{patron_id}`, write), get a patron and search patrons (`GET /patrons/{patron_id}`, `GET /patrons`, read). The ID is returned only to signed-in staff and never logged, as before.

**Rules the backend enforces:**

1. Adding a patron sends the normalized ID as the attribute `IDNUMBER`, and no attribute `IC`. `[K]`
2. Reading a patron returns the value of `IDNUMBER` as `idNumber`. A patron with only an `IC` attribute has no ID, and `idNumber` is `null`.
3. Updating a patron writes the ID as `IDNUMBER` and keeps every other patron attribute unchanged, an old `IC` attribute included (brief 028, rule 4). `[K]`
4. The simple search (brief 006, rule 2.2) and the box "ID" of the advanced search (brief 025) match the attribute `IDNUMBER` only. `[K]`
5. Adding or updating a patron with an ID that another patron has returns 409 `patrons.id_number_already_registered`, and Koha stores nothing. `[K]`

`[K]` marks a rule that the test Koha checks show (`TS-013`). They need the type `IDNUMBER` in the test Koha first (part 4, decision 5).

## 4. Decisions

1. **The word is "ID".** tundx, 2026-12-23. The label is short, and in the form it stands beside "Card", so staff do not confuse the two.
2. **One field, without a kind of ID.** tundx chose this on a card, 2026-12-23. A field for the kind (identity card, passport, other) adds one more choice to every add, and staff rarely need it at the desk.
3. **The format does not change.** Passport and identity card numbers are letters and digits, so they already fit. An ID written with other marks, such as dots, is typed without them. The alternative, removing every mark that is not a letter or digit, is not taken: no real ID needs it, and it would make two different IDs, such as `A/123` and `A123`, the same.
4. **The rename reaches the API, the code, and Koha.** tundx chose this on a card, 2026-12-23. The code that tundx reviews then uses the word that staff see. The field is `idNumber` and not `id`, because `id` already names the patron number in every route. The Koha attribute is `IDNUMBER` and not `ID`, because whoever administers Koha could read `ID` as Koha's own patron number.
5. **No copy of the old values.** The old system's patrons are not yet in Koha. They are imported before deployment, and the import writes `IDNUMBER` (`koha-config.md`, section 4, and decision 7). tundx creates the type `IDNUMBER` in the test Koha and in the new Koha, "Unique identifier" ticked and "Repeatable" not ticked (`koha-config.md`, changed in this pull request). In the test Koha, the patrons made so far keep their `IC` attribute, which Minioasis no longer reads. Their ID shows as empty, and staff must type one before the patron's page saves, as for an imported patron without one (brief 017). A program that copies `IC` into `IDNUMBER` is not written, because it would serve only test data.
6. **The contract changes in the build pull request.** The check "the generated API types match the contract" (`.github/workflows/checks.yml`) would make the frontend fail to compile with the new names before the frontend uses them. The build changes the contract, the backend, and the frontend in one pull request.
7. **The import scripts change with the build.** The data migration plan and its script in the project files write `IDNUMBER:` in place of `IC:`.

## 5. Failure and retry

Nothing changes from briefs 003 and 009. Each add and each save is still one Koha call that stores the patron and its ID together or stores nothing, and staff may repeat it as those briefs say.

Order of deployment: the Koha type `IDNUMBER` must exist, as unique, before this build runs against a Koha. Only the unique type makes Koha refuse a second patron with the same ID. tundx creates it when setting up the new Koha (`koha-config.md`).

## Acceptance

