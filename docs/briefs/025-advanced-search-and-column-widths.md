- **Access:** Level 1
- **Last Updated:** 2026-12-12

# 025 — Advanced search and fitted column widths

- **Status:** built
- **Size:** small. The feature only reads from Koha, with the calls that the two lists already make, so a mistake cannot change a record.
- **Changes data in Koha:** no
- **Related:** Built after briefs 026 and 027, because the titles list shows their columns and a copy's source comes from brief 026. It changes `FE-009` (brief 020, part 2), brief 010 (the titles list), brief 016 (the patrons list), and brief 023, step 2 ("Find a title").

## 1. Goal

Staff can find a patron or a title by any field that Koha can search, and every table shows each column as wide as its content, so that staff rarely need to resize a column.

## 2. What staff do and see

**Part A. Column widths (every table)**

1. A column that staff have not resized is as wide as its widest content among its heading and the rows on screen, with the cell's padding, at least 40 pixels and at most 400 pixels. Text that is wider than 400 pixels is cut with "…", and pointing at it shows it whole, as `FE-009` already says.
2. The columns fit again each time the rows change: another page, another search, or a reload. The row height does not change, so the page size of `FE-008` stays right.
3. A column that staff have dragged keeps that width and does not fit again. Double-clicking its handle forgets the dragged width, and the column fits its content again.

**Part B. Advanced search (the patrons list, the titles list, and "Find a title")**

4. Beside the search field of each of the three, a button "Advanced search" opens a form in place of the field. The form has one box for each field in the tables below. A button "Simple search" closes the form, empties it, and shows the simple field again, empty, with the list that an empty field shows.
5. Staff fill any boxes and choose "Search", or press Enter in a box. The list then shows the records that match every filled box, from page 1, in the order that the simple search uses when its text is not empty. With no box filled, "Search" shows every record. The list does not follow the typing in the form. "Clear" empties every box and shows every record.
6. A text box matches when every word typed in it is contained in that field, without regard to letter case, as the simple search matches its words. A list box matches its value exactly. A pair of date boxes "from" and "to" matches the dates from the first to the last, both included; either may be left empty. Each box carries the label that the same field has on the patron's page or on the title's page, so that a label renamed by another brief is renamed here too.

   | Patrons: box | Kind | Field in Koha |
   | --- | --- | --- |
   | Card number | text, matched as the simple search matches a card number (brief 006) | `cardnumber` |
   | First name, Last name, Chinese name | text | `firstname`, `surname`, `other_name` |
   | IC | text | the patron attribute `IC` |
   | Mobile, Email | text | `phone`, `email` |
   | Address 1, Address 2, City, State, Postcode, Country | text | `address`, `address2`, `city`, `state`, `postal_code`, `country` |
   | Note | text | `staff_notes` |
   | Patron type, Group, Gender | list, from the lists that Add patron uses | `category_id`, `statistics_1`, `gender` |
   | Date enrolled, Expiry date | from and to | `date_enrolled`, `expiry_date` |

   | Titles: box | Kind | Field in Koha |
   | --- | --- | --- |
   | Title, Author, ISBN, Publisher | text; hyphens in an ISBN are ignored, as brief 010, rule 1, says | `title`, `author`, `isbn`, `publisher` |
   | Material type | list, from the list that Add title uses | `item_type` |
   | Date added | from and to | `creation_date` |
   | Copy barcode, Copy shelf mark, Copy source | text | the copy's `external_id`, `callnumber`, `acquisition_source` |
   | Copy status | list: Checked out, Lost, Withdrawn, Damaged, Not for loan | the copy's `checked_out_date` is set, or its `lost_status`, `withdrawn`, `damaged_status`, or `not_for_loan_status` is not 0 |

   A title matches the copy boxes when one of its copies matches every filled copy box. The table still shows all of the title's copies in its counts.
7. When the backend refuses the search, the title and detail of its answer appear below the form, as they appear below the simple field today. Staff can reach one such refusal: a "from" date after its "to" date. A failure is shown as today, with "Try again".
8. Back from a record's page shows the same form, the same values, and the same page again, as brief 016, step 7, says for the simple search.

**Part C. "Find a title" on the Reservations tab**

9. "Find a title" uses the same search as the titles list, including Advanced search. It shows up to 50 matching titles in a box about six rows tall that scrolls inside the page, so that the reservations below it stay where they are. When more than 50 match, the line below the box says "More titles match. Type more words." As today, nothing is listed while the simple field is empty, and the same holds for an advanced search with no box filled.

## 3. The API and the rules

No route changes. The request schemas `PatronSearch` and `TitleSearch` each gain an optional field `advanced`, an object or `null`. The build commits these shapes to `contracts/minioasis.openapi.json` first, as brief 015, decision 6, describes.

- `PatronAdvancedSearch`: `cardNumber`, `firstName`, `lastName`, `chineseName`, `ic`, `mobile`, `email`, `addressLine1`, `addressLine2`, `city`, `state`, `postcode`, `country`, `note`, `patronTypeId`, and `groupId`, each a string or `null`; `gender`, `"male"`, `"female"`, or `null`; `dateEnrolledFrom`, `dateEnrolledTo`, `expiryDateFrom`, and `expiryDateTo`, each a date `YYYY-MM-DD` or `null`.
- `TitleAdvancedSearch`: `title`, `author`, `isbn`, `publisher`, `materialTypeId`, `copyBarcode`, `copyShelfMark`, and `copySource`, each a string or `null`; `dateAddedFrom` and `dateAddedTo`, each a date or `null`; `copyStatus`, one of `"checked_out"`, `"lost"`, `"withdrawn"`, `"damaged"`, `"not_for_loan"`, or `null`.
- Both objects refuse a field that they do not name. Every field is optional, and a missing value, `null`, and a text that is empty after trimming all mean "not filled".

