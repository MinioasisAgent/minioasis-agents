- **Access:** Level 1
- **Last Updated:** 2026-12-10

# 015 — Layout, and the word "patron"

- **Status:** approved
- **Size:** normal. No Koha call changes, so the feature is not risky. It is not small, because it renames every route and screen of five built features, and a missed rename breaks one of them.
- **Changes data in Koha:** no
- **Related:** The demo that tundx approved on 2026-12-10 shows the result. This brief changes the wording, addresses, and routes of briefs 003, 004, 006, 007, 008, 009, 013, and 014. Step 6 also replaces how forms check their fields: brief 005, part 2, steps 1 to 5, and the form checks that brief 009, step 4, brief 013, step 5, and brief 014, steps 2 and 4, take from it. `FE-007` and `FE-008` change in the same pull request.

## 1. Goal

Staff see more on one screen, can resize or close the sidebar, and read the library's own word, "patron", everywhere.

## 2. What staff do and see

1. **The sidebar** is 248 pixels wide at first. Staff can drag its right edge to any width from 180 to 400 pixels. A button at the left of the header closes the sidebar completely, and the same button opens it again. While the sidebar is closed, the page uses the whole width of the window. The browser remembers the width and whether the sidebar is closed, so that both survive a reload.
2. **Pages use the whole width** of the area beside the sidebar. Forms place their fields in as many columns as fit, each at least 190 pixels wide. Only a barcode field keeps a fixed width of 320 pixels. Tables fill the width. A table row has 6 pixels of space above and below its text, and a thumbnail in a row is at most 40 pixels high.
3. **"Patron" replaces "member"** in every text that staff see, including the sidebar, page titles, labels, table headings, messages, and the error texts that the backend sends. "Membership" stays, because a patron has a membership. Examples: the sidebar group "Members" becomes "Patrons", with "Find patron" and "Add patron"; "Member types" becomes "Patron types"; the field "Member type" becomes "Patron type"; the column "Member" of Recent returns becomes "Patron"; "Member not found" becomes "Patron not found". Labels use sentence case, so "Date Enrolled" becomes "Date enrolled" and "Expiry Date" becomes "Expiry date".
4. **"Lend a book" becomes "Check out".** In every text that staff see, "lend" becomes "check out" and "lent" becomes "checked out"; "on loan" stays. The section is titled "Check out", and its button says "Check out". "Lending…" becomes "Checking out…". "Lent: {title} ({barcode}), due {due date}." becomes "Checked out: {title} ({barcode}), due {due date}." Brief 007, step 7, becomes "The book may have been checked out. Check Books on loan below, or scan it again: if it was checked out, Minioasis says so." The detail of `loans.not_for_loan` begins "This book cannot be checked out".
5. **Page addresses change:** `/members` becomes `/patrons`, `/members/new` becomes `/patrons/new`, `/members/{id}` becomes `/patrons/{id}`, `/members/{id}/edit` becomes `/patrons/{id}/edit`, and `/member-types` becomes `/patron-types`. An old address shows the "Not found" page.
6. **Every form that adds or changes a record follows the new `FE-007`:** Add patron, Edit patron, the patron type forms, Add title, Edit title, a copy's edit row, and Add a copy. Each field is checked as staff change it. The save button is enabled only when the form is valid, and on an edit form only when a field has changed. Beside a disabled button, the line of `FE-007` says why, with the texts that the rule gives. An edit form tints each changed field; its existing "Cancel" stays and restores the saved values. Check out and Return books keep an enabled button, as `FE-007` says.

## 3. The API and the rules

Every route keeps its behavior, its rules, and its statuses. Only names change.

