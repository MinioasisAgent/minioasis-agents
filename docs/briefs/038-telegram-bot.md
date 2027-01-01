- **Access:** Level 1
- **Last Updated:** 2026-12-31

# 038 — Telegram bot for patrons

- **Status:** built
- **Changed on 2026-12-26:** the text for `reservations.copy_on_shelf` is removed, because brief 023 no longer refuses a reservation while a copy is on the shelf (brief 023, decision 3). A patron can now reserve such a title from the bot, and the reminder of step 11 tells the patron when staff have set the copy aside.
- **Changed on 2026-12-27:** `/reservation` shows the state of each reservation, and the answer to "Reserve this book" gives the patron's place in the queue (steps 6 and 9; tundx, 2026-12-27). A reservation that waits in the queue shows no date, because it does not expire.
- **Changed on 2026-12-28:** the bot tells a registered patron at once when staff check a book out or in, when a reserved book is ready for collection, when staff cancel or place a reservation, when the patron's place in a queue changes, and when staff record money for the patron: a payment, a waiver, a membership fee, or the end of a membership with its deposit (step 13; tundx, 2026-12-28). A book that Koha passes on to the next patron overnight is announced at 07:00 (step 14). The ready reminder of step 11 gives the last day for collection. For the notices, `Minioasis.Application` gains one notification port, so the bot is no longer entirely self-contained (part 3, "Where the rules live").
- **Size:** normal. The bot renews loans and places reservations in Koha, so it is not small. It is not risky, because each of those writes is one existing use case that either succeeds or changes nothing, and the patron can simply send the command again.
- **Changes data in Koha:** yes, through the existing use cases `RenewLoanUseCase` and `PlaceReservationUseCase` only. The bot stores nothing in Koha.

## 1. Goal

Patrons can use a Telegram bot to see their loans, renew them, see and place reservations, search the catalogue, receive daily reminders, and receive a notice as soon as staff change one of their loans or reservations, so that the old system's bot can be retired. The bot is a temporary stand-in for a public website, so it is kept as simple as possible.

## 2. What patrons do and see

The bot behaves like the old system's bot (`MinioasisBot.java`, the hotfixed version that tundx provided). Each command below is a Telegram message that the patron sends. A command from a chat that is not registered, other than `/start`, `/help`, `/register`, `/search`, and `/publisher`, receives "Member not found. Send /register first."

1. `/start` and `/help` answer with the list of commands.
2. `/register` answers with the instructions to send `reg#<card number>#<mobile>`, for example `reg#0415#0124444333`. A chat that is already registered receives "Already registered."
3. `reg#<card number>#<mobile>` (also `Reg#`) registers the chat. A chat that is already registered receives "Already registered.", and its link does not change (rule 2). Otherwise the backend finds the patron by card number and compares the mobile (rule 1). On a match it saves the link and answers "Registration successful." Otherwise it answers "Registration failed: no member found with this card number and mobile."
4. `/due` lists the patron's loans with title, due date, number of renewals, and an "(overdue)" mark, followed by the card number, the membership expiry date, and today's date.
5. `/renew` renews every loan of the patron, one at a time, through `RenewLoanUseCase`. The patron receives one line for each loan: "renewed, due <date>", or "not renewed:" followed by the patron text for the refusal code (table in part 3). The last line is "Check your loans: /due".
6. `/reservation` lists the patron's reservations, or answers "You have no reservation." Each reservation shows its title, its reservation date, and one line for its state, as `ListPatronReservationsUseCase` reports it:
    - waiting in the queue: "Number {n} in the queue", where {n} is the patron's place, so that 1 means nobody is ahead. The line is the same whether every copy is checked out or a copy is on the shelf and not yet set aside;
    - ready for collection: "Ready for collection until {last day}";
    - any other state: "Being set aside for you".

    For example:

    ```
    1. The Hobbit
        Reserved: 2026-12-20
        Number 3 in the queue
    2. Dune
        Reserved: 2026-12-18
        Ready for collection until 2027-01-02
    ```
