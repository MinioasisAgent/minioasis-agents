- **Access:** Level 1
- **Last Updated:** 2026-12-26

# 045 — Check out a reserved book anyway

- **Status:** built
- **Changed on 2026-12-26:** a copy of a reserved title is checked out without a question while enough other copies stay on the shelf (rules 1 and 6, decision 6).
- **Size:** normal. The feature writes to Koha, so it is not small. It is not risky, because its two Koha writes can stop half-way only in a state that a second press of the same button finishes, and no money is involved.
- **Changes data in Koha:** yes
- **Related:** It changes "Check out" (brief 007, rules 4 to 6, as brief 017 places it) and touches reservations (brief 023): a book set aside for a patron can be taken back into the queue.

The Koha behavior in this brief comes from Koha's source at `v26.11.00` (`Koha/REST/V1/Checkouts.pm`, `add` and `get_availability`; `Koha/REST/V1/Holds.pm`, `edit`; `C4/Reserves.pm`, `ModReserve` and `MoveReserve`) and from two spikes on the test Koha (Koha 26.11, 2026-12-20), which ran every request of part 3 on patrons, a title, and a copy that they created and deleted. The second spike had two patrons in the queue: after the `PATCH` and the check-out, the first kept priority 1 and the second priority 2, and a `PATCH` of a reservation that does not exist answered 404.

## 1. Goal

The library's rule is that a book reserved by another patron is not checked out to anyone else, unless enough other copies stay on the shelf for the patrons who wait (rule 6). In special cases the library allows a borrower to keep such a book, for example a borrower who has used every renewal. Staff then check the book in and check it out again to the same borrower with "Check out anyway". The patron who reserved it stays first in the queue and receives the book at its next check-in.

## 2. What staff do and see

1. **The button.** When "Check out" on the patron's page is refused with `loans.reserved` (brief 007, step 6), the message shows a "Check out anyway" button below the detail. The button sends the barcode that was refused, not the current text of the field.
2. **The question.** "Check out anyway" asks "This book is reserved for another patron. Check it out to {patron name} anyway? The other patron stays first in the queue. If the other patron was told that the book is ready, tell them that it is not." with the buttons "Check out anyway" and "Back".
3. **Checking out.** While the request is in progress, the button reads "Checking out…", and further presses are ignored (`FE-007`). When the book is checked out, the page shows what brief 007, step 5, shows, and reloads "Books on loan".
4. **Refused.** For a 400, 404, or 409 response, the page shows its title and detail, as brief 007, step 6, describes. A second `loans.reserved` shows no "Check out anyway" button.
5. **Failure.** When Koha fails, times out, or cannot be reached, the page shows the failure and the sentence of brief 007, step 7. If the book is not in "Books on loan", staff scan it again and press "Check out anyway" again.

The usual way to reach the button is: staff check the book in on "Return books", where Koha sets it aside for the other patron (brief 008, step 6), and then scan it on the borrower's page.

## 3. The API and the rules

`checkOutBook` (`POST /api/v1/patrons/{id}/loans`, brief 007) gains an optional boolean `checkOutAnyway` in `NewLoan`. A missing value means `false`, which keeps brief 007 unchanged. Any value that is not a boolean gives 400 `invalid_request`, as a barcode that is not a string does. The build commits this field to the contract first, as brief 015, decision 6, describes. No route, response field, or error code is added. The detail of `loans.reserved` stays "This book is reserved for another patron."

**Koha requests** with `checkOutAnyway` `true`, each with the 10-second time limit of brief 001:

- The reads of brief 007: `GET /patrons/{patron_id}`, `GET /items?external_id={barcode}&_match=exact`, and `GET /checkouts/availability`.
- When the book is set aside for another patron: the write `PATCH /holds/{hold_id}` with exactly `{"priority": 1, "expiration_date": null, "item_id": null}`, then `GET /checkouts/availability` again.
- The write `POST /checkouts?confirmation={confirmation_token}`, with the token of the last availability response.

The coder adds `editHold` to `contracts/holds.openapi.json` and the `confirmation` parameter and `confirmation_token` field to `contracts/checkouts.openapi.json` (`EX-002`). The backend never logs the other patron's data, which Koha returns among the confirmations.

**Rules the backend enforces:**

