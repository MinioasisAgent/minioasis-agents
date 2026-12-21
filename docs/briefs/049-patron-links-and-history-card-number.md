- **Access:** Level 1
- **Last Updated:** 2026-12-21

# 049 — Patron links on "Return books", and the history of one card number

- **Status:** approved
- **Size:** small. The feature only reads from Koha: it adds links, changes how a patron is written, and adds one filter to an existing search.
- **Changes data in Koha:** no
- **Related briefs:** This brief changes the page "Return books" (briefs 008, 016, and 044), the page "History" (briefs 034 and 035), and the cards "Check in", "Today at the desk", and "Ready for pickup" of the home page (briefs 043 and 047). If brief 046 is accepted, its words ("Check in" for "Return books") apply to every text that this brief quotes.

## 1. Goal

Staff open a patron's page from any return with one click, and every return and history row writes the patron in the same way, "{name} ({card number})". On "History", staff type a patron's card number and see only that patron's checkouts, returns, and renewals.

## 2. What staff do and see

**Patrons in returns and in the history**

1. **One form.** Wherever this brief names a patron, the patron is written "{first name} {last name} ({card number})", such as "Mei Ling Tan (0123)". The card number is shown with at least four digits (brief 003, part 2, step 8). Without a card number, only the name is shown; without a name, only the card number; and without a patron, a dash.
2. **"Return books"** (`/returns`). In the panel of a return (brief 044), the value of "Patron" is a link to the patron's page (`/patrons/{id}`). In "Recent returns", every value of the column "Patron" is such a link. A dash is not a link. The line "Reserved for {name} ({card number})" does not change.
3. **The home card "Check in"** shares the form of "Return books", so its panel gains the same link.
4. **"History"** (`/history`). The column "Patron" follows step 1, in place of "{card number} {last name}, {first name}", and still links to the patron's page.
5. **The home cards "Today at the desk" and "Ready for pickup"** write the patron as step 1 says, in place of "{card number} {last name}, {first name}" and "{card number} {name}", and still link to the patron's page.

**The history of one card number**

6. **The field "Card number"** is the last filter on "History", after "To". It starts empty, and under it is the line "Shows only this patron's checkouts, returns, and renewals."
7. Staff type or scan a card number and press Enter. White space around the text is ignored, and so are leading zeros: `123`, `0123`, and `00123` all mean card 0123. The table then shows page 1 of that patron's checkouts, returns, and renewals, filtered by "Event", "From", and "To" as before, in the chosen "Order", with "Total: {N} events". Title events, such as "Title added", never match a card number, so choosing only them shows no rows.
8. **The card number stays applied** while staff change the other filters or the page, until staff change the field and press Enter again. An empty field with Enter shows every patron's events again.
9. **Not a card number.** When the text holds anything other than the digits 0 to 9, the field shows under it, in red: "Type the card number in digits only." Nothing is sent, and the table does not change. The message goes as soon as staff change the text.
10. **No patron has the card number.** The field shows under it, in red: "No patron has this card number." The table shows no rows and "Total: 0 events". The field keeps the text, so that staff can correct it. The message goes as soon as staff change the text.
11. **A failure** shows as other failures of the page do, with "Try again" (brief 034, step 5). "Try again" repeats the search with the same card number.

The card number never appears in the address.

## 3. The API and the rules

No route is added. `searchHistory` (`POST /api/v1/history/search`, briefs 034 and 035) changes as follows. The build commits this change to `contracts/minioasis.openapi.json` first, as brief 015, decision 6, describes; the exact change is ready in the project files as `brief-049/contract-049.patch`.

- The request gains `cardNumber`, a string of at most 20 characters, or `null` for every patron. It is required, as `from` and `to` are, so a missing `cardNumber` gives `invalid_request`. The home card "Today at the desk" sends `null`.
- `HistoryPatron.name` becomes "{first name} {last name}", or the one of them that Koha holds, or `null`.
- Two new answers:

| Situation | Status | Code | Title / detail |
| --- | --- | --- | --- |
| Rule 1 | 400 | `history.invalid_card_number` | "Invalid card number" / "Type the card number in digits only." |
| Rule 2 | 404 | `history.patron_not_found` | "Patron not found" / "No patron has this card number." |

The returns routes and the reservations routes do not change. Their answers already hold each patron's Koha number, card number, and "{first name} {last name}" (brief 008, rule 5, and brief 023).

**Koha calls,** all reads. When `cardNumber` is given, `searchHistory` first reads `GET /patrons` with `q` `{"me.cardnumber": "<number>"}`, and then reads the log as briefs 034 and 035 describe, with one more condition (rule 3). The card number goes only in the request body, never in the address of a Minioasis route, and no log line holds it.

