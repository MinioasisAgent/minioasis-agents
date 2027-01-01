- **Access:** Level 2
- **Last Updated:** 2027-01-01

# Temporary Telegram proxy for the UAT week

During the UAT week, from 6 to 12 January 2027, this proxy lets the old Telegram bot and the new Telegram bot receive the same patron messages. Patrons see only the old bot's answers. The new bot is muted: it receives every patron message except `/sendall` messages, but its answers are only stored, never sent. tundx compares the two bots' answers in a daily report. After cutover, tundx deletes the proxy.

The old bot is the Java bot of the old system, in Docker on the library's production server. The new bot is `backend/Minioasis.Telegram`, which runs on a separate testing server against a staging Koha with real, up-to-date data.

## tundx's decisions

tundx approved this plan on 2026-12-18.

1. The proxy is written in Python 3.13 with SQLite, and it uses only the standard library, so no package is added.
2. Everything lives in this folder, and nothing outside it changes. Deleting the folder removes the proxy.
3. The proxy has its own Compose file in this folder. There is no second or override Compose file for the old bot.
4. The proxy's Compose file redirects the old bot's calls: the proxy joins the old bot's Docker network with the network alias `api.telegram.org`, so the old bot's container finds the proxy under Telegram's host name, with no change to the old bot's code.
5. The only change to the old bot is two lines in its existing Compose file, which tundx adds for the UAT week and deletes afterwards (see "Setup", step 6).
6. The new bot reaches the proxy through a Cloudflare tunnel address that Cloudflare limits to the testing server's IP address. The proxy also checks the new bot's own made-up token. The real bot token never leaves the production server. The new bot's endpoint is plain HTTP, published only on the production server's loopback address, 127.0.0.1, for the tunnel.
7. The proxy maps the old bot's button data into the new bot's form. It does not map typed commands. The new bot understands these old commands: `/start`, `/help`, `/register`, `reg#`, `/due`, `/renew`, `/reservation`, `/search`, `/publisher`, `/settings`, `/reminder_on`, and `/reminder_off`. To the old commands `/show_settings`, `/all_on`, `/all_off`, `/annoucement_on`, and `/annoucement_off`, the new bot answers with its help text.
8. The data migration provides a CSV file of title ID pairs. The proxy reads it at start-up. The proxy never calls Koha.
9. The new bot keeps its 21:00 reminders, and the new bot is not changed. Patrons get only the old bot's reminders, at the old times. The new bot's reminders are stored and shown in the report.
10. tundx copies the old chat links into the new bot's MariaDB himself (`docs/deploying.md`, section 10).
11. The comparison is a daily side-by-side HTML report.
12. The proxy gives `/sendall` messages to neither bot, and it stores them and shows them in the report (tundx, 2026-12-26). A `/sendall` message is a message whose text starts with `/sendall`. When a space and a text follow `/sendall`, the old bot sends that text to every patron who allowed announcements, and it does not check who sent the command. During the UAT week, whoever sends `/sendall` gets no answer. The new bot has no announcements (brief 038).
13. When either bot stops responding, the proxy hands out updates to neither bot (tundx, 2026-12-28). A bot stops responding when it has not asked the proxy for updates with `getUpdates` for 10 seconds. The proxy still fetches and stores every update, and it hands out the held updates once both bots ask again. The reason is that staff use the old system and Minioasis side by side during the UAT week: if only one bot acted on a patron's message, such as a renewal, the two systems would show staff different data. As a consequence, a failure of the testing server also stops the old bot's answers to patrons. tundx chose this knowing that consequence. The proxy keeps each `getUpdates` call open for at most 10 seconds, so that it notices a stopped bot within about 20 seconds.

## How it works

The proxy is the only program that fetches updates from Telegram with the real token. A poller fetches each update with `getUpdates`, stores it in SQLite, and confirms it to Telegram only after it is stored.

The proxy has two endpoints, one for each bot. Each endpoint answers `getUpdates` from the stored updates, with Telegram's rules and with that bot's own confirmed offset, which survives a restart. Neither endpoint ever gives out a `/sendall` message (decision 12), so the old bot sends no announcement during the UAT week.

- **The old bot's endpoint** listens with TLS on port 443 inside the Docker network, with a certificate for `api.telegram.org` that the proxy's own certificate authority signed. It accepts only the real token. It forwards every other call to Telegram unchanged and gives Telegram's answer back to the old bot. When Telegram cannot be reached, it answers in Telegram's error format.
- **The new bot's endpoint** listens with plain HTTP on port 8080, published on 127.0.0.1 only. It accepts only the made-up token. It never forwards a call: it records the call and answers with a made-up success that the new bot's Telegram library accepts.