| Situation | Status | Code | Title / detail |
| --- | --- | --- | --- |
| `advanced` is not an object, a field has the wrong type, a date is not `YYYY-MM-DD`, a list value is not one that the contract names, or `advanced` is given with a text that is not empty | 400 | `patrons.invalid_request` or `titles.invalid_request` | "Invalid request" / "The request must be a JSON object." |
| A text field, without white space around it, is longer than 100 characters | 400 | `patrons.invalid_search` or `titles.invalid_search` | "Invalid search" / "Type at most 100 characters." |
| A "from" date is after its "to" date | 400 | `patrons.invalid_date_range` or `titles.invalid_date_range` (new codes) | "Invalid search" / "The first date must not be after the second." |
| Koha fails, times out, or cannot be reached | as brief 001 | as brief 001 | masked, with the trace identifier |

**Koha calls, all reads:** the calls of briefs 010 and 016, with more conditions in `q`. For titles with a filled copy box, the backend first reads one page of matching title numbers, with the copy conditions, and then reads those titles again by number, with all their copies.

**Patron data.** As brief 016 says: no log line holds a search value or a patron's field.

**Rules the backend enforces:**

1. Every filled field adds one condition, and a record matches only when it meets every condition. A text field is split into words at white space, and every word must be contained in that one field, with `KohaQuery.Contains`. The card number and the ISBN are matched as briefs 006 and 010 match them.
2. A date pair compares Koha's date with `>=` the "from" date and `<=` the "to" date.
3. Patrons of a Staff category stay excluded inside Koha's query (brief 016, rule 4). The order is brief 016, rule 3, with a text: last name, first name, Koha number. With no field filled, the order and the result are those of an empty text.
4. Titles keep the order of brief 010, rule 3, and the paging of brief 010, rule 4.
5. When a copy field is filled, Koha's embedded copies hold only the matching copies (test Koha, 2026-12-11: a title with 6 copies, searched by one barcode, came back with 1). The backend therefore takes only the title numbers from that read, and reads those titles with `biblio_id` `-in` the numbers, with every copy, before it builds the page. `hasMore` comes from the first read.
6. A copy status maps to Koha's fields as the table of step 6 says.

**Test Koha check (`TS-013`):** a patron search by Address 1 and Date enrolled that finds one patron created by the check; a title search by copy barcode that returns the title with all of its copies (rule 5); a title search by Copy status "Checked out" that finds a title the check lends, before the check returns the copy. The check deletes what it creates.

## 4. Decisions

tundx decided on 2026-12-11 that every table's column fits its content by default and that a double-click on a header border returns that default; that every search keeps its simple field and gains an advanced search over every field of its data; and that "Find a title" uses the titles list's search and shows its results in a scrollable list. On 2026-12-12 tundx chose, on decision cards: columns fit again whenever the rows change; the advanced form has one box per field; class mark, subject, language, and binding are left out for now. During the build, tundx chose decision 9.

Evidence marked "test Koha" is from Koha 26.11 on 2026-12-11.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. The width fits the rows on screen, capped at 400 pixels. | Fitting every record, or no cap. | Only the rows on screen are known to the page. The cap keeps one long title from pushing the table off the screen. |
| 2. `FE-009` changes: a column's normal width is its fitted width. | Brief 020's fixed normal widths. | Each table stops naming a width for each column. Widths that staff dragged and that the browser remembers stay as they are. |
| 3. `advanced` is a field of the existing search routes. | New routes. | One search per data set, one set of error codes, and one place where the frontend calls it, which is what tundx asked for. |
| 4. `advanced` and a text are not sent together. | Joining them with "and". | The form replaces the field, so staff never send both. Refusing both spares the backend from combining the simple search's "or" with the form's conditions, which no screen needs. |
| 5. Class mark, subject, language, and binding cannot be searched. | Koha's separate catalogue search engine. | They are stored only in the MARC record (brief 013), which Koha's REST API cannot filter (test Koha: `cn_class` is empty for every title). A second connection to Koha is a feature of its own. They go to `docs/ROADMAP.md`. |
| 6. Titles are searched by "Date added", not by "Last modified". | Koha's `timestamp`. | `creation_date` is a plain date, which Koha filtered correctly (test Koha). `timestamp` is a time that Koha compares only with a time zone, which Minioasis has no setting for. |
| 7. Copy status offers only the five statuses that are single fields of the copy. | Every status of brief 027. | Koha computes Available, Reserved, In transit, and the others in `Koha/Item.pm`; its API cannot filter on them. Minioasis does not recompute them (brief 027, decision 1). |
| 8. Text boxes match "contains", list boxes match exactly, dates match a range. | A choice of operators. | One rule per kind of box is all that one library desk needs (tundx, card). |
| 9. A date pair in the wrong order has its own codes, `patrons.invalid_date_range` and `titles.invalid_date_range`. | A second detail for `patrons.invalid_search` and `titles.invalid_search`. | The coding rules allow one message for each code (`ER-002`, `ER-011`). tundx chose the new codes on 2026-12-12, during the build. Staff see the same title and detail. |

**Not included:** the four MARC fields of decision 5; searches by checkout counts or Last modified; saved searches; searching the patron types page and the other short lists, which have no search.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
