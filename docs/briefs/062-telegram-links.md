- **Access:** Level 1
- **Last Updated:** 2027-01-01

# 062 — Telegram links in MariaDB, and the page "Telegram"

- **Status:** approved
- **Size:** normal. The feature adds a database and changes where the patrons' Telegram bot keeps its links, so it is not small. It is not risky, because it writes nothing to Koha and a patron whose link is lost can register again in a minute.
- **Changes data in Koha:** no
- **Related briefs:** This brief replaces the SQLite file of brief 038 and builds the staff page that brief 038 left out. Brief 038 is changed in the same pull request. The typed confirmation is that of brief 014, part 2, step 7.

## 1. Goal

Staff see which Telegram chats are linked to which patrons and remove a link, as they could in the old system. The links are kept in a dedicated MariaDB, because the bot is now a long-term part of Minioasis.

A **link** is one record of the table `telegram_chat`: one Telegram chat, the patron it acts for, and its reminder setting.

## 2. What staff do and see

1. **The sidebar** has the entry "Telegram" in the group "Patrons", after "Add patron". It opens the page "Telegram" (`/telegram`).
2. **The list** shows every link, the newest registration first, one page at a time, with the total above it, such as "Total: 212 chats", and "Previous" and "Next" below it (`FE-008`).

    | Column | Value |
    | --- | --- |
    | # | The row number |
    | Patron | "{name} ({card number})", a link to the patron's page (briefs 049 and 052). When the patron no longer exists, "Patron not found", without a link. |
    | Chat ID | The number of the Telegram chat |
    | Reminder | "On" or "Off": whether the patron receives the daily loan reminder |
    | Registered | The date and time of the registration, in the library's time zone |
    | (no heading) | The button "Remove" |

    Without any link, the page shows "No Telegram chat is registered yet."
3. **Search.** The field "Card number or chat ID" stands above the list and starts empty. Staff type a number and press Enter. The list then shows the links whose patron has that card number and the link that has that chat ID. Leading zeros of a card number do not matter: `415` and `0415` mean the same card. An empty field with Enter shows every link again. When nothing matches, the page shows "No Telegram chat matches this search."
4. **Not a number.** When the text holds anything other than digits, with an optional minus sign in front, the field shows under it, in red: "Type a card number or a chat ID in digits only." Nothing is sent, and the list does not change. A group chat has a negative chat ID, which is why the minus sign is allowed.
5. **"Remove"** opens the question "Remove this Telegram chat?" with the text "{name} ({card number}), chat {chat ID}, will no longer receive reminders and notices. The patron can register again with /register." Staff type "confirm" to enable the button "Remove" (brief 014, part 2, step 7). "Cancel" changes nothing.
6. **After the removal,** the question closes, a green panel shows "Removed: {name} ({card number}), chat {chat ID}.", and the list loads again with the same search. For a link whose patron no longer exists, the question says "Chat {chat ID} will no longer receive reminders and notices.", and the green panel says "Removed: chat {chat ID}." When the removed link was the only one on the last page, the list shows the page before it.
7. **What the patron sees.** The bot sends nothing about the removal, as in the old system. From then on, the chat is not registered: it receives no reminder and no notice, and its next command receives "Member not found. Send /register first." (brief 038, part 2).
8. **Already removed.** When the link no longer exists, a red panel shows "This chat was already removed.", and the list loads again.
9. **A failure** of MariaDB, Koha, or the network shows as on every other list, with "Try again". A failed removal shows a red panel, and staff may press "Remove" again.

Removing a link does not block anyone. A person who knows the card number and the mobile number can register again at once. To keep that person out, staff also change the patron's mobile number.

## 3. The API and the rules

The two routes are new. Their exact form is in the project files as `brief-062/contract-062.patch`; the build applies it to `contracts/minioasis.openapi.json` first, because the contract describes only what the backend implements.

| Route | Answers |
| --- | --- |
| `POST /api/v1/telegram-links/search` (`searchTelegramLinks`) | 200 with `total` and the links of one page. It is a `POST`, so that a card number never stands in an address. |
| `DELETE /api/v1/telegram-links/{chatId}` (`deleteTelegramLink`) | 204 when the link is gone |

| Situation | Status | Code | Title / detail |
| --- | --- | --- | --- |
| Rule 1 | 400 | `telegram_links.invalid_page` | "Invalid page" / "The page must be at least 1, and the page size from 1 to 100." |
| Rule 2 | 400 | `telegram_links.invalid_search` | "Invalid search" / "Type a card number or a chat ID in digits only." |
| `chatId` is not a 64-bit whole number | 400 | `telegram_links.invalid_identifier` | "Invalid chat ID" / "The chat ID must be a whole number." |
| No link has the chat ID | 404 | `telegram_links.not_found` | "Chat not found" / "This chat was already removed." |
| MariaDB fails, times out, or is not configured | 503 | `internal_error` | Masked (`ER-006`) |

**Koha calls,** all reads: `GET /patrons` with `q` on `me.cardnumber` for a search (as brief 049), and one `GET /patrons` with `q` on `patron_id` for all the patrons of a page (as `searchHistory` does).

**Patron data.** The answer holds names, card numbers, and chat IDs. The log never holds a name or the text of a search.

**Where the code lives.** `Minioasis.Application` gains the two use cases and one port for the links. `Minioasis.Telegram` implements the port and remains the only project that touches MariaDB. The port is registered even when no bot token is set, so that the page works while the bot is off.

**Rules the backend enforces** (numbered, never renumbered; each one has a test that fails when it is broken):

