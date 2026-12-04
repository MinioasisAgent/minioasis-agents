- **Access:** Level 2
- **Last Updated:** 2026-12-04

# Limitations

This file records what Minioasis cannot do because of a system that it depends on. Each entry states the limitation, the evidence for it, the consequence for staff, and the decision that the maintainer took. Changing this file is a Level 2 change (`CLAUDE.md`, section 3, item 5), because `.github/CODEOWNERS` lists it.

Add an entry when a limitation of another system changes what Minioasis can offer. Remove an entry only when the limitation no longer exists, and name the evidence in the pull request.

## Koha

### A patron category cannot be changed or deleted through the REST API

**Limitation.** The REST API of Koha 26.11 can list patron categories and create a patron category. It has no route that changes a patron category and no route that deletes one. Koha's own staff interface can do both. The gap is in the REST API, and Minioasis reaches Koha only through the REST API.

**Evidence.** `contracts/official_koha_openapi.json` holds two operations for the path `/patron_categories`: `get` and `post`. It holds no path for a single patron category. Koha's public source code agrees: the file `api/v1/swagger/paths/patron_categories.yaml` holds only `listPatronCategories` and `addCategory`, both at the tag `v26.11.00` and on the development branch `main` (read on 2026-12-04). No request has been run against the test Koha for this entry.

**Consequence.** A member type in Minioasis is a Koha patron category together with Koha circulation rules. The patron category holds the name, the enrolment fee, and the membership length of the member type. Minioasis can therefore set these three values when a member type is created, and cannot change them afterwards. Minioasis also cannot delete a member type. The book limit, the loan length, and the number of renewals are circulation rules, which the REST API can change at any time (`PUT /circulation_rules`), so this limitation does not affect them.

**Decision (the maintainer, 2026-12-04).** The maintainer changes the name, the enrolment fee, or the membership length of an existing member type in Koha's staff interface, and deletes a member type there. Minioasis reads member types from Koha on every request, so it shows a changed value without any further step. The reason is that these values change rarely, and the alternatives, a Koha plugin that adds the missing routes or storage of member types in Minioasis, add software that must be maintained permanently. The consequence is that staff depend on the maintainer for these changes.

**When to review.** Review this entry when the project moves to a Koha version whose REST API can change or delete a patron category.
