- **Access:** Level 1
- **Last Updated:** 2026-12-14

# 035 — Staff wording, catalogue list tabs, and history filters

- **Status:** approved
- **Size:** small. The feature changes no data in Koha. It changes wording, the layout of one page, and one read of Koha's log.
- **Changes data in Koha:** no
- **Related:** It changes texts of briefs 007, 008, 014, 021, 022, 023, 028, 030, and 031; the page "Catalogue lists" of briefs 026 and 033; the list boxes of brief 032; and the page "History" of brief 034. Brief 034 is not yet in production, so its API can change without a client to update.

## 1. Goal

Staff never read that Koha exists or that the maintainer changes records by hand. The page "Catalogue lists" shows one list at a time. Every list box says that staff can search or add. Staff can filter the history by several events at once and read it oldest first.

## 2. What staff do and see

**Part 1: wording.** tundx asked on 2026-12-14 that no text suggest that the maintainer can do something in Koha. tundx chose, by decision card, that "Tell the maintainer" stays only where something is broken.

1. No text that staff see names Koha. "Tell the maintainer" appears only where something is broken, and never says what the maintainer will do. Where staff can solve the problem in Minioasis, the text says where.
2. These texts change. The backend texts are the `detail` of the error code; the title of each problem stays.

   | Where | Old text | New text |
   | --- | --- | --- |
   | `patrons.unusable_membership_length`, and Add patron | This patron type has no usable membership length. Ask the maintainer. | This patron type has no usable membership length. Tell the maintainer. |
   | `loans.patron_blocked` | Koha does not allow this patron to borrow now, for example because of overdue books or a restriction. | This patron cannot borrow now, for example because of overdue books or a restriction. |
   | `loans.patron_owes` | This patron owes more than Koha allows for borrowing. | This patron owes more than the library allows for borrowing. |
   | `loans.not_for_loan` | This book cannot be checked out: Koha marks it as not for loan, withdrawn, or lost. | This book cannot be checked out, because it is marked as not for loan, withdrawn, or lost. |
   | `loans.refused` | Koha does not allow this loan ({reasons}). Tell the maintainer. | This loan is not allowed ({reasons}). Tell the maintainer. |
   | `renewals.patron_blocked` | Koha does not allow this patron to renew now because of a restriction. | This patron cannot renew now because of a restriction. |
   | `renewals.patron_owes` | This patron owes more than Koha allows for renewing. | This patron owes more than the library allows for renewing. |
   | `renewals.too_soon` | Koha does not allow this book to be renewed yet. | This book cannot be renewed yet. |
   | `renewals.refused` | Koha does not allow this renewal ({reason}). Tell the maintainer. | This renewal is not allowed ({reason}). Tell the maintainer. |
   | `returns.refused` | Koha did not return the book with barcode {barcode}. Tell the maintainer. | The book with barcode {barcode} was not returned. Tell the maintainer. |
   | `titles.copy_reserved` | This copy is reserved for a reader. Ask the maintainer. | This copy has a reservation. Remove it after the reservation is collected or cancelled. |
   | `titles.copy_not_removed` | Koha did not remove this copy. Ask the maintainer. | This copy could not be removed. Tell the maintainer. |
   | `fines.unapplied_credit`, and the Fines tab | This patron has {amount} of credit that Koha has not set against the charges. Tell the maintainer. | This patron has {amount} of credit that has not been set against the charges. Tell the maintainer. |
   | `reservations.patron_owes` | This patron owes more than Koha allows for reserving. | This patron owes more than the library allows for reserving. |
   | `reservations.patron_blocked` | Koha does not allow this patron to reserve now because of a restriction. | This patron cannot reserve now because of a restriction. |
   | `reservations.refused` | Koha does not allow this reservation ({reason}). Tell the maintainer. | This reservation is not allowed ({reason}). Tell the maintainer. |
   | `reservations.ready_for_pickup` | This book is waiting for the patron. Koha cancels the reservation after its last day. | This book is waiting for the patron. The reservation ends after its last day. |
   | Fines tab, below the late books | These amounts are estimates. Koha charges the fine when the book is returned. | These amounts are estimates. The fine is charged when the book is returned. |
   | Ready for pickup, above the list | Koha cancels a reservation in the night after its last day and gives the book to the next patron in the queue. Put back … | A reservation ends in the night after its last day, and the book then goes to the next patron in the queue. Put back … (the rest is unchanged) |
   | Upgrade or renew, after a stopped write | … If the charge "{kind}" is there, Koha recorded it: waive it first. | … If the charge "{kind}" is there, it was recorded: waive it first. |
   | Add title, with no material types | No material types are set up in Koha. Ask the maintainer. | No material types are set up. Tell the maintainer. |
   | Languages box, with no languages | No languages are set up in Koha. | No languages are set up. Tell the maintainer. |
   | Add patron, with no patron types | No patron types are set up in Koha. Ask the maintainer. | No patron types are set up. Add one under Patron types. |
   | Add patron type, below the form | … and a patron type cannot be deleted here. The maintainer does both in Koha. | … and a patron type cannot be deleted. |
   | Add patron, when the outcome is unknown | … do not add again, and tell the maintainer to check the enrolment fee. … | … do not add again, and check the enrolment fee on the patron's Fines tab. … |
   | Patron added, when the payment is not confirmed | The payment of the enrolment fee could not be confirmed in Koha. Koha may hold the fee as owed, and the patron may then be unable to borrow. … | The payment of the enrolment fee could not be confirmed. The fee may be recorded as owed, and the patron may then be unable to borrow. … |
   | Mark lost or Found, after a failure | The change may not have been saved. The table now shows the copy as Koha holds it. | The change may not have been saved. The table now shows the copy's current status. |