7. `/search <words>` searches titles by title and author; `/publisher <words>` searches by publisher. The answer shows five titles per page, numbered, with buttons for the numbers and for the previous and next pages. A page button edits the same message. Telegram limits a button's data to 64 bytes, so the bot keeps each chat's last search words in memory, and a page button carries only the page number. A page button of an earlier search, or one pressed after the backend restarted, answers "Please search again."
8. A number button shows the title: title, author, publisher, and one status line for each copy. The bot sends the standard cover photo (the same size as the title page) with this text when the title has a cover; otherwise, or if the cover cannot be read, it sends the text alone. The answer always has a "Reserve this book" button. Whether the title may be reserved is decided by `PlaceReservationUseCase` when the button is pressed, so the bot holds no rule about it.
9. "Reserve this book" places a reservation through `PlaceReservationUseCase` for the registered patron, and answers "Reserved. You are number {n} in the queue. /reservation" when the new reservation waits in the queue, "Reserved. /reservation" in any other state, or "Reservation failed:" followed by the patron text for the refusal code (table in part 3). An unregistered chat receives "Member not found. Send /register first."
10. `/settings` shows the reminder setting and the commands `/reminder_on` and `/reminder_off`, which switch the daily loan reminder on or off and answer "Reminder ON" or "Reminder OFF".
11. Every day at 21:00 sharp, at the library's local time (`MINIOASIS_TIME_ZONE`), the bot sends three reminders, in this order:
    - To each registered patron with the reminder switched on, the loans that are overdue or due within `MINIOASIS_TELEGRAM_REMINDER_DAYS` days (3 if unset), with "Reminder: books not yet due can be renewed with /renew. Overdue books cannot be renewed; please return them to the library."
    - To each registered patron with a reservation ready for collection, "Your reservation <title> is ready for collection until <last day>." This is sent every day while the reservation stays ready.
    - To each registered patron whose membership expires in exactly 14 or exactly 7 days, "Your membership <card number> expires on <date>."
12. When Koha cannot be reached, a command receives "The library system is not available. Please try again later." A failed reminder run is logged and tried again the next day.
13. As soon as staff finish one of the actions below, the bot sends a notice to every chat registered for the patron concerned. Notices are always sent: `/reminder_off` does not stop them, and there is no other switch (tundx, 2026-12-28).

    | Staff action | Who receives it | Notice |
    | --- | --- | --- |
    | Check out a book | The borrower | "Checked out: {title}. Due {due date}." |
    | Check in a book | The patron who had the book | "Checked in: {title}." |
    | A check-in, or the button "Set aside", sets a copy aside for a reservation | The patron who reserved it | "Your reservation {title} is ready for collection until {last day}." |
    | Cancel a reservation | The patron who reserved | "Your reservation {title} was cancelled." |
    | Place a reservation on the staff screen | The patron who reserved | "Reserved: {title}. You are number {n} in the queue." when it waits in the queue, otherwise "Reserved: {title}." |
    | "Check out anyway" (brief 045) takes a book that was ready for another patron | The patron whose book it was | "Your reservation {title} is no longer ready for collection. You are number 1 in the queue." |
    | Any action above that changes the places in a title's queue (rule 7) | Each other patron whose place changed | "Your reservation {title}: you are now number {n} in the queue." |
    | Pay fines (brief 022) | The patron | "Payment received: {amount}. Thank you." |
    | Waive a charge (brief 022) | The patron | "Waived: {charge}, {amount}." {charge} is the charge as the Fines tab names it. |
    | Renew a membership (brief 029) | The patron | "Membership renewed. Fee paid: {fee}. Your membership now expires on {expiry date}." When a terminated patron rejoins: "Welcome back. Paid: fee {fee} and deposit {deposit}. Your membership expires on {expiry date}." |
    | Upgrade a membership (brief 029) | The patron | "Membership changed to {patron type}. Fee paid: {fee}. Your membership expires on {expiry date}." |
    | Terminate, "Deposit withdrawn" (brief 030) | The patron | "Your membership has ended. Your deposit of {deposit} paid fines of {owed}, and {deposit − owed} was handed back to you." When the patron owed more than the deposit: "Your membership has ended. Your deposit of {deposit} paid part of your fines of {owed}, and you paid the remaining {owed − deposit}." |
    | Terminate, "Deposit donated" (brief 030) | The patron | "Your membership has ended. Your deposit of {deposit} paid fines of {owed}. You donated {donated} to the library, and {deposit − owed − donated} was handed back to you. Thank you." |
    | Terminate, "Rules broken" (brief 030) | The patron | "Your membership has ended. The library keeps your deposit of {deposit}, and fines of {owed} are still owed." |

    In the notices above, {deposit} is the deposit held for a termination and the deposit collected for a rejoining patron (brief 060, rule 10). "Collect", "Hand back", and "Finish" on the Fines tab send no notice.

    In the money notices, the part about fines is left out when the patron owed nothing, and an amount of 0 handed back is left out. A notice is sent only when the action finished every write; an action that stopped half-way (brief 029, part 5; brief 030, part 5) sends nothing, because staff repeat it.

    A reservation placed in the bot receives only the answer of step 9, not a second notice. A renewal by staff and marking a book lost send no notice. When a value that a notice names is unknown, the notice leaves it out, as `/reservation` does: for example "Your reservation {title} is ready for collection." without a last day.
