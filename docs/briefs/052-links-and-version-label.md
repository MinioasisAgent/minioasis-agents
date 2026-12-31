- **Access:** Level 1
- **Last Updated:** 2026-12-31

# 052 — Links on every title, barcode, and patron, and a version label

- **Status:** built
- **Size:** small. The feature changes no data in Koha. It adds links to values that pages already show, adds one response field that the backend already reads from Koha, and adds a fixed label to the page header.
- **Changes data in Koha:** no
- **Changed on 2026-12-27:** every link to the page of a title or a patron opens in a new browser tab (part 2, step 10; tundx, 2026-12-27). The API and the backend do not change.
- **Related briefs:** This brief changes the pages and cards of briefs 007, 008, 016, 017, 022, 023, 034, 043, and 044. It keeps the form of a patron that brief 049, step 1, sets: "{first name} {last name} ({card number})".

## 1. Goal

Staff open the page of any title, copy, or patron that a page shows with one click. The page header shows the version label "v 0.1.0".

## 2. What staff do and see

**Links**

1. **One link style.** Every link that this brief names uses the style that patron links use today: the brand colour, medium weight, and an underline while the pointer is over it. The whole text is the link and has the brand colour. For a patron, that is the name and the card number together, such as "Mei Ling Tan (0123)".
2. **Where the link goes.** A title opens the title's page (`/titles/{id}`). A barcode opens the page of the copy's title, where "Copies" lists the copy with its status. A patron opens the patron's page (`/patrons/{id}`).
3. **No link** when the backend's response holds no id for the record, for example a title that Koha no longer holds. The text then shows as plain text, as it does now. A dash is never a link.
4. **The places.** "Link" marks a value that this brief turns into a link. "Already" marks a link that exists today; the build only checks that it follows step 1.

| Page or card | Title | Barcode | Patron |
| --- | --- | --- | --- |
| Patrons list (`/patrons`), column "Name, gender and IC" | | | Already, and step 5 adds the card number |
| Patron page, "Books on loan" | Link | Link | |
| Patron page, Fines tab, column "Book" | Link (step 6) | Link (step 6) | |
| Patron page, Reservations tab, the reservations table and the results of "Find a title" | Link | | |
| Titles list (`/titles`) | Already | | |
| Return books (`/returns`) and the home card "Check in", the panel of a return | Link | Link | Already; and the line "Reserved for {name} ({card number})" links the patron |
| Return books, "Recent returns" | Link | Link | Already |
| Ready for pickup (`/ready-for-pickup`) | Link | Link | Link: the whole "{name} ({card number})", where today only the name is a link |
| History (`/history`) | Already | Link | Already |
| Home card "Today at the desk" | Already | | Already |
| Home card "Ready for pickup" | Already | | Already |
| Home card "Patrons you opened recently" | | | The whole tile is a link already; the card number under the name changes from grey to the brand colour |

5. **The Patrons list** writes each patron as "{last name}, {first name} {Chinese name} ({card number})", such as "Tan, Mei Ling 陈美玲 (0123)", where today it leaves out the card number. The card number has at least four digits, as everywhere (brief 003, part 2, step 8). A patron without a card number shows no brackets.
6. **The Fines tab** keeps the text "{title} ({barcode})" in the column "Book". The whole text is one link to the title's page.
7. **These stay plain text:** the record's own page (the heading of a patron's page, the heading of a title's page, and the barcodes in that title's "Copies" and on its edit page), the words of a message or a question in a dialog, such as "Checked out: {title} ({barcode}), due {due date}.", and the Telegram bot.

**Opening a link**

10. **A new tab.** Every link to the page of a title or a patron, on every page of Minioasis, opens that page in a new browser tab, and the page that staff clicked on stays open as it was. This covers every link of step 4, the column "Borrower" of a title's "Copies" (brief 027), and the link "Open the title's page" on "Add title" (brief 013). The left menu, the cards of the home page that open a list, and every button, such as "Add patron", "Edit", and "Cancel", still open their page in the same tab. "Find a patron" on the home page is a search and not a link; it opens the patron it finds in a new tab, as brief 047, step 9, says (tundx, 2026-12-31).

**Version label**

