- **Access:** Level 1
- **Last Updated:** 2026-12-21

# 053 — Find a book's history by its title or barcode

- **Status:** approved
- **Size:** small. The feature only reads from Koha: it adds two filters to an existing search.
- **Changes data in Koha:** no
- **Related briefs:** This brief changes the page "History" (briefs 034, 035, and 049). Its columns do not change.

## 1. Goal

On "History", staff type a title or scan a barcode and see only the events of the matching copies. Together with the card number (brief 049), this shows whether a patron has borrowed a book before, and when.

## 2. What staff do and see

1. **Two new fields,** "Title" and "Barcode", are the last filters on "History", after "Card number". Both start empty. Under "Title" is the line "Every word must be in the title." Under "Barcode" is the line "The barcode of one copy." Staff cannot type more than 100 characters in "Title" or more than 32 in "Barcode".
2. Staff type in either field and press Enter. **Enter in "Card number", "Title", or "Barcode" applies the text of all three fields** and shows page 1. "Event", "Order", "From", and "To" apply as before.
3. **Which copies match.** A copy matches "Title" when every word of the text is contained in its title, in any order and without regard to letter case. A copy matches "Barcode" when its barcode equals the text, without regard to letter case. White space around either text is ignored. With both fields filled in, a copy must match both.
4. **Which events show.** Only the events of the matching copies show: "Checked out", "Returned", and "Renewed", and also "Copy added", "Marked lost", and "Marked found". "Title added", "Title removed", and "Copy removed" never match a title or a barcode, so choosing only them shows no rows. "Total: {N} events" counts only the rows that match.
5. **Example.** Staff type card number `0123`, title `harry chamber`, and press Enter. The table shows each time patron 0123 borrowed, returned, or renewed a copy of "Harry Potter and the Chamber of Secrets". No rows means that this patron has not borrowed it since the history began (brief 034, decision 2).
6. **The texts stay applied** while staff change the other filters or the page, until staff change a field and press Enter again. A field that is empty when staff press Enter no longer filters.
7. **No copy matches.** Under the filters, in red: "No copy matches this title and barcode." The table shows no rows and "Total: 0 events". The fields keep their text. The message goes as soon as staff change "Title" or "Barcode".
8. **Too many copies match.** Under the filters, in red: "More than 50 copies match. Type more words of the title." The table shows no rows and "Total: 0 events". The message goes as soon as staff change "Title" or "Barcode".
9. **A failure** shows as other failures of the page do, with "Try again" (brief 034, step 5). "Try again" repeats the search with the same texts.

Neither text appears in the address.

## 3. The API and the rules

No route is added. `searchHistory` (`POST /api/v1/history/search`) changes as follows. The build commits this change to `contracts/minioasis.openapi.json` first, as brief 015, decision 6, describes; the exact change is ready in the project files as `brief-053/contract-053.patch`.

- The request gains `title`, a string of at most 100 characters, and `barcode`, a string of at most 32 characters. Each is `null` for no filter, and the backend treats a missing one as `null`, as it does `cardNumber`. A longer text gives `invalid_request`. The home card "Today at the desk" sends `null` for both.
- Two new answers:

| Situation | Status | Code | Title / detail |
| --- | --- | --- | --- |
| Rule 3 | 404 | `history.copy_not_found` | "Copy not found" / "No copy matches this title and barcode." |
| Rule 4 | 400 | `history.too_many_copies` | "Too many copies" / "More than 50 copies match. Type more words of the title." |

**Koha calls,** all reads. When `title` or `barcode` filters, `searchHistory` reads the matching copies with `GET /items`, `x-koha-embed: biblio`, `q`, `_page=1`, and `_per_page=51`, after it has found the patron of a card number (brief 049, rule 2). It then reads the log as briefs 034, 035, and 049 describe, with one more condition (rule 5). No log line holds the texts.

**Rules the backend enforces** (numbered, never renumbered; each one has a test that fails when it is broken). Brief 034, rules 1 to 4, brief 035, rules 1 to 3, and brief 049, rules 1 to 4, still apply.