14. When a patron does not collect a ready book in time, Koha cancels the reservation overnight and sets the copy aside for the next patron in the queue (rule 7). No staff action happens, so no notice is sent at that moment. The patron who did not collect the book receives no notice: the ready notice and the reminder of step 11 gave the last day (tundx, 2026-12-28). Every day at 07:00, at the library's local time, before the library opens, the bot sends the ready notice of step 13 for each reservation that became ready that day, and the queue notice to every patron still waiting for the same title.

## 3. The API and the rules

The bot adds no HTTP route, and `contracts/minioasis.openapi.json` does not change. The bot calls `Minioasis.Application` only. It never calls the HTTP API, and it never calls Koha directly.

**Koha operations**, all through Application:
- Read, all existing: search patrons by card number and by expiry date (`SearchPatronsUseCase`), get a patron (`GetPatronUseCase`), list a patron's loans (`ListPatronLoansUseCase`), list a patron's reservations (`ListPatronReservationsUseCase`), list ready reservations (`ListReadyReservationsUseCase`), search titles (`SearchTitlesUseCase`), get a title with its copies (`GetTitleUseCase`), and read a cover (`GetTitleCoverUseCase`).
- Write, all existing: renew a loan (`RenewLoanUseCase`), place a reservation (`PlaceReservationUseCase`).
- The notices of steps 13 and 14 need no new Koha code. Where the use case does not already hold a value, such as the last day of a ready reservation or the new places in a queue, the notice reads the title's reservations after the action, with the existing read of `ITitleShelfGateway`, in the background, so that the staff action does not wait for it.
- A check-out can fill the borrower's own reservation of the title that still waits in the queue (Koha's `MoveReserve`), and Koha's answer does not say so. `CheckOutBookUseCase` therefore reads the borrower's reservations before the check-out, with the existing `IListPatronReservationsGateway`: one more Koha call for each check-out. If that read fails, the check-out goes ahead and sends only the check-out notice.
- The 07:00 run of step 14 reads the ready reservations with `ListReadyReservationsUseCase` and keeps those whose day of setting aside is today.
- The loan reminder of step 11 reads the loans of each registered patron, one patron at a time, with `ListPatronLoansUseCase`. This costs one Koha call per registered patron each night, and it needs no new Koha code.

**Logging.** The bot logs the chat id, the patron's card number when the chat is registered, the command name, and the outcome (tundx, 2026-12-17). It never logs a mobile, a name, or the text of a message. For a notice of steps 13 and 14, it logs the chat id, the card number when the notice holds it, the kind of notice, and the outcome.

**Where the rules live.** The bot is self-contained except for one notification port: deleting the project `Minioasis.Telegram`, its line in the backend's startup, and its settings removes every piece of the bot except that port in `Minioasis.Application`, whose default implementation does nothing (tundx, 2026-12-17 and 2026-12-28). After each successful staff action of step 13, the use case tells the port what happened, to which patron, and for which title; it knows nothing about Telegram. `Minioasis.Telegram` implements the port and decides which chats receive a notice. Every library rule, such as whether a loan may be renewed or a title reserved, stays in `Minioasis.Application`, and the bot reuses those use cases. This brief adds nothing to `Minioasis.Koha` or `Minioasis.Files`. The rules about Telegram itself are in `Minioasis.Telegram`: the chat links in the SQLite file, the registration check (rule 1), which patron a chat acts for (rule 3), and who receives each reminder of step 11.

**Rules the backend enforces:**

