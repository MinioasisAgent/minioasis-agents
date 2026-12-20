- **Access:** Level 1
- **Last Updated:** 2026-12-19

# 006 — Find member

- **Status:** built
- **Size:** small — it only reads from Koha, adds one route and one page, and changes no data.
- **Changes data in Koha:** no
- **Related:** `docs/briefs/003-add-member.md`, which this brief changes in one place: the message after a failed add (this brief, part 2, step 9). `docs/briefs/001-get-item.md` (the Koha connection and the API error contract), `docs/briefs/002-staff-access-control.md` (who may call the API).

## 1. Goal

Staff can find a library member by card number, name, IC, or mobile number, and open the member's page, so that they never need Koha to look a member up.

## 2. What staff do and see

1. Staff choose "Find member" in the sidebar, in the group "Members", above "Add member". The page, at the address `/members`, shows one text box labelled "Card number, name, IC, or mobile" with the keyboard focus, and a "Search" button. Pressing Enter in the box is the same as choosing "Search".
2. **The box is empty,** or holds only spaces. The page sends nothing and shows below the box: "Type a card number, name, IC, or mobile number." The "Search" button is never disabled.
3. **Members match.** The page shows a table, in the order of the answer, with these columns: Card number, Name, Chinese name, IC, Mobile, Member type, Expiry date. The card number is shown as brief 003, part 2, step 8, says (`123` as `0123`). Name is the first name, a space, and the last name. The expiry date is shown as `YYYY-MM-DD`; for an expired member it is followed by a mark "Expired". A value that Koha does not hold is shown as a dash. Choosing a row opens the member's page, `/members/{id}` (brief 003).
4. **More than 50 members match.** Above the table: "Showing the first 50 of N members. Type more to narrow the search.", with N the number of all matches.
5. **No member matches.** In place of the table: "No member matches this search."
6. **The text is not valid** (part 3). The page shows the title and the detail of the answer below the box.
7. **A failure.** The page shows it as brief 003, part 2, step 9, describes it, and a "Try again" button that sends the same search again.
8. **Back.** When staff go back from a member's page with the browser's Back button, the page shows the same text in the box and the result of that search again. The search text is never part of the page's address (part 4).
9. **The message after a failed add changes** (brief 003, part 2, step 7). After a server failure, or no usable answer, after "Add member", the text below the failure becomes: "The member may have been added. Before you choose Add member again, search for the IC in Find member. If the member is listed, the add worked: do not add again, and tell the maintainer to check the enrolment fee. If not, choose Add member again."
10. When the sign-in has ended, the rule of `FE-004` applies, as on every page.

## 3. The API and the rules

| Method | Route | Success | Operation in `contracts/minioasis.openapi.json` |
| --- | --- | --- | --- |
| POST | `/api/v1/members/search` | 200 | `searchMembers` |

The request is a JSON object with one field, `text`. The answer holds `total`, the number of all matching members, and `members`, at most 50 of them, each with its Koha number, card number, first name, last name, Chinese name, IC, mobile number, member type name, expiry date, and whether it has expired. The fields and their types are written only in the contract.

| Situation | HTTP status | Public code | Title / detail shown to staff |
| --- | --- | --- | --- |
| The content type is not `application/json`, the body is not a JSON object, or `text` is missing or not a string | 400 | `invalid_request` | "Invalid request" / "The request is not in the form that Minioasis expects." |
| The text, without the white space around it, is empty or longer than 100 characters | 400 | `members.invalid_search` | "Invalid search" / "Type from 1 to 100 characters." |
| Koha fails, times out, or cannot be reached | as brief 001 | as brief 001 | as brief 001 (masked, with the trace identifier) |

**Koha operations, both reads:** `GET /patron_categories`, then one `GET /patrons` with a `q` query, `x-koha-embed: extended_attributes`, `_per_page=50`, and the order. The number of all matches is Koha's `X-Total-Count` header. Each call has its own deadline of 10 seconds (brief 001).