The proxy holds the updates of both bots while either bot is not responding (decision 13):

- A bot is responding while one of its `getUpdates` calls is open, and for 10 seconds after its last call ended. The proxy answers each call after at most 10 seconds, with no updates if none arrived, and the bot then asks again. After the proxy starts, a bot is not responding until its first call.
- During a hold, `getUpdates` gives each bot the same empty answer as when there are no updates. The hold concerns only the updates: the proxy still forwards the old bot's other calls, such as its reminders, and still records the new bot's.
- When both bots are responding again, each bot receives the held updates from its own confirmed offset. A `getUpdates` call that is already waiting receives them at once.
- The proxy logs one line when a hold starts, when the bots that are not responding change, and when the hold ends. The line names the bots that are not asking.

Before the proxy hands an update to the new bot, it translates the old bot's button data:

| Old button data | New button data |
| --- | --- |
| `/p^g^^g?<arrow>--<page>--<words>` (search pages) | `page:<page + 1>`, because the old bot counts pages from 0 and the new bot from 1 |
| `/paging?<arrow>--<page>--<words>` (publisher pages) | `page:<page + 1>` |
| `/biblioinfo.<old title ID>` | `title:<Koha title ID>`, from the CSV file |
| `/r^s^rv^?<old title ID>` | `reserve:<Koha title ID>`, from the CSV file |

The new bot turns a page only when the button belongs to its own last search message. So, for every button press, the proxy also replaces the message ID with that of the last search list that the new bot sent to the chat: its last message with a `title:` button. The proxy does this when it delivers the press, so the new bot must have answered the chat's earlier updates by then. Each getUpdates answer to the new bot therefore holds at most one update from each chat, and the chat's next update waits for the new bot's next call. The old bot receives the updates as Telegram would send them. Button data that the proxy cannot map, such as a title that is not in the CSV file, reaches the new bot unchanged and is marked "not mapped" in the report. The stored update never changes, and the old bot always receives the original.

The proxy records every call that either bot sends, and it links each call to the update that the call answers. It looks at the updates from the same chat in the last getUpdates answer to that bot, if that answer was at most 60 seconds earlier. Of these, it picks the earliest that has no answer yet from that bot, or the latest when each one has an answer. A call with no such update is an unprompted message, such as a reminder.

On the old bot's network, the alias `api.telegram.org` also points the proxy itself to the proxy. So the Compose file gives the proxy container Telegram's real address as a fixed host entry, `TELEGRAM_API_IP`.

## Settings

The settings are in `.env`, next to `docker-compose.yml`. Copy `.env.example` to `.env` and fill it in. Never commit `.env`.

| Setting | Meaning |
| --- | --- |
| `PROXY_BOT_TOKEN` | The old bot's real token. |
| `PROXY_NEW_BOT_TOKEN` | The new bot's made-up token. It must have the form `<digits>:<text>`, because the new bot's Telegram library refuses any other form. |
| `OLD_BOT_NETWORK` | The Docker network of the old bot's container. |
| `TELEGRAM_API_IP` | Telegram's real IP address, for the proxy's own calls to Telegram. |
| `PROXY_NEW_BOT_PORT` | The loopback port of the new bot's endpoint. The default is 8081. |
| `PROXY_TIME_ZONE` | The library's time zone, such as `Region/City`, for the report. The default is UTC. |

The certificates are in `certs/`, and the title ID file is `titles.csv`. Both stay on the production server, and `.gitignore` keeps them out of Git.

## Setup

Do steps 1 to 6 on the production server, in this folder. The old bot runs inside the old library application. So stopping or restarting the old bot, in steps 4 and 6 and in step 3 of the removal, stops the whole old staff system for a few minutes. Do these steps outside opening hours.

Patrons get no answers from step 4, when the old bot stops, until step 8, when the new bot asks for updates. So prepare step 7 and the new bot's settings of step 8 before step 4, and then do the remaining steps one directly after the other.