1. Registration succeeds only when a patron has exactly the given card number and the digits of the given mobile equal the digits of that patron's mobile. Card numbers are compared as numbers, so `0415` matches card number `415`. A Koha mobile that holds two numbers or a country code does not match; staff correct the patron's mobile.
2. One chat is linked to one patron, and a registered chat cannot register again. A patron may be linked from more than one chat.
3. Every command except `/start`, `/help`, `/register`, `reg#`, `/search`, `/publisher`, and a number or page button acts only for the patron linked to the chat that sent it.
4. Renewal and reservation follow exactly the rules of the staff screens, because the bot uses the same use cases.
5. Chat ids are 64-bit integers (`long`) everywhere.
6. Text that comes from Koha, such as a title, is escaped before it is sent, so that a title with `*`, `_`, or `<` cannot break a message.
7. A reservation leaves its title's queue when it is set aside, cancelled, or filled by a check-out. Koha then moves every reservation behind it up one place: `ModReserveAffect` (set aside), `Koha::Hold->cancel`, and `Koha::Hold->fill` each call `C4::Reserves::FixPriority` for the title (Koha 26.11 source). A ready reservation has no place in the queue, so collecting it moves nobody. When an uncollected ready reservation is cancelled overnight, Koha sets the copy aside for the next patron (`ExpireReservesAutoFill`, koha-config.md), so the patrons behind move up (step 14). "Check out anyway" puts the other patron's ready reservation back as number 1, so every waiting patron moves down one place. A patron receives the queue notice only when the place changed. The build confirms these behaviors on the test Koha.

**Patron texts for refusal codes.** The bot holds these texts itself, because the texts of `errors.en.json` address staff. Any other code gives "Please contact the library."

| Code | Patron text |
| --- | --- |
| `renewals.limit_reached` | No renewals left. |
| `renewals.reserved` | Another patron has reserved this book. |
| `renewals.overdue` | The book is overdue. Please return it to the library. |
| `renewals.too_soon` | It is too early to renew this book. |
| `renewals.patron_expired`, `reservations.patron_expired` | Your membership has expired. |
| `renewals.patron_owes`, `reservations.patron_owes` | You owe the library money. Please pay at the library. |
| `renewals.patron_blocked`, `reservations.patron_blocked` | Please contact the library. |
| `reservations.already_reserved` | You have already reserved this book. |
| `reservations.limit_reached` | You have reached your reservation limit. |
| `reservations.no_copies` | This book has no copies. |

## 4. Decisions

