- **Access:** Level 1
- **Last Updated:** 2026-12-20

# 046 — "Check in" and "Check out" in every staff text

- **Status:** approved
- **Size:** small. The feature changes no data in Koha. It changes only texts that staff read.
- **Changes data in Koha:** no
- **Related:** It changes texts of briefs 003, 007, 008, 014, 016, 021, 022, 023, 030, 034, 037, 043, and 044. Brief 045 writes its own texts with these words.

## 1. Goal

Staff read one pair of words for the two desk actions: "Check out" when a book leaves with a patron, and "Check in" when it comes back. tundx asked for this on 2026-12-20. Today the patron's page and History already say "Check out", but the other side says "Return", and some texts say "lend" or "borrow".

## 2. What staff do and see

Nothing that staff do changes. Only these texts change.

1. **The page "Return books" becomes "Check in".**

   | Where | Old text | New text |
   | --- | --- | --- |
   | Sidebar, under "Circulation" | Return books | Check in |
   | Heading of the page | Return books | Check in |
   | The button beside "Barcode" | Return | Check in |
   | The panel after a check-in | Returned, or Returned late | Checked in, or Checked in late |
   | Heading of the list | Recent returns | Recent check-ins |
   | The column "Returned" of the list | Returned | Checked in |
   | The list, when it is empty | No returns yet. | No check-ins yet. |
   | After a failure | The book may have been returned. Look for it in Recent returns. If it is not there, scan it again. | The book may have been checked in. Look for it in Recent check-ins. If it is not there, scan it again. |
   | After a failure, with "Damaged" ticked | The book may have been returned and marked damaged. Look for it in Recent returns. If it is not there, tick Damaged and scan it again. | The book may have been checked in and marked damaged. Look for it in Recent check-ins. If it is not there, tick Damaged and scan it again. |

2. **The home page.**

   | Where | Old text | New text |
   | --- | --- | --- |
   | Title of the middle box | Return a book | Check in a book |
   | After a failure in that box | The book may have been returned. Look for it in Recent returns on the page Return books. If it is not there, scan it again. | The book may have been checked in. Look for it in Recent check-ins on the page Check in. If it is not there, scan it again. |
   | Second count | Returned today | Checked in today |

3. **Other pages.**

   | Where | Old text | New text |
   | --- | --- | --- |
   | History: the event, the choice in "Event", and the same event on the home page | Returned | Checked in |
   | Fines tab, after the amount owed | , of which for books not yet returned: {amount} | , of which for books not yet checked in: {amount} |
   | Fines tab, when nothing can be paid | Fines of books not yet returned are paid after the return. | Fines of books not yet checked in are paid after they are checked in. |
   | Fines tab, the charge of a book still on loan | Overdue fine (book not returned) | Overdue fine (book not checked in) |
   | The dialog "Take payment" | … except the fines of books not yet returned. | … except the fines of books not yet checked in. |
   | Terminate, beside the disabled button | Return the patron's books and cancel the reservations first. | Check in the patron's books and cancel the reservations first. |
   | Patron added, when the payment is not confirmed | … and the patron may then be unable to borrow. … | … and the patron may then be unable to check out books. … |

