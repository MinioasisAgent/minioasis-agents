- **Access:** Level 1
- **Last Updated:** 2026-12-27

# 043 — The home page

- **Status:** built
- **Size:** normal. The page returns books, which writes to Koha, so it is not small. It is not risky, because the page adds no new write: the return is brief 008's, unchanged, and the only other write is brief 029's switch of a booked patron type, which every read of a patron already makes.
- **Changes data in Koha:** yes, through two existing writes only: the return of brief 008, and the switch of a booked patron type that `getPatron` makes (brief 029, rule 9).
- **Changed on 2026-12-27:** a click on a portrait in "Patrons you opened recently" enlarges it (brief 018, part 2, step 10); the name and the card number still open the patron's page (step 6; tundx, 2026-12-27).
- **Related briefs:** 008 (return books), 010 and 025 (the titles list), 016 and 025 (the patrons list), 023 (ready for pickup), 034 and 035 (history).

The design that tundx saw is the canvas "Minioasis home page design" of 2026-12-19, in its version "Only what works today".

## 1. Goal

Staff start their daily work from the home page: they find a patron, return a book, and find a title without leaving it, and they see today's loans and returns, the books ready for pickup, and the patrons they opened last.

## 2. What staff do and see

The page "Home" (`/`) replaces the heading that it shows now. It keeps the app shell, the sidebar, and both themes.

1. **Heading.** The page shows the heading "Home" with today's date under it, such as "Saturday, 19 December 2026". At the right of the heading are the buttons "Add patron" (primary) and "Add title" (outline), which open those pages.
2. **Three boxes.** The page shows three boxes in one row, each in its own card.
   - **"Find a patron"**, with the placeholder "Card number, name, IC or mobile". The cursor is in this field when the page opens. Enter opens the Patrons list (brief 016) with the typed text in its field and the patrons that match, as if staff had typed the text there. The text never appears in the address (part 4). An empty field opens nothing. Under the field: "Opens the Patrons list with the patrons that match."
   - **"Return a book"**, with the placeholder "Scan a barcode". The card has the field and the "Return" button of brief 008, part 2, step 3, but the cursor does not start in it. It behaves exactly as "Return books" does in brief 008, part 2, steps 3 to 9: the same request, the same waiting state, and the same result panel with the same words, shown inside this card. One sentence differs: after a server failure, the panel says "The book may have been returned. Look for it in Recent returns on the page Return books. If it is not there, scan it again." After any answer, the counts of step 3 and the tables of steps 4 and 5 reload.
   - **"Find a title"**, with the placeholder "Title, author or ISBN". Enter opens the Titles list (brief 010) with the typed text in its field and the titles that match. An empty field opens nothing. If the Titles list's own placeholder changes (draft brief 041 adds the barcode), this placeholder follows it.
3. **Three counts.** The page shows three numbers in one row: "Checked out today", "Returned today", and "Ready for pickup". The first two count today's events of the history (brief 034). "Ready for pickup" counts every book ready for pickup, and the whole card opens the page "Ready for pickup". While a count loads, the card shows a dash. If a count cannot be loaded, the card shows "Not available" and a "Try again" button that reloads that count only.
4. **"Today at the desk".** This card shows a table of today's checkouts, returns, and renewals, newest first, at most 8 rows, with the columns Time (`HH:mm`), Event ("Checked out", "Returned", or "Renewed"), Title, and Patron ("{card number} {last name}, {first name}"). Title opens the title's page and Patron opens the patron's page, as in History. A value that is no longer known is a dash. The heading has the link "Open History". With no events today, the card says "Nothing yet today." If the table cannot be loaded, the card shows the failure and "Try again", as `LoadFailure` does on other pages.
5. **"Ready for pickup".** This card shows the first 5 books of the page "Ready for pickup", in that page's order, with the columns Title, Patron ("{card number} {name}"), Mobile, and "Pick up by" (the last day). The heading has the link "See all {N}", where N is the total. Title and Patron open their pages. With no books, the card says "No books are ready for pickup." A failure shows as in step 4.
6. **"Patrons you opened recently".** This card shows the last 6 patrons whose page staff opened on this computer, most recent first, each with the portrait thumbnail as on the Patrons list, the name, and the card number. The name and the card number open the patron's page, and a click on the portrait enlarges it, as brief 018, part 2, step 10, says (tundx, 2026-12-27). With none, the card says "Patrons you open will appear here." A patron who no longer exists is removed from the list without a message. If a patron cannot be loaded for another reason, that entry shows "Not available" and the others still show.
7. **Layout.** The boxes come first, then the counts, then two columns: "Today at the desk" on the left, and "Ready for pickup" above "Patrons you opened recently" on the right. Each card loads and fails on its own. A failure in one card never hides another card, and the three boxes always work. The "Ready for pickup" count and table come from one request, so they load, fail, and reload together. Both tables follow `FE-009`.

