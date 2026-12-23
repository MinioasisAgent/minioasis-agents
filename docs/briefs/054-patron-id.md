- **Access:** Level 1
- **Last Updated:** 2026-12-23

# 054 — "ID" in place of "IC" for every patron

- **Status:** approved
- **Size:** normal. The feature writes to Koha, because the patron's ID moves to a new patron attribute, so it is not small. It is not risky, because every write is still the one Koha call of briefs 003 and 009, and nothing else about adding, editing, or finding a patron changes.
- **Changes data in Koha:** yes
- **Related:** It changes texts and API names of briefs 003, 005, 006, 009, 016, 017, and 025, and the attribute that brief 028, rule 4, leaves out. Those briefs keep their words; this brief states the change, as brief 046 did for "Check in".

## 1. Goal

Staff record the number of any identity document of a patron, such as a Malaysian identity card or a passport, as the patron's "ID". tundx asked for this on 2026-12-23, because not every patron is Malaysian. The field already accepts a passport number; only the word "IC" is Malaysian. The word changes on every screen, in the API, in the code, and in Koha.

## 2. What staff do and see

Nothing that staff do changes. The ID is still required, and its check is unchanged: after every space and hyphen is removed and the letters are made upper case, it has 1 to 32 characters, and each is an ASCII letter or digit (brief 003, part 3). Only these texts change:

| Where | Old text | New text |
| --- | --- | --- |
| Label of the field on Add patron, on the patron's page, and in the advanced search on Patrons | IC | ID |
| Search field on Patrons | Card number, name, IC or mobile | Card number, name, ID or mobile |
| Column of the Patrons list | Name, gender and IC | Name, gender and ID |
| Message below the field | The IC must have from 1 to 32 letters and digits. | The ID must have from 1 to 32 letters and digits. |
| Add patron, after a server failure or no usable answer | … search for the IC in Patrons. … | … search for the ID in Patrons. … |

## 3. The API and the rules

**API names.** The routes and status codes do not change. These names change in `contracts/minioasis.openapi.json`, and the frontend uses the new codes where it recognises them:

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

Every description in the contract that says "IC" says "ID", and the example "The IC must be 12 digits." becomes the detail above.

**Koha.** Minioasis keeps the ID in the patron attribute `IDNUMBER` in place of `IC`. Only the attribute code changes in these operations:

- Write: create a patron (`POST /patrons`) and update a patron (`PUT /patrons/{patron_id}`).
- Read: get a patron (`GET /patrons/{patron_id}`) and search patrons (`GET /patrons`).

The ID is returned only to signed-in staff and is never logged, as before.

**Rules the backend enforces:**

1. Adding a patron sends the normalized ID as the attribute `IDNUMBER`, and no attribute `IC`. `[K]`
2. Reading a patron returns the value of `IDNUMBER` as `idNumber`. A patron with only an `IC` attribute has no ID, and `idNumber` is `null`.
3. Updating a patron writes the ID as `IDNUMBER` and keeps every other patron attribute unchanged, an old `IC` attribute included (brief 028, rule 4). `[K]`, with a patron that holds an `IC` attribute before the update.
4. The simple search (brief 006, rule 2.2) and the field "ID" of the advanced search (brief 025) match the attribute `IDNUMBER` only. `[K]`
5. Adding or updating a patron with an ID that another patron has returns 409 `patrons.id_number_already_registered`, and Koha stores nothing. `[K]`

`[K]` marks a rule that a test Koha check shows (`TS-013`). The build changes every test Koha check that creates a patron with the attribute `IC`, and the list of attribute types in `docs/running.md`. The checks need the type `IDNUMBER` in the test Koha first (decision 6).

## 4. Decisions

1. **The word is "ID".** tundx chose it on 2026-12-23. It is the word that staff use for any identity document.
2. **One field, without a kind of ID.** tundx chose this on a card on 2026-12-23. A field for the kind (identity card, passport, other) adds one more choice to every add, and staff rarely need it at the desk.
3. **The format does not change.** Passport and identity card numbers are letters and digits, so they already fit. Staff type an ID that is written with other marks, such as dots, without them. The alternative, removing every mark that is not a letter or digit, is not taken: no real ID needs it, and it would make two different IDs, such as `A/123` and `A123`, the same.
4. **The rename reaches the API, the code, and Koha.** tundx chose this on a card on 2026-12-23. The code that tundx reviews then uses the word that staff see. The field is `idNumber` and not `id`, because `id` already names the patron number in every route. The Koha attribute is `IDNUMBER` and not `ID`, because whoever administers Koha could read `ID` as Koha's own patron number.
5. **Two public error codes are renamed.** This departs from `ER-003`, which never renames a published code. Reason: no brief has been transferred, and the frontend is the only client of the API, so the rename breaks no client that this repository does not change. Brief 015 renamed codes for the same reason.
6. **No program copies the old values.** tundx creates the type `IDNUMBER` in the test Koha and in the production Koha, with "Unique identifier" ticked and "Repeatable" not ticked (`koha-config.md`, changed in a separate pull request, because it needs GoldBeluga's review). The old system's patrons are not yet in the production Koha; the import writes `IDNUMBER` (decision 8). In the test Koha, a patron that already exists keeps its `IC` attribute, which Minioasis no longer reads. Its ID shows as empty, and staff must type one before the patron's page saves, as for an imported patron without one (brief 017). If tundx has imported old patrons into the test Koha for practice, tundx imports them again with the changed script, with "Overwrite" and "Replace all patron attributes". A program that copies `IC` into `IDNUMBER` is not written, because it would serve only test data.
7. **The contract changes in the build pull request.** This departs from `docs/process.md`, section 2. Reason: if this pull request changed the contract, the check "the generated API types match the contract" (`.github/workflows/checks.yml`) would regenerate the frontend's API types with the new names, the frontend would no longer compile, and CI would fail. Consequence: on the build branch, the coordinator commits the contract change first, exactly as part 3 names it, and the coders then build from it, as for brief 015, decision 6.
8. **The coordinator changes the import files.** The data migration plan, its script, and its CSV template are in the project files, outside the repository. The coordinator changes `IC:` to `IDNUMBER:` in them during the build.

## 5. Failure and retry

Nothing changes from briefs 003 and 009. Each add and each save is still one Koha call that stores the patron and its ID together or stores nothing, and staff may repeat it as those briefs say.

Order of deployment: the Koha type `IDNUMBER` must exist, as unique, before this build runs against a Koha, because only the unique type makes Koha refuse a second patron with the same ID. Every version of Minioasis before this build uses the type `IC`, so a Koha keeps `IC` until this build runs against it (`koha-config.md`).

## Acceptance