1. **Settings.** Copy `.env.example` to `.env` and fill it in. Find the old bot's network with `docker inspect -f '{{json .NetworkSettings.Networks}}' <old bot container>`. It must be a network that Compose or `docker network create` made, not Docker's default `bridge` network, because Docker resolves network aliases only on such networks. Find Telegram's address with `getent hosts api.telegram.org`.
2. **Certificates.** Run `sh make-certs.sh <old bot image>`. `docker inspect -f '{{.Config.Image}}' <old bot container>` shows the image. The script needs `openssl` and Docker. It makes the proxy's certificate authority and the server certificate in `certs/`, deletes the authority's private key, and runs `keytool` inside the old bot's image to build `certs/truststore`: that Java's own trusted authorities plus the proxy's, so that the old bot still trusts every public authority. The certificates are valid for 60 days. If the image has no shell, run the script with an image of the same Java version, such as `eclipse-temurin:8-jre`.
3. **Title IDs.** Put the migration's CSV file here as `titles.csv`. Each row holds the old system's title ID and then the Koha title ID; a header row is allowed. If the file is missing, the proxy still runs, and every title button is "not mapped".
4. **Stop the old bot,** with `docker compose stop` in its folder, so that it and the proxy never fetch updates from Telegram at the same time. Telegram allows only one.
5. **Start the proxy** with `docker compose up -d` in this folder. `docker compose logs proxy` shows "the proxy started", the number of title ID pairs that it read, and a line that says that it holds the updates of both bots.
6. **Add the two lines to the old bot's service** in its existing Compose file, change the path to this folder's real path, and start the old bot with `docker compose up -d` in its folder. If the service's `environment` key holds a list, add the lines in this form:

   ```yaml
       environment:
         - JAVA_TOOL_OPTIONS=-Djavax.net.ssl.trustStore=/uat-proxy/truststore -Djavax.net.ssl.trustStorePassword=changeit
       volumes:
         - /path/to/temp-telegram-proxy/certs/truststore:/uat-proxy/truststore:ro
   ```

   If the `environment` key holds a map, add the first line in this form instead:

   ```yaml
       environment:
         JAVA_TOOL_OPTIONS: -Djavax.net.ssl.trustStore=/uat-proxy/truststore -Djavax.net.ssl.trustStorePassword=changeit
   ```

   Add each line under the service's existing `environment` and `volumes` keys. If the service already sets `JAVA_TOOL_OPTIONS`, add the two options to that line instead. The password `changeit` is the JDK's default for its trust file; the trust file holds only public certificates, so the password is no secret. The proxy's log then shows that only the new bot does not ask for updates. The old bot does not answer messages until the new bot asks too, in step 8.
7. **Cloudflare.** On the production server's Cloudflare tunnel, add a public hostname whose service is `http://127.0.0.1:8081` (the port of `PROXY_NEW_BOT_PORT`). If `cloudflared` runs in a Docker container, 127.0.0.1 is that container, so it must use the host's network. Then add a WAF custom rule that blocks every request to that hostname whose source IP address is not the testing server's address: `(http.host eq "<hostname>" and ip.src ne <testing server IP>)`, action Block.
8. **The new bot.** On the testing server, set `MINIOASIS_TELEGRAM_API_URL=https://<hostname>` and `MINIOASIS_TELEGRAM_BOT_TOKEN=<the value of PROXY_NEW_BOT_TOKEN>`, copy the old chat links into the new bot's MariaDB (`docs/deploying.md`, section 10), and restart the backend. Start the new bot on the day the proxy starts: it receives every update that the proxy has stored, except `/sendall` messages, and the old bot receives nothing before the new bot's first call. The proxy's log then shows that both bots ask for updates. Send the old bot a message: it answers as before, and the proxy's log shows the calls of both bots.

## The daily report

The report of one day shows, for each patron chat, each message or button press of that day, with the old bot's answers beside the new bot's answers. For a button press, it also shows what the new bot received instead. The unprompted messages of the day, such as reminders, are grouped for each chat. A `/sendall` message is shown in its chat, marked as given to neither bot, and the report counts these messages at the top. Make the report of a day in this folder:

```sh
(umask 077; docker compose exec -T proxy python /app/report.py 2027-01-06 > report-2027-01-06.html)
```

The option `--time-zone Region/City` overrides `PROXY_TIME_ZONE`. The report holds patron messages, so `umask 077` makes the file readable only by its owner. Keep the report on the production server, and delete it after reading.

## Patron data

The SQLite file holds every patron message and every answer. It lives in the Compose volume `data`, and only the proxy's user may read the file and its folder. The proxy's log shows the bot, the method, the chat ID, and the status of each call, never a message's text or a token.

## Troubleshooting

If the proxy's log keeps showing "Telegram getUpdates failed", check `TELEGRAM_API_IP` first: Telegram's address may have changed, and `getent hosts api.telegram.org` shows the current one. If the failure names `OperationalError`, the proxy cannot write the SQLite file, for example because the disk is full.

When the old bot restarts, the proxy logs "old getupdates failed (BrokenPipeError)" once. This is expected: the stopped bot left a long poll open, and the restarted bot still receives every update exactly once, except `/sendall` messages, which it never receives.

If patrons get no answers from the old bot, look in the proxy's log for the latest line about holding. "holding the updates of both bots" means that the bot named in that line has stopped asking for updates:

