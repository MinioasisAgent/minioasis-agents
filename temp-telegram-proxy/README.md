- **Access:** Level 2
- **Last Updated:** 2026-12-19

# Temporary Telegram proxy for the UAT week

During the UAT week, from 6 to 12 January 2027, this proxy lets the old Telegram bot and the new Telegram bot receive the same patron messages. Patrons see only the old bot's answers. The new bot is muted: it receives every patron message, but its answers are only stored, never sent. tundx compares the two bots' answers in a daily report. After cutover, tundx deletes the proxy.

The old bot is the Java bot of the old system, in Docker on the library's production server. The new bot is `backend/Minioasis.Telegram`, which runs on a separate testing server against a staging Koha with real, up-to-date data.

## tundx's decisions

tundx approved this plan on 2026-12-18.

1. The proxy is written in Python 3.13 with SQLite, and it uses only the standard library, so no package is added.
2. Everything lives in this folder, and nothing outside it changes. Deleting the folder removes the proxy.
3. The proxy has its own Compose file in this folder. There is no second or override Compose file for the old bot.
4. The proxy's Compose file redirects the old bot's calls: the proxy joins the old bot's Docker network with the network alias `api.telegram.org`, so the old bot's container finds the proxy under Telegram's host name, with no change to the old bot's code.
5. The only change to the old bot is two lines in its existing Compose file, which tundx adds for the UAT week and deletes afterwards (see "Setup", step 6).
6. The new bot reaches the proxy through a Cloudflare tunnel address that Cloudflare limits to the testing server's IP address. The proxy also checks the new bot's own made-up token. The real bot token never leaves the production server. The new bot's endpoint is plain HTTP, published only on the production server's loopback address, 127.0.0.1, for the tunnel.
7. The proxy maps the old bot's button data into the new bot's form. It does not map typed commands. The new bot understands these old commands: `/start`, `/help`, `/register`, `reg#`, `/due`, `/renew`, `/reservation`, `/search`, `/publisher`, `/settings`, `/reminder_on`, and `/reminder_off`. To the old commands `/show_settings`, `/all_on`, `/all_off`, `/annoucement_on`, and `/annoucement_off`, and to the old announcement command, whose name the old bot reads from its settings, the new bot answers with its help text.
8. The data migration provides a CSV file of title ID pairs. The proxy reads it at start-up. The proxy never calls Koha.
9. The new bot keeps its 21:00 reminders, and the new bot is not changed. Patrons get only the old bot's reminders, at the old times. The new bot's reminders are stored and shown in the report.
10. tundx copies the old chat links into the new bot's SQLite file himself.
11. The comparison is a daily side-by-side HTML report.

## How it works

The proxy is the only program that fetches updates from Telegram with the real token. A poller fetches each update with `getUpdates`, stores it in SQLite, and confirms it to Telegram only after it is stored.

The proxy has two endpoints, one for each bot. Each endpoint answers `getUpdates` from the stored updates, with Telegram's rules and with that bot's own confirmed offset, which survives a restart.

- **The old bot's endpoint** listens with TLS on port 443 inside the Docker network, with a certificate for `api.telegram.org` that the proxy's own certificate authority signed. It accepts only the real token. It forwards every other call to Telegram unchanged and gives Telegram's answer back to the old bot. When Telegram cannot be reached, it answers in Telegram's error format.
- **The new bot's endpoint** listens with plain HTTP on port 8080, published on 127.0.0.1 only. It accepts only the made-up token. It never forwards a call: it records the call and answers with a made-up success that the new bot's Telegram library accepts.

Each getUpdates answer, to either bot, holds at most one update from each chat. The answer stops just before the second update from any one chat. That update and every later one wait for the bot's next call. The proxy never skips an update, because a bot's next offset confirms every update below it, and a skipped update would be lost. This rule has two reasons:

- The new bot must answer a chat's update before it reads the chat's next one, because of the message ID swap described below.
- For both bots, each answer is linked to the one update of its chat in the bot's last getUpdates answer. So a message that a bot ignores, such as a greeting, never takes the answer to the next message.

For the old bot, the rule costs no time that a patron could notice. Its library, telegrambots 4.3.1, asks for updates again as soon as it has queued the updates of the previous answer. It handles the queued updates one at a time, in order. So a held-back update reaches the old bot one round trip later. In a check with Docker on one machine, that took less than 70 milliseconds, while the old bot was still answering the update before it. The patron gets the answers in the same order as before.

Before the proxy hands an update to the new bot, it translates the old bot's button data:

| Old button data | New button data |
| --- | --- |
| `/p^g^^g?<arrow>--<page>--<words>` (search pages) | `page:<page + 1>`, because the old bot counts pages from 0 and the new bot from 1 |
| `/paging?<arrow>--<page>--<words>` (publisher pages) | `page:<page + 1>` |
| `/biblioinfo.<old title ID>` | `title:<Koha title ID>`, from the CSV file |
| `/r^s^rv^?<old title ID>` | `reserve:<Koha title ID>`, from the CSV file |