| Decision | Who and why |
| --- | --- |
| The bot runs inside the backend's process, as a hosted service that the backend starts only when `MINIOASIS_TELEGRAM_BOT_TOKEN` is set. | tundx, 2026-12-17. This is the simplest deployment, and the bot reuses the existing use cases. |
| The bot and its storage are a new project, `Minioasis.Telegram`, which owns everything about Telegram. The bot is one file, `MinioasisBot.cs`. `Minioasis.Telegram` calls only use cases of `Minioasis.Application` and keeps its SQLite file to itself, so that removing the project leaves no bot code anywhere else, except the notification port of part 3, which then does nothing. | tundx, 2026-12-17: all traffic passes through `Minioasis.Application` (hexagonal architecture), with one bot file and few helper classes. tundx, 2026-12-28: the port for the notices of step 13. |
| The chat links are kept in one SQLite file, not in Koha. | tundx, 2026-12-17: "Do not touch my Koha"; SQLite chosen over PostgreSQL because one small table does not justify a database server. |
| The table is `telegram_chat`: `chat_id` (integer, primary key), `patron_id` (the Koha patron number, integer), `reminder` (0 or 1, default 1), `registered_at` (ISO 8601 text, in UTC). The bot creates it when the file is new. | Coordinator. The patron number does not change when a card number is reissued. tundx copies the old `telegram_user` rows into this table before the test week, mapping each card key to its patron number. |
| New packages: `Telegram.Bot` 22.x and `Microsoft.Data.Sqlite`. No Entity Framework. | tundx chose `Telegram.Bot` on 2026-12-17. Plain SQL needs no ORM for one table. |
| The Telegram server address is a setting, `MINIOASIS_TELEGRAM_API_URL`. When it is unset, the bot uses Telegram's own server. | tundx's proxy emulates Telegram during the test week of 6 to 12 January 2027. `Telegram.Bot` keeps only the scheme, host, and port of this address, so the proxy must answer at `/bot<token>/<method>` (`TelegramBotClientOptions` in the package source). |
| The bot fetches messages with `getUpdates` (long polling). It also calls `sendMessage`, `editMessageText`, `sendPhoto` (multipart upload), and `answerCallbackQuery`. | Long polling needs no public address, which suits a backend that listens on localhost only. tundx's proxy must answer these five methods. `sendPhoto` names the file `attach://0` in the field `photo` and sends it as the part `0`. The proxy should hold `getUpdates` open for the request's `timeout`, or the bot asks again without pause. The token must have the form `<digits>:<text>`, or `Telegram.Bot` refuses it. |
| New settings: `MINIOASIS_TELEGRAM_BOT_TOKEN`, `MINIOASIS_TELEGRAM_API_URL`, `MINIOASIS_TELEGRAM_DB_PATH` (required when the token is set), and `MINIOASIS_TELEGRAM_REMINDER_DAYS`. `docs/deploying.md` gains a volume for the SQLite file. | Coordinator. They follow the existing `MINIOASIS_` names. |
| Messages use Telegram's HTML formatting with escaping (rule 6), not the old bot's Markdown. | Coordinator. A title that contains `_` made the old bot's message fail. |
| Staff actions tell the bot through a port in `Minioasis.Application`, rather than the bot asking Koha for changes every minute. `PlaceReservationRequest` may say who placed the reservation, so that a placement from the bot sends no second notice. | tundx, 2026-12-28. The same port carries every notice of step 13, so the notice texts live in one place in `Minioasis.Telegram`; the notices are not stored, because Minioasis keeps no database of its own (tundx, 2026-12-12) and the patron's Telegram chat already holds every notice. Koha writes reservation events to its log only when its setting `HoldsLog` is on, which koha-config.md does not ask for, and Minioasis has no code to read them. Without the log, the bot would have to read every registered patron's reservations every minute: notices would come late, Koha would get many calls, and the code would be much larger. |
| The overnight hand-on of step 14 is announced at 07:00, a fixed time in the code. | tundx, 2026-12-28. Koha's Debian package runs `cancel_expired_holds.pl` with the daily cron jobs, at about 06:25 by default, so 07:00 follows it and comes before the library opens. A book that staff set aside before 07:00 would be announced twice; staff do not work before the library opens. |
| Notices are sent in the background. The staff action does not wait for Telegram, and staff never see a Telegram failure. A notice that is waiting when the backend stops is lost. | Coordinator. Staff work must not slow down or fail because of the bot. A lost notice costs little, because the patron can see every loan and reservation with `/due` and `/reservation`. |
| Standard cover photos are WebP and are sent as they are. | Telegram's acceptance of WebP through `sendPhoto` is not proven. Step 8 falls back to text if the upload fails. |

**Known risk, accepted with this brief.** Anyone on Telegram can message the bot, and `reg#` attempts are not limited. Someone who knows a patron's mobile could try card numbers until one matches, and then see that patron's loans and reservations. The old bot has the same risk. Since 2026-12-28, such a person also receives that patron's notices as they happen. `CLAUDE.md`, section 2, names the bot as the one exception to "no anonymous users".

**Left out.** These are recorded in `docs/ROADMAP.md`:
- Announcements (`/sendall`), dropped by tundx on 2026-12-17.
- The settings for announcements, events, new releases, articles, and promotions, which no feature of the old bot used.
- "Renew all" in one step.
- A staff page that lists, searches, and deletes Telegram links. Until it exists, tundx edits the SQLite file directly.

## 5. Failure and retry

- **Renew.** Each loan is renewed by its own call. If Koha fails half-way, some loans are renewed and the rest are not. The patron sees which loans were renewed and may send `/renew` again. A loan renewed twice is refused by the renewal rules when no renewal is left, as on the staff screens.
- **Reserve.** One call places the reservation or does nothing. A second press of the button receives the refusal of `PlaceReservationUseCase` if a reservation already exists.
- **Register.** The link is saved only after the match succeeds. If the save fails, the patron receives "Registration failed. Please try again later." and may register again.
- **Notices.** A staff action that fails sends no notice. Each notice is sent once. If Koha fails while a notice reads a title's reservations, the notices that need that read are not sent and the failure is logged; the staff action has already succeeded. If the 07:00 run cannot reach Koha, it is logged and not repeated; the reminder of step 11 still tells the patron that evening.
- **Telegram fails.** If a message cannot be sent, the bot logs the failure and continues with the next message. A reminder that could not be sent is not repeated that day.

## Acceptance