**Rules the backend enforces** (numbered, never renumbered; each one has a test that fails when it is broken). Brief 034, rules 1 to 4, and brief 035, rules 1 to 3, still apply.

1. A `cardNumber` that, without the white space around it, is empty or holds a character other than the ASCII digits 0 to 9 gives `history.invalid_card_number`, without a call to Koha.
2. The backend removes the leading zeros and looks for the patron whose card number equals the rest. When no patron has it, or the rest is empty (the text was only zeros), the answer is `history.patron_not_found`, and the log is not read.
3. With a patron, the log query adds the condition `module` `CIRCULATION` and `object` equal to the patron's Koha number, joined with "and" to the conditions of the chosen events and dates. So only that patron's checkouts, returns, and renewals match, and `total` counts only them. The condition on `module` is needed because a title or copy row holds a title's or copy's number in `object`, which can equal a patron's number.
4. `HistoryPatron.name` is the first name, a space, and the last name. If Koha holds only one part, the name is that part.

**Rules the frontend follows** (each has a test):

5. A patron is written as step 1 says, on every page and card that steps 2 to 5 name, and is a link to `/patrons/{id}` unless it is a dash.
6. A card number text that is not digits only after trimming sends nothing (step 9). Otherwise the search sends the trimmed text as `cardNumber`; the backend removes the zeros.
7. The search keeps sending the card number last applied with Enter, also when another filter or the page changes, and shows page 1 when it is applied (step 8).

**Test Koha check (`TS-013`):** a patron borrows and returns a new copy. `searchHistory` with that patron's card number written with a leading zero returns the patron's "Checked out" and "Returned" events and no event of another patron, and `total` equals the number of events. With `events` holding only `titleAdded`, it returns `total` 0. A card number that no patron has gives `history.patron_not_found`. The check deletes the copy and the patron it created where Koha allows.

## 4. Decisions

tundx asked on 2026-12-21 that the patron on `/returns` open the patron's page, that it always be written "{name} ({cardkey})", that History do the same, and that History gain a "card key" field that searches by card number only and ignores leading and trailing zeros. tundx then chose, by decision card, to ignore leading zeros only. The rest was decided while this brief was written. Evidence marked "test Koha" is from Koha 26.11 on 2026-12-21.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. Only leading zeros are ignored, with the white space around the text. | Ignoring trailing zeros too. | A trailing zero is part of the number: card 120 and card 12 are two patrons, and ignoring trailing zeros would make card 120 impossible to find. tundx chose this on 2026-12-21. Every other card number search already works this way: the Patrons list's field (brief 006, rule 2.1), the card number box of its advanced search (brief 025), "Find a patron" on the home page (brief 047), and the Telegram bot's registration (brief 038). So none of them changes. |
| 2. The field is labelled "Card number". | "Card key". | Every page of Minioasis says "card number", for example the patron's page and "Find a patron" on the home page (brief 047). One term for one thing. |
| 3. The name is "{first name} {last name}" everywhere this brief names a patron. | "{last name}, {first name}", as History writes it now. | "Return books" and "Ready for pickup" already write "{first name} {last name} ({card number})", so only History and the home cards change. The Patrons list and the patron's page keep "{last name}, {first name}", because the list is sorted by last name. |
| 4. The home cards change too. | Only `/returns` and `/history`. | tundx asked for "always". The home cards share History's code and say "as in History" (brief 043, step 4), and "Ready for pickup" stands beside it. |
| 5. The backend finds the patron, in the same request. | The frontend first calls the patron search, then the history with a patron's number. | The rule for leading zeros stays in the backend, the page makes one request, and `history.patron_not_found` tells staff that the card number is wrong, not that the patron has no events. Test Koha: `GET /patrons` with `q` `{"me.cardnumber": "1"}` found one patron, and with `"01"` none, so the backend must remove the zeros. Koha keeps card numbers unique (brief 047, rule 5). |
| 6. The patron's events are found in Koha's log by `object`. | Reading the patron's checkouts with `GET /checkouts`. | The log already holds every checkout, return, and renewal with the patron's number in `object` (brief 034, part 3), and the filters, the order, and the paging of History keep working. Test Koha: `GET /action_logs` with `q` joining `module` `CIRCULATION`, the three actions, and `object` 2 returned 30 rows, all `ISSUE`, `RETURN`, or `RENEWAL` of patron 2, with `X-Total-Count` 30. |
| 7. The card number applies on Enter. | Following the typing, as the Patrons list does. | A scanner ends a card number with Enter, and "Find a patron" on the home page works this way (brief 047). Following the typing would show a different patron's history while a number is half typed. |

**Not included:** a link on the reader in "Reserved for {name} ({card number})"; searching the history by a patron's name; a card number filter for title and copy events, which have no patron.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
