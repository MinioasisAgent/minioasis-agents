- **Access:** Level 1
- **Last Updated:** 2026-12-20

# 047 — Home page: the "Damaged" box, and opening the one matching patron

- **Status:** draft
- **Size:** normal. The "Damaged" box lets the home page mark a copy damaged in Koha, so the feature is not small. It is not risky, because it adds no new write: the return with "Damaged" is brief 044's, unchanged, and the patron search only reads.
- **Changes data in Koha:** yes, through the existing return of brief 044 only.
- **Related briefs:** 043 (the home page), which this brief changes; 044 (the "Damaged" box on "Return books"); 006, 016, and 025 (the patron search). If brief 046 is accepted first, its wording ("Check in" for "Return") applies to every text that this brief quotes.

## 1. Goal

Staff can mark a damaged book while they return it from the home page, as they can on "Return books". When the text that staff type in "Find a patron" leads to one patron, the home page opens that patron's page at once instead of a list of one.

## 2. What staff do and see

**The "Damaged" box in "Return a book"**

1. The card "Return a book" (brief 043, part 2, step 2) gains the check box "Damaged" to the right of the "Return" button, as on "Return books". When the card is too narrow for one line, the box moves to the next line. It behaves exactly as brief 044, part 2, steps 1 and 2, describes: it starts unticked; ticking or unticking it puts the cursor in the barcode field; it unticks itself after every return that is sent, whatever the answer; and it keeps its state when nothing is sent.
2. The result panel in the card already follows brief 044, steps 3 to 5 (green, yellow, or red), because the card shares the return form of "Return books". This does not change.
3. **A failure after "Damaged" was ticked.** The masked failure is followed by: "The book may have been returned and marked damaged. Look for it in Recent returns on the page Return books. If it is not there, tick Damaged and scan it again." Without the tick, the card keeps its sentence of brief 043, part 2, step 2.

**"Find a patron" opens the one matching patron**

4. Staff type a text in "Find a patron" and press Enter. An empty or white-space-only field still opens nothing (brief 043, rule 3).
5. While the home page searches, the card shows "Searching…" under the field, the field keeps the text, and a second Enter does nothing.
6. **The text is a card number that one patron holds.** When the text, without the white space around it, has only the digits 0 to 9, and exactly one patron has that card number, the patron's page opens. Other patrons whose mobile number contains the same digits do not matter. For example, `12` and `0012` open the page of the patron with card 0012.
7. **Exactly one patron matches.** Otherwise, when the text matches exactly one patron in the search of the Patrons list (brief 006, rule 2), that patron's page opens. For example, a name that only one patron has opens that patron's page.
8. **No patron, or more than one.** In every other case, the Patrons list opens with the text in its field, as brief 043 describes now. It shows "No patron matches this search." when nothing matches.
9. **A failure.** When a search fails or is refused (for example, Koha cannot be reached, or the text has more than 100 characters), the Patrons list opens with the text, as in step 8. The list searches again and shows its own failure or refusal, as brief 016 describes.
10. The patron's page opened in steps 6 and 7 is the normal patron page (`/patrons/{id}`). It adds the patron to "Patrons you opened recently", and Back returns to the home page. The text that staff typed never appears in the address (brief 043, part 4).

The Patrons list itself does not change: it always shows a list, also for one match.

## 3. The API and the rules

No route, field, error code, or contract changes, and the backend does not change. The home page uses these existing routes:

| Part | Route | Koha |
| --- | --- | --- |
| "Damaged" | `POST /api/v1/returns` with `damaged` (brief 044) | write, unchanged |
| Step 6 | `POST /api/v1/patrons/search` with `text` empty, `advanced` holding only `cardNumber`, `page` 1, `pageSize` 1 | read |
| Step 7 | `POST /api/v1/patrons/search` with the typed `text`, `page` 1, `pageSize` 1 | read |

Both searches return `total` and at most one patron, whose `id` opens the patron's page. The backend excludes the service account from both, as for every patron search (brief 006, rule 3). The search text goes only in the request body, never in the address or a log.

**Rules the frontend follows** (numbered, never renumbered; each one has a test that fails when it is broken). The backend enforces no new rule; the frontend only chooses which page to open.

1. The "Damaged" box of the home card follows brief 044, part 2, steps 1 and 2, and sends its state with the barcode.
2. After a failure with "Damaged" ticked, the card shows the sentence of step 3.
3. For a text that is digits only, the home page sends the card number search of step 6 first. When its `total` is 1, the patron's page opens and no other search is sent.
4. Otherwise the home page sends the search of step 7. When its `total` is 1, the patron's page opens.
5. In every other case, including a failure or a refusal of either search, the Patrons list opens with the text, as brief 043 describes.
6. While a search runs, a second Enter sends nothing.

## 4. Decisions

tundx asked on 2026-12-20 for a "Damaged" box on the home page, and for "Find a patron" to open the patron's page "if and only if there is only ONE matching entry".

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. A card number that one patron holds opens that patron, even when other patrons' mobile numbers contain the digits (tundx's choice on a decision card, 2026-12-20). | Opening a patron only when the whole search finds one. | The search matches a card number whole but a mobile number by any part (brief 006, rule 2). Card numbers have at most four digits, so a typed card number is often part of other patrons' mobile numbers, and the literal rule would seldom open the patron. Staff most often type a card number. |
| 2. The jump happens on the home page only. The Patrons list still shows a list for one match. | Jumping from the Patrons list too. | tundx asked for the home page. tundx's decision of 2026-12-08 that a search always shows a list (brief 006) stays for the Patrons list, which staff also use to browse. This replaces brief 043's decision "Find a patron always opens the list". |
| 3. The frontend uses the existing search route twice, with a page of one patron. | A new backend route that answers "the one patron, or none". | The existing route already gives `total` and the patron's `id`, so no backend or contract change is needed. Choosing which page to open is a screen choice, not a library rule: which patrons match stays the backend's (`CLAUDE.md`, section 1). One extra read for a digits-only text costs nothing that one staff member would notice. |
| 4. Any failure opens the Patrons list. | Showing the failure in the home card. | The Patrons list already shows every failure and refusal, so the home card needs no failure display of its own. The cost is one more read after a failure. |
| 5. The "Damaged" box is the same box as on "Return books". | A different behaviour on the home page. | The home card shares the return form of "Return books" (brief 043), and staff expect one behaviour. |

**Left out:** a jump in "Find a title"; any change to the Patrons list, to "Return books", or to the backend. The brief needs no new package.

## 5. Failure and retry

The return with "Damaged" is brief 044's, unchanged, so brief 044, part 5, holds here. After a failure with the tick, the card sends staff to Recent returns on the page "Return books". If the book is not there, staff tick "Damaged" and scan it again; the second attempt skips the mark if it was recorded and returns the book (brief 044, rule 5).

The patron searches only read. A failed search opens the Patrons list, which shows the failure, and nothing is written.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