**Patron data.** The answer returns names, IC, and mobile numbers of up to 50 members, only to signed-in staff (brief 002). No log line holds the search text or any field of a member. The URL of the call to Koha holds the search text, so it is not logged either.

**Rules the backend enforces:**

1. White space around the text is removed first, as brief 003, part 3, defines white space and a character. The result must have 1 to 100 characters, or the answer is 400 `members.invalid_search`, without a call to Koha.
2. A member matches when at least one of these holds:
   1. the text is ASCII digits only, and the card number equals the text without its leading zeros, so `0219` finds card `219`;
   2. the IC equals the text after every space (U+0020) and hyphen (U+002D) in it is removed, without regard to letter case, so `900101-01-1234` finds the IC `900101011234`;
   3. the mobile number (Koha's `phone`, brief 003) contains the text;
   4. the text is split into words at white space, and every word is contained in the first name, the last name, or the Chinese name, without regard to letter case. Each word may be in a different one of the three, so `tan mei` finds Tan Mei Ling.
3. A patron whose patron category has the category type "Staff" is never returned, so the maintainer's service account never shows (brief 004 uses the same test).
4. The members are ordered by last name, then first name, then Koha number. At most the first 50 are returned; `total` counts all.
5. `expired` is Koha's own `expired` value of the patron.
6. The member type name is the name of the member's patron category, from the same list as brief 004. A category without a name in Koha gives its code.
7. When Koha fails, times out, or cannot be reached, the answer is brief 001's masked failure, and nothing is returned in part.

The test Koha check (`TS-013`) shows rules 2 to 5 against the test Koha: one member found by each of the four ways, a member without an IC found by name, and the service account never returned.

## 4. Decisions

| Decision | Instead of | Why |
| --- | --- | --- |
| One text box for card number, name, IC, and mobile. Always a list, even for one match. A page of its own in the sidebar. Expired members listed with a mark. | A box per field; opening the member at once; a search bar on every page; hiding expired members. | tundx, 2026-12-08, on four question cards. |
| The search is a POST with the text in the body, and the page keeps the text out of its address. | `GET /api/v1/members?q=…`, the usual form of a search. | The text is often an IC or a name. In a URL it would be written to nginx's access log, to the browser's history, and to any proxy's log. A POST body is not. This is patron personal data, so it is a security decision, and accepting this brief accepts it. Koha's own server log still holds the text of the call to Koha; Koha is administered by tundx alone. |
| One request to Koha finds all four kinds of match. | One request per kind, merged in Minioasis. | Test Koha, 26.11, 2026-12-08: one `q` that joins the four with "or" found the same patron by card number, IC, the last digits of the mobile number, and one character of the Chinese name; `-like` ignored letter case; the words of a name joined with "and" found Zhi Hao Wang by `zhi wang`; `-not_in` on the category left out the service account; `X-Total-Count` gave the number of matches. The IC condition works only as one object `{"extended_attributes.code": "IC", "extended_attributes.attribute": text}`; written with `-and` it found nothing. |
| At most 50 results, with the total. | Pages of results. | One staff member looks for one person. When 50 is not enough, typing more is faster than paging. |
| Name and mobile match any part; card number and IC match whole. | Any part for every field. | Part of a name or the last digits of a phone are what staff remember. A part of a card number or IC would find many wrong members. |
| The backend returns the member type name and the expired mark. | The frontend looks them up. | The frontend holds no library rule (`CLAUDE.md`, section 1), and the backend reads the categories anyway, for rule 3. |
| The IC match ignores spaces and hyphens in the text. | Compare the text exactly. | tundx, 2026-12-08. Brief 003, part 3, stores an IC without spaces and hyphens, and step 9 tells staff to search for the IC, which they may type as they did in Add member. |
| The message after a failed add points to Find member (part 2, step 9). | Keep "ask the maintainer". | Brief 003 named this gap as the reason to build Find member first (brief 003, part 4). |

**Left out:** search by email, group, or member type; filters; paging; editing a member from the list. No new package.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