8. **The header** of every page shows the text "v 0.1.0" directly to the left of the theme button (the moon or sun icon at the top right), in the small text size and the muted colour. It is not a link and not a button.
9. **The text is fixed.** It is always exactly "v 0.1.0". No build, setting, or response changes it.

## 3. The API and the rules

No route is added. One response field is added. The build commits this change to `contracts/minioasis.openapi.json` first, as brief 015, decision 6, describes; the exact change is ready in the project files as `brief-052/contract-052.patch`.

- `Charge` (the rows of `listPatronCharges`, brief 022) gains the required field `titleId`: Koha's `biblio_id` of the charge's item, as a decimal string, or `null`.

**Koha calls:** none are added. The backend already reads each charge's item from Koha's `GET /items` with the item's bibliographic record embedded, to fill `title` and `barcode`; the same response holds `biblio_id`.

**Rules the backend enforces** (numbered, never renumbered; each one has a test that fails when it is broken):

1. `Charge.titleId` is the `biblio_id` of the item that the charge names. It is `null` exactly when `title` is `null`: when the charge names no item, or Koha no longer holds the item.

**Rules the frontend follows** (each has a test):

2. Every value that step 4 marks "Link" or "Already" is a link to the page that step 2 names, with the style of step 1 on its whole text, when the response holds the record's id. It is plain text when the id is `null`, and a dash is never a link.
3. The Patrons list writes each patron as step 5 says.
4. The header shows exactly "v 0.1.0" to the left of the theme button on every page (steps 8 and 9).
5. Every link of step 10 opens in a new tab, and the menu, the home page cards, and the buttons do not (step 10).

## 4. Decisions

tundx asked on 2026-12-21 that on all pages, titles, barcodes, and patron names with card numbers be links; that the light blue link colour cover the whole text, not only the patron's name; and that a version placeholder beside the "Theme" button always show "v 0.1.0". The rest was decided while this brief was written.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. A barcode opens the page of its copy's title. | A page for each copy. | Minioasis has no page for a copy. The title's page lists every copy with its status, so staff see the copy there. A copy page would be a new feature with its own route. |
| 2. The Fines tab's "{title} ({barcode})" is one link. | Two links side by side. | Both links would open the same page, and one link is easier to click. |
| 3. The backend adds `titleId` to `Charge`. | Leaving fines without links. | The fines row is the only place in step 4 whose response holds no title id. The backend already reads the item with its bibliographic record, so the field needs no new Koha call. |
| 4. The Patrons list gains the card number. | Leaving the list as it is. | tundx asked for "patron names + card key" on all pages, and the list is the one place that shows a patron's name without the card number. Staff often find a patron by card number, and can now see it in the result. The order "{last name}, {first name}" stays, because the list is sorted by last name (brief 049, decision 3). |
| 5. "Reserved for {name} ({card number})" on Return books links the patron. | No link there, as brief 049 left it. | tundx asked for links on all pages. The response already holds the reader's id. |
| 6. Messages, dialog questions, a record's own page, and the Telegram bot get no links. | Links in every text. | A link inside a sentence of a message is easy to miss and could take staff away from an unfinished action. A link to the page that is already open does nothing. The Telegram bot is not a page of Minioasis. |
| 7. The link colour is the brand colour of each theme. | A new light blue. | The brand colour is the light blue `#90CAF9` in the dark theme and the dark blue `#0D47A1` in the light theme. A light blue on the white background of the light theme would be hard to read. |
| 8. The version label is fixed text in the frontend. | Reading the version from `web/package.json` or from the backend. | tundx asked that it always show "v 0.1.0". Its text is tundx's, with a space after "v". When releases get version numbers, a later brief connects the label to them. `web/package.json` keeps its own version. |
| 9. Only links to a title or a patron open a new tab (step 10). | Every link, the menu and the buttons included. | tundx asked on 2026-12-27 that links open a new page, and chose this option. Staff can look up a book or a patron without losing the page they are working on, such as Return books or a patron's page. A new tab for each menu click would pile up tabs, and a "Cancel" in a new tab would leave the form open in the old one. |

**Not included:** a page for a copy; marking the copy in a title's "Copies" when staff arrive from a barcode; links in the Telegram bot.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