| Old route | New route | Old operation | New operation |
| --- | --- | --- | --- |
| `POST /api/v1/members` | `POST /api/v1/patrons` | `addMember` | `addPatron` |
| `GET /api/v1/members/{id}` | `GET /api/v1/patrons/{id}` | `getMember` | `getPatron` |
| `PUT /api/v1/members/{id}` | `PUT /api/v1/patrons/{id}` | `updateMember` | `updatePatron` |
| `POST /api/v1/members/search` | `POST /api/v1/patrons/search` | `searchMembers` | `searchPatrons` |
| `GET /api/v1/members/{id}/loans` | `GET /api/v1/patrons/{id}/loans` | `listMemberLoans` | `listPatronLoans` |
| `POST /api/v1/members/{id}/loans` | `POST /api/v1/patrons/{id}/loans` | `lendBook` | `checkOutBook` |
| `GET /api/v1/member-types` | `GET /api/v1/patron-types` | `listMemberTypes` | `listPatronTypes` |
| `POST /api/v1/member-types` | `POST /api/v1/patron-types` | `addMemberType` | `addPatronType` |
| `PUT /api/v1/member-types/{id}/limits` | `PUT /api/v1/patron-types/{id}/limits` | `setMemberTypeLimits` | `setPatronTypeLimits` |
| `GET /api/v1/member-groups` | `GET /api/v1/patron-groups` | `listMemberGroups` | `listPatronGroups` |

**Names inside the contract.** In every schema name, JSON field, and public error code, "member" becomes "patron" and "Member" becomes "Patron"; "membership" stays. Examples: the schema `MemberSummary` becomes `PatronSummary`, the field `memberTypeName` becomes `patronTypeName`, the field `member` of a return becomes `patron`, the code `members.not_found` becomes `patrons.not_found`, `member_types.name_taken` becomes `patron_types.name_taken`, and `loans.member_expired` becomes `loans.patron_expired`. `membershipMonths` keeps its name.

**Names inside the code.** Both components rename their types, files, folders, and tests in the same way, such as `Minioasis.Application/Members` to `Minioasis.Application/Patrons`. Log wording follows. Four generated Koha clients name a serializer class in `Minioasis.Koha.Members`. They are regenerated with the new class name in `SerializerOptionsMethod` (`EX-003`), never edited by hand, and `docs/running.md` shows the new commands.

**Rules the backend enforces:**

1. An old route answers 404, as any unknown route does. No old route forwards to a new one.
2. Each renamed route passes the tests of its brief, with the new names.

## 4. Decisions

1. **"Patron" in the screen, the code, and the API** (tundx, 2026-12-10, decision card). Reason: the library's staff and the old system say "patron", and one word in every layer avoids translation between them. Consequence: the routes, operations, fields, and error codes change. No client except this frontend uses the API, so nothing outside the repository changes.
2. **No forwarding from old routes or addresses.** Minioasis is not yet in production, so no bookmark or other client depends on them. The `ready/` branches that wait for transfer hold the old names; the transfer of this brief's own `ready/` branch brings the new names to production.
3. **The sidebar closes completely** (tundx, 2026-12-10), rather than shrinking to a strip of icons. The width and the closed state are kept in the browser's local storage, as the theme already is.
4. **Full width and compact rows** (tundx, 2026-12-10, decision card). Text keeps its size; the browser's zoom still changes it.
5. **Save buttons follow the new `FE-007`** (tundx, 2026-12-10, decision card "every form"). It replaces the rule of 2026-12-08 that no button is ever disabled. Barcode forms keep an enabled button (tundx, 2026-12-10, decision card).
6. **The contract is changed at the start of each build, not in the briefs' pull request.** This departs from `docs/process.md`, section 2. Reason: a rename or a changed shape in `contracts/minioasis.openapi.json` regenerates `web/src/api/generated/schema.ts`, and the frontend then no longer compiles until its code changes, so CI would fail on a pull request of briefs. Consequence: briefs 015, 016, 017, 018, 019, and 010 each name every route, field, and code that they add or change. On each build branch, the coordinator commits the contract change first, exactly as the brief names it, and the coders then build from it as `docs/process.md`, section 3, says. The build pull request holds the contract, the generated types, and the code together.

Out of scope: any new behavior of a page. Briefs 016 to 019 and 010 add it.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
