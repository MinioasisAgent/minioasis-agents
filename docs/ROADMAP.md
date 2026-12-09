- **Access:** Level 1
- **Last Updated:** 2026-12-09

# Roadmap

Planned and completed work, in intended order. A row with a brief has the status of its brief: the `Status:` line at the top of the brief is the only place it is written (`docs/process.md`, section 2). A row without a brief is a proposal. Ideas deferred from a brief are added under "Ideas not yet scheduled".

**Product scope** (from `CLAUDE.md`): all the daily work of library staff, on top of Koha, so that staff never open Koha. Work that is not for library staff needs the scope changed first, as a Level 2 change to `CLAUDE.md`.

The order below is a proposal. The maintainer decides it.

| # | Work | Brief | Why / notes |
| --- | --- | --- | --- |
| — | Foundation (done) | none | Not a capability, so it has no brief. The solution, and the three projects with their test projects, as `AR-001` and `TS-004` describe, with xUnit v3 as the test framework. It added dependencies, so it was a Level 2 change. It added no behavior. |
| 001 | Get item | `docs/briefs/001-get-item.md` | Look up one Koha item by its item number. On 2026-11-23 the maintainer put the two shared parts into this brief: the API error contract (`ER-004` to `ER-007`, `ER-011`) and the Koha connection (`EX-004` to `EX-013`). |
| 002 | Staff access control | `docs/briefs/002-staff-access-control.md` | The backend validates the Cloudflare Access token that nginx passes on, and the staff member's email, as the second of the two boundaries (`FE-004`). Built on 2026-11-26. |
| — | Move the backend into `backend/` (done) | none | Not a capability. The solution, the projects, and their tests move, and every file that names their paths follows. It is a Level 2 change. The maintainer's decision, 2026-11-24. |
| — | Frontend foundation (done) | none | Not a capability. It creates `web/` with the tools of `FE-001` and the app shell of the maintainer's design, the frontend's checks and CI job, an example nginx configuration, and `contracts/minioasis.openapi.json` with the existing route and, on every route, the 401, the two 403 answers, and the masked 503 of brief 002. It adds the frontend's checks to `docs/process.md`, section 7, and how to run both components to `docs/running.md`. It is a Level 2 change; the maintainer accepted the plan on 2026-11-30. |
| 003 | Add member | `docs/briefs/003-add-member.md` | The first staff capability, the maintainer's choice of 2026-12-04: staff add a library member, Koha generates the card number, and staff then see the member's record. It is the first capability with a screen, and the first that writes to Koha. |
| 004 | Manage member types | `docs/briefs/004-manage-member-types.md` | The maintainer's goal of 2026-12-04: staff manage member types and their enrolment fees in Minioasis, so that only the maintainer uses Koha. A member type is a Koha patron category with its circulation rules. Koha 26.11 has routes that list and create a category and set circulation rules, and no route that renames or deletes a category (`limitation.md`). Staff see the types, add a type, and change its book limit, loan days, renewals, renewal days, and fine per day. It is built after brief 003. |
| 006 | Find member | `docs/briefs/006-find-member.md` | Staff find a member by card number, name, IC, or mobile number and open the member's page. It comes first among the member tasks that brief 003 deferred, because after a lost answer to an add, staff need it to see whether the member was added (brief 003, part 8). |
| 007 | Lend a book | `docs/briefs/007-lend-a-book.md` | The maintainer's choice of 2026-12-08. On the member's page, staff scan a book's barcode and Koha lends it; the page lists the member's current loans with due dates. No overrides: whatever Koha wants confirmed is refused. |
| 008 | Return books | `docs/briefs/008-return-books.md` | Staff return a book by scanning its barcode on a page of its own, and see the 20 most recent returns. A reserved book is set aside for its reader by Koha in the same return (`HoldsAutoFill`). Fines wait for a later brief (the maintainer, 2026-12-08). It needs Koha 26.11, because Koha 26.05 has no REST route that checks an item in. It is built after brief 007, lend books. |
| 009 | Edit member | `docs/briefs/009-edit-member.md` | Staff change a member's record, member type and IC included, from the member's page, with the add member form. The maintainer's choice of 2026-12-08. A change of member type charges no fee. |
| 012 | Cover photo of a title | `docs/briefs/012-cover-photo.md` | Staff add, replace, and remove one cover photo per title, and lists show its thumbnail. The maintainer's design of 2026-12-09: Minioasis's first own storage, a new project `Minioasis.Files` over the S3 protocol, and self-hosted Supabase Storage. It is built after "Find a book", which creates the title's page. |

## Ideas not yet scheduled

The maintainer orders these. None is approved.

- **Renew and delete a member, the final appearance of the member's page, and every payment other than the enrolment fee at the add (recording a payment later, showing what a member owes, fines, and renewal fees).** Deferred from brief 003. Brief 008 also leaves fines to this later work: showing, paying, and waiving the overdue fine that Koha charges on return. Finding a member is brief 006, and editing a member is brief 009.
- **A member's portrait.** The maintainer decided on 2026-12-04 that the portrait will be stored by the backend of Minioasis itself and not in Koha. The reason is that the maintainer plans a public-facing website, and a portrait that Minioasis holds can be used there with the greatest flexibility. The consequence is that Minioasis gets its first storage of its own, which it does not have today (`CLAUDE.md`, section 1). Brief 012 creates that storage for the covers of titles, and the portrait's brief reuses it. The maintainer's image rules of 2026-12-09 for portraits: a standard image of 480 × 640 pixels and a thumbnail of 120 × 160 pixels, both WebP, at quality 85 and 70, with target sizes of 50 KB and 5 KB and a maximum of twice the target, never enlarged, without metadata, and private. Each portrait is named by the member's Koha patron number, as the next entry requires. The portrait's brief must settle how a photo with another shape or a smaller size reaches 480 × 640 without enlarging it.
- **Stable identification of member data.** The maintainer decided on 2026-12-09 that Minioasis identifies every piece of data that belongs to a member by Koha's patron number, and never by the member's IC. This includes the member's portrait, which `Minioasis.Files` stores. The reason is that the IC is personal data that staff can change (brief 009, edit a member), so it must not name anything that is stored. The consequence is that a change of IC never requires renaming a stored file or updating a reference in another system.
- **A health endpoint,** for container and infrastructure monitoring.
- **Item lookup by barcode,** and item status, availability, and location. Deferred from brief 001.
- **Circulation and catalogue workflows,** for example renew, holds, item search, and record edits.
- **Overrides when lending** (deferred from brief 007): letting staff confirm a loan that Koha would allow with a confirmation, such as a book on loan to another member, a reserved book, or a member over the book limit.
- **Mutation testing,** to measure how strong the tests are. It needs a new tool, so it is Level 2.