1. `title` or `barcode` that is `null`, or empty without the white space around it, does not filter. When neither filters, `searchHistory` answers as before this brief, without reading copies.
2. The copies that match are those whose title (Koha's `biblio.title`) contains every word of the trimmed `title`, split at white space, and whose barcode (Koha's `external_id`) equals the trimmed `barcode`, both without regard to letter case. A `%`, `_`, or `\` in a word matches only itself, as `KohaQuery.Contains` makes it.
3. When no copy matches, the answer is `history.copy_not_found`, and the log is not read.
4. When more than 50 copies match, the answer is `history.too_many_copies`, and the log is not read.
5. With matching copies, the log query adds one condition, joined with "and" to the conditions of the events, the dates, and the patron. A row meets it when it is one of these:
   - module `CIRCULATION`, action `ISSUE` or `RENEWAL`, and `info` ending in `"itemnumber" : {number}` and a closing brace, where `{number}` is the number of a matching copy;
   - module `CIRCULATION`, action `RETURN`, and `info` equal to the number of a matching copy;
   - module `CATALOGUING`, `info` beginning with `item`, and `object` equal to the number of a matching copy.

   So `total` counts only these rows. The condition on `module` is needed because a title row holds a title's number in `object`, which can equal a copy's number. The coder chooses between a list of `-like` patterns and one `-regexp`, as `KohaQuery.HoldsTag` uses.

**Rules the frontend follows** (each has a test):

6. Enter in "Card number", "Title", or "Barcode" sends the trimmed text of each of the three fields, or `null` for an empty one, and shows page 1. The search keeps sending the texts last applied while another filter or the page changes. This replaces brief 049, rule 7.
7. The answers of rules 3 and 4 show their detail under the filters (steps 7 and 8), and an empty table with "Total: 0 events".

**Test Koha check (`TS-013`):** add a title with a unique word and two copies. A new patron borrows and returns copy 1, then borrows copy 2; another patron borrows and returns copy 1. Then:

- `title` with the unique word in other letter case returns the five circulation events and the two "Copy added" events, and `total` 7;
- `barcode` of copy 1 written in other letter case, with spaces around it, returns only copy 1's four circulation events and its "Copy added" event;
- the first patron's card number with the unique word and `events` `checkedOut` returns that patron's two "Checked out" events only;
- a barcode that no copy has gives `history.copy_not_found`.

The check returns copy 2, then deletes the copies, the title, and the patrons where Koha allows. Rule 4 is tested without the test Koha, which holds too few copies.

## 4. Decisions

tundx asked on 2026-12-21 for "barcode and title fields" on "History", "so that the librarian can check whether a patron has loaned the book". The rest was decided while this brief was written. Evidence marked "test Koha" is from Koha 26.11 on 2026-12-21.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. The backend finds the copies first and then reads the log by their numbers. | Searching the log for the title or the barcode. | A row of Koha's log holds the copy's number and no title or barcode (brief 034, part 3). Test Koha: all 974 `ISSUE` and `RENEWAL` rows hold `info` that ends with `"itemnumber" : {number}` and a closing brace, and all 861 `RETURN` rows hold the copy's number alone. A query with these conditions for one copy returned its six rows, and `X-Total-Count` 6. |
| 2. "Title" matches the words of the title only. | The title, the author, or the ISBN, as the list of titles does (brief 010, rule 1). | The field says "Title". Words in any order let staff type `harry chamber` for a long title. Test Koha: `GET /items` with `x-koha-embed: biblio` and `q` with `-like` on `biblio.title` for two words returned the copies whose titles hold both; without `x-koha-embed: biblio`, Koha answered 500. |
| 3. "Barcode" matches the whole barcode. | Matching a part of it, as the advanced search of titles does (brief 025). | Staff scan the copy in hand. "Check out" and "Check in" also match the whole barcode, and a part such as `12` would match many copies. |
| 4. At most 50 copies. | No limit. | Koha refuses a request whose address is longer than about 8 KB. Test Koha: a log query for 100 copies with `-like` patterns (8.0 KB) was answered, and one for 200 copies (15.8 KB) was refused with 414. With 50 copies the address stays well under the limit. A real title has far fewer copies, and a short text that matches many titles is not useful. |
| 5. The copies' own events show too. | Only checkouts, returns, and renewals. | Staff see the whole life of a copy, for example that it was lost before a patron borrowed it. "Event" narrows the table to loans. A removed copy is no longer in Koha, so it is never found, and "Copy removed" never matches. |
| 6. The texts apply on Enter, together with the card number. | Following the typing, or each field applying alone. | A scanner ends a barcode with Enter, as it ends a card number (brief 049, decision 7). One Enter that applies all three fields means that staff never see a result for a mix of applied and unapplied texts. |
| 7. No matching copy is an error, not an empty table. | An empty table. | Staff can tell a mistyped title or barcode from a patron who never borrowed the book, as brief 049, decision 5, does for a card number. |

**Not included:** the history of a copy that was removed, whose loans no longer show for its title or barcode; searching by author or ISBN; choosing a title from a list.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