## 3. The API and the rules

The page needs no new route, no change to `contracts/minioasis.openapi.json`, and no backend change. It uses these existing routes:

| Part | Route | Koha |
| --- | --- | --- |
| Return a book | `POST /api/v1/returns` (brief 008) | write, unchanged |
| Checked out today, Returned today | `POST /api/v1/history/search` with one event, `from` and `to` both today, page 1, `pageSize` 1; the count is `total` | read |
| Today at the desk | `POST /api/v1/history/search` with the events `checkedOut`, `returned`, and `renewed`, `from` and `to` both today, `newestFirst`, page 1, `pageSize` 8 | read |
| Ready for pickup, and its count | `GET /api/v1/reservations/ready?page=1&pageSize=5`; the count is `total` | read |
| Patrons you opened recently | `GET /api/v1/patrons/{id}` and `GET /api/v1/patrons/{id}/portrait/thumbnail` for each patron | read, and the switch of a booked patron type (brief 029, rule 9) |

**Rules.** The backend enforces no new rule. The frontend follows these, each with a test:

1. "Today" is the date of the staff computer's clock, written as `YYYY-MM-DD`. The history route reads that date as a whole day in the library's time zone (brief 034, rule 2).
2. The list of recently opened patrons is kept in the browser's `localStorage` and holds only Koha's patron IDs, never a name, card number, or other personal data. A patron's ID is added at the front when the patron's page loads successfully; a repeated ID moves to the front; the list keeps at most 6 IDs. An ID whose patron the backend answers with 404 is removed from the list. If `localStorage` cannot be read or written, the card shows "Patrons you open will appear here." and the rest of the page works.
3. An empty or white-space-only "Find a patron" or "Find a title" field opens nothing.

## 4. Decisions

- **Only what works today.** tundx chose on 2026-12-19 a home page that needs no new backend work. A list of overdue books and a list of memberships that end soon were drawn and then left out, because each needs a new backend route. They are added to `docs/ROADMAP.md` as ideas.
- **"Find a patron" always opens the list.** tundx decided on 2026-12-08 that a patron search always shows a list (brief 006), so the home page opens the Patrons list even when one patron matches.
- **Today's date comes from the staff computer.** Minioasis serves one staff member on one desktop computer in the library, so its clock gives the library's date. A wrong clock would show the wrong day's counts and nothing else.
- **Recent patrons are kept in the browser, as IDs only.** Minioasis has no database (tundx, 2026-12-12), so the list cannot be kept on the server. Keeping only IDs means that no patron's personal data is stored in the browser, and each patron's current name and portrait come from the backend.
- **The text of "Find a patron" and "Find a title" never goes into the address.** A patron search is often an IC or a name, and brief 006 keeps it out of the address so that it is not written to nginx's log or the browser's history. The title search follows the same rule, so that both boxes work alike. How the list receives the text, for example as navigation state, is the coder's choice. The list then behaves as if staff had typed the text, including Back.
- **Opening Home costs about 25 calls to Koha**, mostly three reads for each recent patron. One staff member opens Home a few times an hour, so this needs no cache.
- **Left out.** The home page has no check-out, because a check-out needs a patron and stays on the patron's page. It has no counts for other events, no choice of date, and no setting for what it shows. The brief needs no new package.

## 5. Failure and retry

The return is brief 008's return without change, so brief 008, part 5, holds here. After a failure, the result panel sends staff to Recent returns on the page "Return books", which lists the return if Koha recorded it. Staff may scan the book again, because Koha refuses a second return of a book that is no longer on loan, as brief 008 says.

Reading a recent patron may switch a booked patron type. That write is brief 029's, unchanged: if it fails, `getPatron` still answers, logs the failure, and tries again on the next read (brief 029, rule 9).

Every other part only reads. A failed read shows its failure inside its card with "Try again", and nothing is written.

## Acceptance