1. `page` is at least 1, and `pageSize` is from 1 to 100.
2. The search text, without the white space around it, is `null`, empty, or digits with an optional minus sign in front; a minus sign alone is not valid. `null` and empty mean every link. Any other text is refused without a call to Koha or MariaDB.
3. A search text finds a link when the chat ID equals the number, or when the link's patron has the number as card number, without leading zeros. Text with a minus sign is compared with chat IDs only. A number that fits no chat ID and no card number finds nothing.
4. The links are ordered by registration time, the newest first, and then by chat ID. MariaDB orders, pages, and counts them.
5. A link whose patron Koha does not return is still listed, with `patron` `null`, and it can be removed.
6. A removal deletes exactly the link of the given chat. Other chats of the same patron keep their links.
7. Each removal writes one log line with the chat ID, the patron's Koha number, and the card number. When Koha cannot give the card number, the removal still happens, and the line leaves it out.
8. The bot reads the link at every message, reminder, and notice, so a removal takes effect without a restart.
9. When MariaDB cannot be reached, only the bot and the page "Telegram" fail. The backend starts, and every other staff action works; in `docker-compose.yml`, the backend does not wait for the database to be healthy. At startup, the bot tries again every 5 seconds until MariaDB answers. Later, a command receives "The library system is not available. Please try again later." (brief 038, step 12).

**Test Koha check (`TS-013`):** two links, one of a patron of the test Koha and one with a patron number that Koha does not hold. The list gives the first one's name and card number and `patron` `null` for the second. A search for the card number with a leading zero finds only the first link. The check uses the throwaway MariaDB of decision 7 and changes nothing in Koha.

## 4. Decisions

| # | Decision | Who and why |
| --- | --- | --- |
| 1 | The links are kept in a dedicated MariaDB, in place of the SQLite file. | tundx, 2027-01-01: the bot is long term. It is one exception to the decision of 2026-12-12 that Minioasis keeps no database, for the Telegram links only. Names and card numbers are still read from Koha and never copied. The cost is one more container to update and back up. |
| 2 | The server is the service `telegram-db` in `docker-compose.yml`, with the image `mariadb:12.3`, its own volume `telegram-db-data`, and port 5306 on `127.0.0.1` only. | Version 12.3 is the newest long-term version on 2027-01-01. The backend uses the machine's network, so it needs a published port; 3306 is Koha's. Nothing outside the machine reaches it. |
| 3 | The database and its user are both named `minioasis_telegram`. The table is `telegram_chat`: `chat_id` (`BIGINT`, primary key), `patron_id` (`INT`, indexed), `reminder` (`BOOLEAN`, default true), `registered_at` (`DATETIME`, in UTC). No column may be `NULL`. The backend creates the table when it does not exist, whether or not a bot token is set. | The columns are those of brief 038, so tundx's plan for filling the table stays the same. The old system kept no registration time, so tundx gives the copied links the time of the copy, `UTC_TIMESTAMP()`. |
| 4 | New settings: `MINIOASIS_TELEGRAM_DB_ADDRESS` (`<host>:<port>`, fixed in `docker-compose.yml`) and `MINIOASIS_TELEGRAM_DB_PASSWORD` (a secret, required in `.env`). `MINIOASIS_TELEGRAM_DB_PATH` and the volume `telegram-data` are removed. The server's root account gets the same password and is allowed only from inside the container (`MARIADB_ROOT_HOST: localhost`). | The image does not start without a choice for its root account. This choice needs no second secret and prints none in the log. The backend refuses to start when a bot token is set and one of the two is missing, as today with the path. Compose requires the password on every server, because the database always runs. |
| 5 | The package `MySqlConnector` 3.1.x replaces `Microsoft.Data.Sqlite`. No Entity Framework. | One table and a few statements need no ORM. |
| 6 | No code copies links from SQLite to MariaDB. | tundx fills the table by hand for the test week, as planned in brief 038, so there is nothing to convert. Test links in an existing SQLite file are registered again. `docs/deploying.md` gains the statement that inserts a link, and how to open, back up, and restore the database. |
| 7 | The tests of the links run against a throwaway MariaDB in Docker, which `scripts/preflight.sh` starts and stops, as it does for the file storage. | A double of SQL would not show that the statements work on MariaDB. |
| 8 | Removals are recorded only in the server log. | tundx, by decision card, 2027-01-01. The old system also had a page of changed and deleted records. A patron who was removed by mistake can register again. |
| 9 | The list does not show the old system's settings for events, new releases, announcements, articles, and promotions, and it has no filter by reminder. | The new bot does not have these settings (brief 038). Staff look for one patron or one chat, not for a reminder setting. |
| 10 | A removal needs the typed word "confirm". | tundx's rule of 2026-12-27 for removals. The old system deleted at one click, without a question. |
| 11 | The test week of 6 to 12 January 2027 runs on MariaDB if this feature is merged by the end of 4 January; otherwise it runs on SQLite, and this feature is merged after the week. | tundx, by decision card, 2027-01-01. tundx then has 5 January to fill the table. |

**What the build also changes:** `CLAUDE.md` (sections 1 and 2), `AR-001`, `TS-004`, `TS-008`, `scripts/preflight.sh` and a new script for the throwaway database, `backend/Dockerfile`, `.env.example`, `docs/running.md`, `docs/deploying.md`, and the two sentences of `temp-telegram-proxy/README.md` that name the SQLite file. The changes to `CLAUDE.md`, the three rules, and the scripts need the review of `GoldBeluga`, so the build's pull request is Level 2. The proxy keeps its own SQLite file.

**Left out,** and recorded in `docs/ROADMAP.md`: an automatic backup of the links, adding or changing a link on the page, and a history of removed links.

## Acceptance