The new bot turns a page only when the button belongs to its own last search message. So, for every button press, the proxy also replaces the message ID with that of the last search list that the new bot sent to the chat: its last message with a `title:` button. The proxy does this when it delivers the press. The new bot has answered the chat's earlier updates by then, because of the rule of one update per chat. Button data that the proxy cannot map, such as a title that is not in the CSV file, reaches the new bot unchanged and is marked "not mapped" in the report. The stored update never changes, and the old bot always receives the original.

The proxy records every call that either bot sends, and it links each call to the update that the call answers: the chat's update in the last getUpdates answer to that bot, if that answer was at most 60 seconds earlier. A call with no such update is an unprompted message, such as a reminder.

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

1. **Settings.** Copy `.env.example` to `.env` and fill it in. Find the old bot's network with `docker inspect -f '{{json .NetworkSettings.Networks}}' <old bot container>`. It must be a network that Compose or `docker network create` made, not Docker's default `bridge` network, because Docker resolves network aliases only on such networks. Find Telegram's address with `getent hosts api.telegram.org`.
2. **Certificates.** Run `sh make-certs.sh <old bot image>`. `docker inspect -f '{{.Config.Image}}' <old bot container>` shows the image. The script needs `openssl` and Docker. It makes the proxy's certificate authority and the server certificate in `certs/`, deletes the authority's private key, and runs `keytool` inside the old bot's image to build `certs/truststore`: that Java's own trusted authorities plus the proxy's, so that the old bot still trusts every public authority. The certificates are valid for 60 days. If the image has no shell, run the script with an image of the same Java version, such as `eclipse-temurin:8-jre`.
3. **Title IDs.** Put the migration's CSV file here as `titles.csv`. Each row holds the old system's title ID and then the Koha title ID; a header row is allowed. If the file is missing, the proxy still runs, and every title button is "not mapped".
4. **Stop the old bot,** with `docker compose stop` in its folder, so that it and the proxy never fetch updates from Telegram at the same time. Telegram allows only one.
5. **Start the proxy** with `docker compose up -d` in this folder. `docker compose logs proxy` shows "the proxy started" and the number of title ID pairs that it read.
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

   Add each line under the service's existing `environment` and `volumes` keys. If the service already sets `JAVA_TOOL_OPTIONS`, add the two options to that line instead. The password `changeit` is the JDK's default for its trust file; the trust file holds only public certificates, so the password is no secret. Send the old bot a message: it answers as before, and the proxy's log shows the call.
7. **Cloudflare.** On the production server's Cloudflare tunnel, add a public hostname whose service is `http://127.0.0.1:8081` (the port of `PROXY_NEW_BOT_PORT`). If `cloudflared` runs in a Docker container, 127.0.0.1 is that container, so it must use the host's network. Then add a WAF custom rule that blocks every request to that hostname whose source IP address is not the testing server's address: `(http.host eq "<hostname>" and ip.src ne <testing server IP>)`, action Block.
8. **The new bot.** On the testing server, set `MINIOASIS_TELEGRAM_API_URL=https://<hostname>` and `MINIOASIS_TELEGRAM_BOT_TOKEN=<the value of PROXY_NEW_BOT_TOKEN>`, copy the old chat links into the new bot's SQLite file, and restart the backend. Start the new bot on the day the proxy starts: on its first call, it receives every update that the proxy has stored.

## The daily report

The report of one day shows, for each patron chat, each message or button press of that day, with the old bot's answers beside the new bot's answers. For a button press, it also shows what the new bot received instead. The unprompted messages of the day, such as reminders, are grouped for each chat. Make the report of a day in this folder:

```sh
(umask 077; docker compose exec -T proxy python /app/report.py 2027-01-06 > report-2027-01-06.html)
```

The option `--time-zone Region/City` overrides `PROXY_TIME_ZONE`. The report holds patron messages, so `umask 077` makes the file readable only by its owner. Keep the report on the production server, and delete it after reading.

## Patron data

The SQLite file holds every patron message and every answer. It lives in the Compose volume `data`, and only the proxy's user may read the file and its folder. The proxy's log shows the bot, the method, the chat ID, and the status of each call, never a message's text or a token.

## Troubleshooting

If the proxy's log keeps showing "Telegram getUpdates failed", check `TELEGRAM_API_IP` first: Telegram's address may have changed, and `getent hosts api.telegram.org` shows the current one. If the failure names `OperationalError`, the proxy cannot write the SQLite file, for example because the disk is full.

When the old bot restarts, the proxy logs "old getupdates failed (BrokenPipeError)" once. This is expected: the stopped bot left a long poll open, and the restarted bot still receives every update exactly once.

## Known limitations

- When a patron presses a page button on an older search list of the old bot, the new bot pages its latest search list instead. The report does not flag this.
- When a patron sends a message before the old bot has answered the previous one, the report can show the old bot's answers beside the later message. The same happens when the proxy stores several messages from one chat at once, for example while the old bot is stopped: the old bot fetches them one after another within milliseconds, before it answers the first one.

## Removal after cutover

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