- **The new bot:** check that the backend runs on the testing server, that the testing server reaches the tunnel's hostname, and that its IP address is still the one in the WAF rule. Then restart the backend.
- **The old bot:** check its container, and start it again with `docker compose up -d` in its folder.

The line "no longer holding the updates" shows that the hold is over. The bots then answer the messages that patrons sent during the hold. If the new bot cannot be repaired soon, stop the proxy with `docker compose stop` in this folder, so that the old bot reaches Telegram directly and answers new messages. The old bot does not receive the held updates then, because the proxy has already confirmed them to Telegram. To use the proxy again, repeat setup steps 4 to 6, so that the old bot and the proxy never fetch updates from Telegram at the same time.

## Known limitations

- The proxy notices that a bot has stopped only when the bot's open `getUpdates` call has ended, after at most 10 seconds, and 10 more seconds have passed. Until then, the other bot still receives updates. The stopped bot receives the same updates when it returns.
- The new bot handles all updates of one `getUpdates` answer before it asks again. If that takes longer than 10 seconds, for example because the staging Koha is slow or many chats are waiting after a hold, the proxy holds both bots until the new bot asks again. Such a hold ends by itself. If the log shows it often, raise `SILENCE_LIMIT_SECONDS` in `proxy.py`.
- When a bot stops after the proxy handed it an update and before it confirmed the update, it receives the update again when it returns. If that is more than 60 seconds later, the report shows its answer as an unprompted message.
- When a patron presses a page button on an older search list of the old bot, the new bot pages its latest search list instead. The report does not flag this.
- When one getUpdates answer to the old bot holds several messages from one chat and the old bot ignores one of them, such as a greeting, the report can show the old bot's answer beside the ignored message instead of the message that it answers.
- When a patron sends a message while the old bot is still answering the previous one, the report can show both answers beside the later message.

## Removal after cutover

After step 1, the proxy soon holds the old bot's updates too, and the old bot answers patrons again only after step 3. So do steps 1 to 3 one directly after the other.

1. On the testing server, remove `MINIOASIS_TELEGRAM_API_URL` and the made-up token from the new bot's settings.
2. In this folder, run `docker compose down -v`. This stops the proxy and deletes the volume with the SQLite file.
3. Delete the two lines from the old bot's Compose file, if the old bot still runs, and restart it with `docker compose up -d` in its folder. Only one program may fetch updates for the real token: the old bot or the new bot, never both.
4. Delete the tunnel's public hostname and the WAF rule in Cloudflare.
5. Delete every report file and this folder on the production server, and delete this folder from the repository.

## Tests

Run `python3 -m unittest` in this folder. The tests use a fake Telegram and never reach a network outside the machine.

## Not proven

These points have not been shown by a test or a check. tundx checks them at setup.

- The old bot's real image. The certificate script and the two lines were shown only with `eclipse-temurin:8-jre` and the library `org.telegram:telegrambots` 4.3.1 in a small Java program, not with the old bot's own image.
- The old bot's real network. The alias was shown only on a network that `docker network create` made.
- Telegram itself. The proxy was run only against a fake Telegram. `TELEGRAM_API_IP` must stay valid for the whole week.
- The Cloudflare tunnel, the WAF rule, and `cloudflared` reaching 127.0.0.1.
- The whole new bot. Only a small program with the same Telegram library (Telegram.Bot 22.10.5.2) was run against the proxy, not `backend/Minioasis.Telegram` itself.
- The old bot's button data in real traffic. The formats were read from the old bot's source code.
- The migration's CSV file. Its column order (the old title ID first, then the Koha title ID) and whether it covers every old title ID have not been seen.
- The old bot's calls other than `deleteWebhook`, `sendMessage`, `editMessageText`, and `sendPhoto`.
- Chunked uploads from the real old bot. Only the tests sent a chunked upload.
- The old bot's announcement command in production. The old bot reads its name from its settings. The proxy holds back `/sendall`, the name in the old bot's source code. If the production settings name another command, the proxy gives it to both bots, and the old bot sends the announcement.
- The value of 10 seconds. How long the new bot takes for one `getUpdates` answer against the staging Koha was not measured, so how often a slow new bot causes a hold is not known.
- How both real bots ask for updates. The tests of the hold use simple HTTP calls. Earlier checks showed that `telegrambots` 4.3.1 and Telegram.Bot ask again directly after each answer, but the hold was not run with either library. If the old bot ever pauses for more than 10 seconds between two calls, the proxy holds both bots for that time.
- The old bot reaching Telegram directly after `docker compose stop` of the proxy, without a restart of the old bot.
