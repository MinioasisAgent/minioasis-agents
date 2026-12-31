- **Access:** Level 1
- **Last Updated:** 2026-12-31

# 047 — Home page: "Check in" with the "Damaged" box, and "Find a patron" by card number

- **Status:** built
- **Size:** normal. The "Damaged" box lets the home page mark a copy damaged in Koha, so the feature is not small. It is not risky, because it adds no new write: the return with "Damaged" is brief 044's, unchanged, and the patron search only reads.
- **Changes data in Koha:** yes, through the existing return of brief 044 only.
- **Changed on 2026-12-31:** "Find a patron" opens the patron's page in a new browser tab, and the home page stays open (part 2, step 9; part 3, rules 4 and 7; decision 6; tundx, 2026-12-31). The API and the backend do not change.
- **Related briefs:** This brief changes brief 043 (the home page). It also extends brief 044, whose "Not included" line kept the "Damaged" box to "Return books". It uses the patron search of briefs 006 and 025. If brief 046 is accepted, its wording ("check in" for "return") applies to every text that this brief quotes, except the card's title, which this brief sets.

## 1. Goal

Staff can mark a damaged book while they check it in from the home page, as they can on "Return books". Staff type or scan a patron's card number in "Find a patron", and the home page opens that patron's page at once in a new browser tab.

## 2. What staff do and see

**The card "Check in"**

1. The middle card of the home page (brief 043, part 2, step 2) is titled "Check in", and the form's accessible name is "Check in". The card's other texts do not change.
2. The card gains the check box "Damaged" to the right of its button, as on "Return books". When the card is too narrow for one line, the box moves to the next line. It behaves exactly as brief 044, part 2, steps 1 and 2, describes: it starts unticked; ticking or unticking it puts the cursor in the barcode field; it unticks itself after every return that is sent, whatever the answer; and it keeps its state when nothing is sent.
3. The result panel in the card already follows brief 044, steps 3 to 5 (green, yellow, or red), because the card shares the form of "Return books". This does not change.
4. **A failure after "Damaged" was ticked.** The masked failure is followed by: "The book may have been returned and marked damaged. Look for it in Recent returns on the page Return books. If it is not there, tick Damaged and scan it again." Without the tick, the card keeps its sentence of brief 043, part 2, step 2.

**"Find a patron" by card number**

5. The card "Find a patron" accepts only a card number. Its placeholder is "Card number", and no line is shown under the field. The cursor is still in this field when the page opens.
6. Staff type or scan a card number and press Enter. An empty or white-space-only field still opens nothing (brief 043, rule 3). White space around the text is ignored.
7. **Not a card number.** When the text holds anything other than the digits 0 to 9, the card shows under the field, in red: "Type the card number in digits only." Nothing is sent. The message goes as soon as staff change the text.
8. **Searching.** While the home page searches, the card shows "Searching…" under the field, the field keeps the text, and a second Enter does nothing. If staff leave the home page before the answer, the answer opens nothing.
9. **The patron is found.** Leading zeros are ignored, so `12`, `012`, and `0012` all find the patron with card 0012. The patron's page (`/patrons/{id}`) opens in a new browser tab, and the browser shows that tab. The home page stays open in its own tab, and its field is empty again with the cursor in it, ready for the next card. The new tab opens only after the search has found the patron, so steps 7, 10, and 11 never open a tab. If the browser blocks the new tab, the patron's page opens in the same tab instead. The patron's page adds the patron to "Patrons you opened recently", which the home page shows the next time it is opened or reloaded.
10. **No patron has the card number.** The card shows under the field, in red: "No patron has this card number." The field keeps the text, so that staff can correct it. The message goes as soon as staff change the text.
11. **A failure.** When the search fails or is refused, the card shows the masked failure under the field, as other cards of the home page do. The field keeps the text, and staff press Enter to try again.

The card number never appears in the address. The Patrons list does not change, and staff still search by name, IC, or mobile number there.

## 3. The API and the rules

No route, field, error code, or contract changes, and the backend does not change. The home page uses these existing routes:

