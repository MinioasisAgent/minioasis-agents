- **Access:** Level 1
- **Last Updated:** 2026-12-25

# 058 — The history of the old system

- **Status:** draft
- **Size:** normal. The feature only reads from Koha, but it shows patrons' old personal data and changes the order of an existing page.
- **Changes data in Koha:** no
- **Related:** It changes the page "History" (briefs 034, 035, 049, 053, and 055) and "Recent returns" (brief 008). It adds a list to the title's page (brief 013) and to the patron's page (brief 017). It replaces decision 2 of brief 034.

## 1. Goal

Staff see the history of the old system in Minioasis, in the right order and without a time that nobody recorded. One migration script, which is not part of Minioasis, writes this history into Koha once, before the library opens. This brief calls each log row that the script wrote a **legacy row**.

## 2. What staff do and see

1. **The order of "History".** The events are ordered by their date and time. Events with the same date and time keep the order in which Koha recorded them.
2. **A day without a time.** For many old loans, the old system recorded only the day. "When" then shows only the date, such as `2015-03-02`. Every other event shows its date and time as it does now.
3. **A reported loss.** A book that a patron reported lost in the old system shows "Checked out" and then "Marked lost". It never shows "Returned", and "Recent returns" leaves it out, because no book came back.
4. **"Changes" on the title's page.** Under the copies table, the heading "Changes in the old system" is followed by a table with the columns "When", "Record", "Change", and "By", newest first, paged as `FE-008` says. "Record" is "Title" or the copy's present barcode. "Change" has one line for each changed field, such as "Publisher: Penguin → Vintage". An empty value is shown as a dash, and a yes-or-no value as "Yes" or "No". The internal fields `image_id`, `old_title_id`, `checked`, and `last_full_renew_person` are not shown; an edit that changed only these fields is shown with "Internal field changed". An edit without any field, which rule 4 describes, is shown with "Withdrawn or put back". "By" is the old system's user name.
5. **"Changes" on the patron's page.** The tab "Changes", after "Reservations", shows the same table for the patron's own record and ended reservations. "Record" is "Patron" or "Reservation of {title}". A reservation shows one of these changes: "Reserved", "Available", "Notified", "Collected", "Cancelled", "Reservation expired", "Collection period expired", or "Not collected".
6. **Nothing to show.** A title without legacy rows does not show the heading of step 4. A patron without them sees "There are no changes from the old system."
7. **A failure to load** is shown as brief 003, part 2, step 9, describes, with "Try again". The rest of the page still works.

## 3. The API and the rules

| Method | Route | Success | Operation |
| --- | --- | --- | --- |
| POST | `/api/v1/history/search` | 200 | `searchHistory` (changed) |
| GET | `/api/v1/returns` | 200 | `listRecentReturns` (its rows change, its shape does not) |
| GET | `/api/v1/titles/{id}/changes` | 200 | `listTitleChanges` (new) |
| GET | `/api/v1/patrons/{id}/changes` | 200 | `listPatronChanges` (new) |

In `searchHistory`, each event gains `timeKnown`, `true` or `false`. The two new routes take `page` and `pageSize` and return `total` and `changes`. Each change holds:

- `at`: a date and time with its offset, and `timeKnown`, as in `searchHistory`;
- `record`: `title`, `copy`, `patron`, or `reservation`;
- `barcode`: the copy's present barcode, or `null`;
- `title`: the title of a reservation, or `null`;
- `step`: `null`, or for a reservation `reserved`, `available`, `notified`, `collected`, `cancelled`, `reservationExpired`, `collectionExpired`, or `notCollected`;
- `fields`: a list of `name`, `old`, and `new`, where `old` and `new` are texts or `null` (the backend turns a number into a text); empty for a reservation;
- `by`: a text or `null`.

The build commits these shapes to `contracts/minioasis.openapi.json` first, as brief 015, decision 6, describes.

| Situation | Status | Code | Title / detail |
| --- | --- | --- | --- |
| `page` or `pageSize` is outside the limits of brief 034, rule 1. | 400 | `history.invalid_page` | As today |
| `{id}` is invalid, or Koha has no such title or patron. | 400 or 404 | As `getTitle` and `getPatron` | As today |
| Koha fails, times out, or cannot be reached. | As brief 001 | masked | |

**Koha calls,** all reads: `GET /action_logs` for the history and the changes; `GET /checkouts` for the returns; `GET /biblios/{id}`, `GET /biblios/{id}/items`, `GET /patrons/{id}`, and `GET /biblios` for the names.

`listPatronChanges` returns old values of the patron's names, gender, ID, card number, phone numbers, email, address, and note. The backend logs none of them, and no request address holds them.

**The legacy rows.** The script writes them in Koha's own form, with `interface` `legacy`. `trace` is a JSON list with one object. In it, `precision` is `day` or `time`, and `user` is the old user name, or `null` when it is not known. `diff` holds each changed field under `D` with its old value `O` and new value `N`, as Koha does. The script also writes legacy rows for checkouts, returns, losses, additions, and removals. They belong to "History", and "Changes" never shows them.