1. Without `checkOutAnyway`, or with `false`, brief 007 applies unchanged, except for rule 6.
2. With `checkOutAnyway` `true`, the backend applies brief 007, rules 1 to 4, but leaves out the codes `RESERVED` and `RESERVE_WAITING`. If another code remains, the response is the row of brief 007, rule 4, for it, and nothing is written. If neither code is present, the loan is made as in brief 007, without a token.
3. If `RESERVE_WAITING` is present, the backend puts that reservation back in the queue first: it takes `reserve_id` from the confirmations and sends the `PATCH` above. Koha then clears the setting aside, removes the copy from the reservation, and makes the reservation first in the queue (`ModReserve` with a priority and no last day). The backend then asks for availability again and applies rule 2 to the new response. It sends the `PATCH` at most once for each request: if `RESERVE_WAITING` is still present, the response is `loans.reserved`, and nothing is checked out.
4. If only `RESERVED` remains, the backend checks the book out with the response's `confirmation_token`. Koha leaves the other patron's reservation in the queue (`MoveReserve`, which the REST API calls without cancelling or reverting).
5. A 404 from the `PATCH` means that the reservation no longer exists; the backend then asks for availability again, as rule 3 says. A refusal of `POST /checkouts` is handled as brief 007, rule 6, describes. Any other Koha response is handled as in brief 001. The backend never repeats a write by itself (`EX-010`).
6. **A spare copy on the shelf** (tundx, 2026-12-26, decision 6). When Koha's availability response for a copy holds only `RESERVED`, with no other blocker or confirmation, the backend reads the title's copies (`GET /biblios/{biblio_id}/items` with `_per_page=-1`) and holds (`GET /holds?biblio_id={biblio_id}&_match=exact&_per_page=-1`). It counts the holds of other patrons whose `status` is null and whose `suspended` is false, and the copies on the shelf other than this one, as brief 023, rule 10, defines them. If there are at least as many such copies as such holds, the backend checks the copy out with the response's `confirmation_token`, as rule 4 does, and staff see no question. Otherwise the response is `loans.reserved`, as brief 007 says, and staff can use "Check out anyway". If a queued hold names this copy, the response is `loans.reserved`, because only this copy can fill that hold.

The test Koha check (`TS-013`) creates and deletes its own patrons, title, and copies. With a reservation set aside for patron B, it checks the copy out to patron A with `checkOutAnyway`, confirms that A has the loan and that B's reservation is first in the queue with no copy, then checks the copy in and confirms that Koha sets it aside for B again. It also checks out with `checkOutAnyway` against a reservation in the queue, and confirms that another block, such as an expired membership, is refused without a write. For rule 6, with two copies on the shelf and one queued reservation by patron B, it checks out the first copy to patron A without `checkOutAnyway` and confirms that B's reservation is still first in the queue, then tries the second copy for patron C and is refused with `loans.reserved`.

## 4. Decisions

1. **Staff decide each exception with "Check out anyway"; the check-in stays automatic** (tundx, 2026-12-20). Reason: in the normal case Koha sets a checked-in book aside for the waiting patron without a click, so no waiting patron is missed when staff forget. The other choice, where staff confirm every setting aside at the check-in, was declined.
2. **The other patron stays first in the queue.** Reason: the exception lets the borrower keep the book longer; it does not take the reservation away. Evidence: on the test Koha, after the `PATCH` the reservation had no status, priority 1, and no copy, and the next check-in set the copy aside for it again.
3. **The setting aside is undone before the loan.** Reason: Koha's REST check-out calls `AddIssue` without its option to revert or cancel, so a reservation set aside for B would stay "ready for pickup" on a copy checked out to A. On the test Koha, the availability response for that copy was `RESERVE_WAITING` before the `PATCH` and `RESERVED` after it.
4. **Every other block is checked before anything is written** (rule 2). Reason: a refusal after the `PATCH` would leave the book out of the pickup list with nobody to check it out to.
5. **"Check out anyway" overrides only a reservation.** Reason: tundx's exception is about reservations. Every other refusal of brief 007, such as debt or the book limit, still applies.
6. **A walk-in patron takes a reserved title's copy without a question while enough copies stay on the shelf** (tundx, 2026-12-26, by a decision card, over a question for every copy and over never asking). Reason: a reservation is for the title, and the patron who reserved needs only one copy (brief 023, decision 2). The question appears on the last copy that the waiting patrons need. Consequence: the reservation stays in the queue, and "To fetch from the shelf" (brief 023) keeps showing the remaining copies.

**Not included:** a charge for the exception. A reserved book is renewed without an exception, up to the renewal limit (brief 023, decision 11). The same `PATCH` could let "Lost" (brief 039, decision 4) work while another patron waits; `docs/ROADMAP.md` lists it. No new package, and no change to `koha-config.md`.

## 5. Failure and retry

- **Koha fails before the `PATCH`.** Nothing changed. Staff press again.
- **Rule 6.** It adds two reads and the one write of brief 007. A failed read writes nothing, and brief 007, part 5, applies to the write; a second scan after a lost response says "Already on loan" or repeats the count.
- **The `PATCH` succeeds, and the check-out fails or its response is lost.** The other patron is first in the queue, and the book is not set aside, so it has left "Ready for pickup". Staff scan the book again: if it was checked out, brief 007 says "Already on loan"; otherwise the response is `loans.reserved` (`RESERVED`), and "Check out anyway" checks it out. If staff decide not to check it out after all, they keep the book for the other patron and check it out to that patron when they come; Koha then fills the reservation (tested on the test Koha). Until then, the book is in the list "To fetch from the shelf" (brief 023, step 11). To put it back on "Ready for pickup", staff press "Set aside" beside its barcode there (brief 023, step 12).

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