4. **Error texts from the backend.** These are the `title` and `detail` of each code in `backend/Minioasis.Api/Resources/errors.en.json`. A part that is not listed stays as it is.

   | Code | Old text | New text |
   | --- | --- | --- |
   | `returns.refused` | Title "Return refused". Detail "The book with barcode {barcode} was not returned. Tell the maintainer." | Title "Check-in refused". Detail "The book with barcode {barcode} was not checked in. Tell the maintainer." |
   | `patrons.loans_or_reservations` | Return the patron's books and cancel the reservations first. | Check in the patron's books and cancel the reservations first. |
   | `loans.patron_expired` | This patron's membership has expired, so the patron cannot borrow. | This patron's membership has expired, so the patron cannot check out books. |
   | `loans.patron_blocked` | Title "Patron cannot borrow". Detail "This patron cannot borrow now, for example because of overdue books or a restriction." | Title "Patron cannot check out". Detail "This patron cannot check out books now, for example because of overdue books or a restriction." |
   | `loans.patron_owes` | This patron owes more than the library allows for borrowing. | This patron owes more than the library allows for checking out books. |
   | `loans.on_loan_to_another` | This book is on loan to another patron. Record its return first. | This book is on loan to another patron. Check it in first. |
   | `renewals.overdue` | This book is overdue, so it cannot be renewed. Return it first. | This book is overdue, so it cannot be renewed. Check it in first. |
   | `titles.copy_on_loan` | This copy is on loan. Return it first. | This copy is on loan. Check it in first. |
   | `fines.nothing_owed` | This patron has nothing to pay now. Fines of books not yet returned are paid after the return. | This patron has nothing to pay now. Fines of books not yet checked in are paid after they are checked in. |
   | `fines.book_not_returned` | Title "Book not returned". Detail "This fine is still growing, because the book has not been returned. Waive it after the return." | Title "Book not checked in". Detail "This fine is still growing, because the book has not been checked in. Waive it after it is checked in." |
   | `reservations.no_copies` | This title has no copies that can be lent. | This title has no copies that can be checked out. |
   | `reservations.copy_on_shelf` | A copy of this title is on the shelf. Lend that copy instead. | A copy of this title is on the shelf. Check out that copy instead. |

5. Any other text that staff see, including an accessible name such as the form's "Return a book", follows the same words: "check in" for "return", and "check out" for "lend" and "borrow". The pull request lists each such change.

## 3. The API and the rules

No route, field, status, or error code changes. Only texts change. This pull request changes the texts that `contracts/minioasis.openapi.json` quotes in its descriptions and examples, and the generated frontend types that follow from them. It also renames the example "Return books" in `FE-007` to "Check in". No Koha call changes.

**Rules the backend enforces** (each has a test):

1. No `title` or `detail` in `backend/Minioasis.Api/Resources/errors.en.json` contains the words "return", "lend", "lent", or "borrow", in any form or letter case.

## 4. Decisions

| Decision | Instead of | Reason and consequence |
| --- | --- | --- |
| 1. The verb is "check in" and the noun is "check-in", as in "Recent check-ins" and "Check-in refused". | "checkin", or "check in" for both. | Standard English writes the verb as two words and this noun with a hyphen. The other noun stays "checkout", as in "Checkout date" and "Checkouts", which staff already read. |
| 2. "Borrow" also becomes "check out". | Keeping "borrow" in texts about the patron. | tundx asked for consistent words. In standard English a patron also "checks out" a book, so one verb serves both staff and patrons. |
| 3. The noun "loan" stays, as in "Books on loan", "On loan", "Loan days", and "Not for loan". | "Books checked out" and similar. | A loan is the state of a book between check-out and check-in, not an action. Libraries use "on loan" together with "check out" and "check in", and the longer phrases would add nothing. |
| 4. The page address `/returns`, the routes, the codes `returns.*`, the field and event names such as `returned`, and the names in the code stay. | Renaming them to match. | Staff do not read them. A route or a code is a one-way decision, and renaming it gains nothing. The address keeps staff bookmarks working. |
| 5. The patrons' Telegram bot keeps "return", as in "please return them". | Changing the bot's texts too. | Patrons bring books back to the library; checking in is what the desk does. The bot is not the staff application. |
| 6. Earlier briefs keep their old texts. | Editing the tables of thirteen briefs. | This brief names each change once. The code and the contract hold the current text, as brief 035, decision 4, did. |

`ready/046-…` is transferred after `ready/043-home-page` and `ready/044-return-colours-and-damaged`, whose texts it changes.

## Acceptance

<!-- Added at transfer: tundx's report, or the recorded skip. -->