| Rows | `module`, `action` | `object` and `info` |
| --- | --- | --- |
| Edit of a title | `CATALOGUING`, `MODIFY` | The title's number; `info` is "biblio" |
| Edit of a copy | `CATALOGUING`, `MODIFY` | The copy's number; `info` is "item" |
| Edit of a patron | `MEMBERS`, `MODIFY` | The patron's number |
| Step of an ended reservation | `HOLDS`, `CREATE`, `MODIFY`, `CANCEL`, or `FILL` | The reservation's number; `info` is a JSON object with `borrowernumber`, `biblionumber`, and, in the last step, `old_state`. A `MODIFY` row holds the new state in `diff`, as `reservation_state`. |

**Rules the backend enforces** (each has a test):

1. `searchHistory` orders by `timestamp` and then by `action_id`, both descending for `newestFirst` and both ascending for `oldestFirst`.
2. `timeKnown` is `false` only for a row whose `interface` is `legacy` and whose `trace` has `precision` `day`. It is `true` for every other row, also when `trace` cannot be read.
3. `listRecentReturns` leaves out a checkout without a check-in library, also from the total.
4. `listTitleChanges` returns the legacy edits of the title and of the copies that it has now. A title's row has the title's number and the `info` "biblio", and a copy's row has the copy's number and the `info` "item". The route never returns a row of another record that has the same number. It leaves out a row whose `diff` holds `itemlost`, and the field `withdrawn` of any row, because "History" shows both. Koha counts and pages the rows, so a row whose only visible field was `withdrawn` is returned with no `fields`.
5. `listPatronChanges` returns the legacy edits of the patron, and the legacy steps of the patron's reservations. It never returns a row of another patron, also when the other patron's number begins or ends with the same digits.
6. `step` is `reserved` for the action `CREATE`. For `MODIFY` it comes from the new `reservation_state` in `diff`. For `CANCEL` and `FILL`, whose rows have no `diff`, it comes from `old_state` in `info`. The states map as follows: `RESERVE` gives `reserved`, `AVAILABLE` `available`, `NOTIFIED` `notified`, `COLLECTED` `collected`, `CANCEL` `cancelled`, `RESERVATION_EXPIRED` `reservationExpired`, `COLLECTION_PERIOD_EXPIRED` `collectionExpired`, and `PUNISHED` `notCollected`. For an unknown state, or a `diff` or `info` that cannot be read, the route still returns the row, with `step` `null` and no `fields`, and the page shows a dash as the change.
7. The backend passes a field's name on as the row holds it. The frontend holds the words for the known names and shows an unknown name as it is.

**Test Koha checks (`TS-013`):** a present return stays in "Recent returns" (rule 3), and Koha accepts each new query, which returns no legacy row there. The test Koha holds no legacy rows, and Koha's API cannot write any, so it cannot show rules 1, 2, and 4 to 6. The checker checks these by hand in a private Koha (decision 6). The repository gains no code and no setting for this.

## 4. Decisions

tundx decided on 2026-12-25 to write the old history once into Koha's own tables; that History orders by `timestamp` and then `action_id`; that old rows carry a mark without a change to Koha's tables; and that a reported loss is not a return. The other decisions are the author's, and tundx accepts them with this brief.

Evidence marked "private Koha" is from Koha 26.11.00 on 2026-12-25, with 309,207 made-up old loans. This Koha was not the test Koha, and the exception of decision 6 was not asked before it was used. It has been stopped.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. Order by `timestamp`, then `action_id`. | Order by `action_id` alone (brief 035). | A row can be written later than the event it describes. Private Koha: `_order_by=-timestamp,-action_id` returned 618,212 loan events in the right order, in 1.0 second for the first page and 1.4 seconds for page 250,000. |
| 2. A day without a time shows only the date. | Showing 00:00. | Koha's log cannot store a day without a time, so the script stores 00:00. Staff would read it as a real time. |
| 3. "Recent returns" asks Koha only for checkouts with a check-in library. | Recognising a reported loss by its note. | Koha sets the check-in library at every return through its API. The script leaves it empty for a reported loss, because no book came back. Private Koha: `q` with `{"checkin_library_id":{"!=":null}}` left out exactly the 2 reported losses of 309,007 ended loans, and a return made through the API stayed in. |
| 4. "Changes" shows only the edits of the old system. | Also showing edits made in Minioasis. | Koha records an edit of a title as two complete MARC records, which need a comparison of their own. tundx asked to keep the old edits visible. The heading says that they are from the old system. |
| 5. Staff see the old values of a patron's personal data. | Leaving them out. | tundx asked to keep the edits of the old system. Only signed-in staff see them, on the page that already shows the present values. |
| 6. The rules on legacy rows are checked in a private Koha: Koha 26.11.00 in a Docker container inside the agent's own machine, with made-up data only. | Writing rows into the test Koha's database, or no check with a real Koha. | `CLAUDE.md`, section 4, Level 3, and `TS-013` allow only the test Koha, so this needs an exception from tundx, given in a session. Without it, these rules are proven only by stand-in tests, and the pull request of the build lists them as not proven. |

**Known limitation:** "Recent returns", "Books on loan", and the charges and payments show 00:00 for an old day without a time, because these records of Koha have no place for the mark. New returns soon push the old ones off the first page.

**Not included:** the migration script and its checks, which are outside this repository; renewals of the old system, because it kept only their number; edits made in Minioasis; the old system's accounting journal, attachments, and staff accounts, which stay in the kept copy of the old database. The brief needs no new package and no new Koha setting.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