3. Any other text that staff see and that names Koha follows step 1 in the same way. The pull request lists each such change.

**Part 2: catalogue lists.**

4. **The page "Catalogue lists"** shows a tab bar with "Publishers", "Sources", "Series", and "Tags", styled as the tab bar of the patron's page (brief 017). "Publishers" is chosen when the page opens. Only the chosen list is shown, and it works as briefs 026 and 033 describe. The tab names the list, so the list needs no heading of its own.
5. Each list keeps its search while staff move between tabs. Back to the page shows the same tab, search, and page.

**Part 3: the list boxes.**

6. **Every box that chooses from a catalogue list** (Publisher, Series, Source, and Tags, on every page) shows "Search or add one" in grey while its text field is empty and, for Tags, no tag is chosen. The texts in the open list, such as "No publishers yet. Type a name to add one.", do not change.

**Part 4: history.**

7. **"Event"** becomes a box in which staff choose several events, as the Languages box works (brief 032, step 3): each chosen event is a label with "×". The choices are those of brief 034, step 4, without "All events". While no event is chosen, the box shows "All events" in grey, and the table shows every event.
8. **"Order"** is a new list after "Event" with "Newest first", chosen when the page opens, and "Oldest first". The row numbers count from the first row in the chosen order.
9. Changing "Event" or "Order" shows page 1.

## 3. The API and the rules

No route changes. `searchHistory` (brief 034) loses `event` and gains `events` and `order`:

- `events` is a list of 0 to 8 values, each one of `checkedOut`, `returned`, `renewed`, `titleAdded`, `copyAdded`, `lostOrFound`, `copyRemoved`, and `titleRemoved`. An empty list means every event.
- `order` is `newestFirst` or `oldestFirst`.

A missing field, a value outside these, or more than 8 values gives `history.invalid_request`, as brief 034 describes. The build commits this change to `contracts/minioasis.openapi.json` first, with the new texts of part 1, as brief 015, decision 6, describes.

**Koha calls,** all reads, as brief 034 describes, with these changes: `q` joins the conditions of the chosen events with "or", and `_order_by` is `-action_id` for `newestFirst` and `+action_id` for `oldestFirst`.

**Rules the backend enforces** (each has a test):

1. A value repeated in `events` counts once, and the answer is the same as with the value once.
2. With `oldestFirst`, the answer holds the same events and total as with `newestFirst`, in the opposite order.
3. No `title` or `detail` in `backend/Minioasis.Api/Resources/errors.en.json` names Koha.

Brief 034, rules 1 to 4, still apply.

**Test Koha check (`TS-013`):** with the events of brief 034's check, a search for `returned` and `checkedOut` returns those two events and no other, and `oldestFirst` returns the same events in the opposite order to `newestFirst`.

## 4. Decisions

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. `events` replaces `event`. | Keeping `event` beside a new list. | One field is simpler for the frontend and the backend. Brief 034 is not in production, so no client depends on `event`. `ready/035-…` must be transferred after `ready/034-history-and-timestamps`. |
| 2. "Tell the maintainer" stays where something is broken. | Removing every mention of the maintainer. | tundx chose this on 2026-12-14, by decision card. Staff must know whom to tell when, for example, a write stops half-way. |
| 3. `titles.copy_reserved` tells staff what to do. | "Ask the maintainer." | Koha refuses to remove a copy with a reservation that is waiting or in the queue (brief 014, rule 6). Staff cancel a reservation in the queue on the patron's page (brief 023), and a reservation that is waiting ends after its last day. |
| 4. Earlier briefs keep their old texts. | Editing the tables of eight briefs. | This brief names each change once, in part 1. The code and the contract hold the current text. |

**Not included:** sorting the history by any column; choosing the order of other lists.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