| Part | Route | Koha |
| --- | --- | --- |
| "Check in" with "Damaged" | `POST /api/v1/returns` with `damaged` (brief 044) | write, unchanged |
| "Find a patron" | `POST /api/v1/patrons/search` with `text` empty, `advanced` holding only `cardNumber`, `page` 1, `pageSize` 1 | read |

The backend matches `cardNumber` as brief 006, rule 2.1, describes: digits only, compared whole, without leading zeros. It excludes the service account (brief 006, rule 3). The card number goes only in the request body, never in the address or a log.

**Rules the frontend follows** (numbered, never renumbered; each one has a test that fails when it is broken). The backend enforces no new rule.

1. The "Damaged" box of the card "Check in" follows brief 044, part 2, steps 1 and 2, and sends its state with the barcode.
2. After a failure with "Damaged" ticked, the card shows the sentence of step 4.
3. A text that, without the white space around it, is not digits only sends nothing and shows the message of step 7.
4. A text of digits sends the search above. When its `total` is 1, the page of the one patron in the answer opens in a new tab, and the field of "Find a patron" becomes empty.
5. When `total` is not 1, the card shows the message of step 10. Koha keeps card numbers unique, so a `total` above 1 does not happen.
6. While a search runs, a second Enter sends nothing. An answer that arrives after staff left the home page opens nothing.
7. When the browser blocks the new tab, the patron's page opens in the same tab.

## 4. Decisions

tundx asked on 2026-12-20 for a "Damaged" box on the home page, for the card to be titled "Check in", and for "Find a patron" to accept only the card number, ignore leading zeros, and open the patron's page only when one patron matches.

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. "Find a patron" on the home page searches by card number only. | The search by card number, name, IC, or mobile number of brief 043. | tundx's decision. A patron at the desk shows the card, and a card number finds at most one patron, so the home page can open the patron at once. A search by any part of a mobile number would often find several patrons for a short card number. Staff search by other fields on the Patrons list. This replaces brief 043's decision "Find a patron always opens the list". |
| 2. The card is titled "Check in". | "Return a book" (brief 043), or "Check in a book" (draft brief 046). | tundx's decision. |
| 3. The frontend uses the existing advanced search with only `cardNumber`. | A new backend route that answers "the patron with this card number, or none". | The existing route already matches a card number as brief 006 does, and returns `total` and the patron's `id`, so no backend or contract change is needed. The frontend's check that the text is digits only is a check of the form (`FE-002`); which patron holds the card number stays the backend's decision. |
| 4. No match and a failure show in the card. | Opening the Patrons list. | The Patrons list would only repeat the same search. Staff stay at the desk with the card in their hand and correct the number. |
| 5. The "Damaged" box is the same box as on "Return books". | A different behaviour on the home page. | The home card shares the form of "Return books" (brief 043), and staff expect one behaviour. |
| 6. A found patron opens in a new tab, and in the same tab only when the browser blocks the new one. | Opening the patron in the same tab, as this brief said until 2026-12-31. | tundx's decision of 2026-12-31. The home page stays ready for the next patron, as it does after a click on a patron's link (brief 052, step 10). Chrome lets a page open a tab for about 5 seconds after staff press Enter: in a test in Chromium 159 on 2026-12-31, a tab opened 4 seconds after Enter and was blocked 6 seconds after it. A search is normally faster than that. After a slower one, staff still reach the patron, and Back returns to the home page. |

**Left out:** any change to the Patrons list, to "Return books", or to the backend; a search by name, IC, or mobile number on the home page; a jump in "Find a title". The brief needs no new package.

## 5. Failure and retry

The return with "Damaged" is brief 044's, unchanged, so brief 044, part 5, holds here. After a failure with the tick, the card sends staff to Recent returns on the page "Return books". If the book is not there, staff tick "Damaged" and scan it again; the second attempt skips the mark if it was recorded and returns the book (brief 044, rule 5).

The patron search only reads. A failed search shows its failure in the card, nothing is written, and staff press Enter to try again.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
