- **Access:** Level 2
- **Last Updated:** 2027-01-01

# Deploying Minioasis

How the maintainer deploys Minioasis on a server with Docker Compose. The same files deploy both copies of Minioasis: the testing copy, on the test Koha's own server, and production, on the server that runs production Koha. What differs between the two is the machine, the values in `.env` (which name whose images run), the web address, and that address's Cloudflare Access application (section 9). How to build and run the application on a development machine is in `docs/running.md`.

## 1. What runs where

`docker-compose.yml`, at the top of the repository, defines five services: the backend, nginx, the file storage with its database, which hold the cover photos of titles (brief 012) and the portraits of patrons (brief 018), and the database of the Telegram links (brief 062). The server does not build the first two: once the Checks workflow has passed on a commit pushed to `master`, CI builds both images and pushes them to GitHub's container registry as public packages, `ghcr.io/<owner>/minioasis-backend` and `ghcr.io/<owner>/minioasis-web`, tagged with the commit SHA, and with `latest` while that commit is still `master`'s newest (`.github/workflows/publish-images.yml`). The server pulls the `latest` images of the owner that `MINIOASIS_IMAGE_OWNER` in `.env` names: `minioasisagent` for the testing copy, `goldbeluga` for production.

| Service | Image | Listens on | Built by CI from |
| --- | --- | --- | --- |
| `backend` | Minioasis.Api on the ASP.NET Core 10 runtime, run as the image's non-root user `app` | `127.0.0.1:5000` | `backend/Dockerfile` |
| `web` | nginx 1.30, which serves the frontend's built files and passes `/api/` to the backend (`FE-004`) | `127.0.0.1:8090` | `web/Dockerfile`, with `web/nginx/minioasis.conf` |
| `storage` | Supabase's storage service, `supabase/storage-api:v1.106.7`, alone, without the rest of Supabase. It keeps the files in the volume `storage-files`. | `127.0.0.1:5100`, which Docker publishes from the container's port 5000 | Not built: the image is pulled from Docker Hub |
| `storage-db` | Postgres 17, `postgres:17`, the storage's own database, which maps the stored objects to the file names on disk. It keeps its data in the volume `storage-db-data`. | No port outside its Docker network | Not built: the image is pulled from Docker Hub |
| `telegram-db` | MariaDB 12.3, `mariadb:12.3`, which holds the links between Telegram chats and patrons. It keeps its data in the volume `telegram-db-data`. | `127.0.0.1:5306`, which Docker publishes from the container's port 3306 | Not built: the image is pulled from Docker Hub |

Koha runs on the same machine, outside Docker. Cloudflare Tunnel, which already runs on the machine, passes each request for the deployment's web address to nginx, after Cloudflare Access has signed the staff member in.

**The backend and nginx use the machine's network (`network_mode: host`).** This is the decision about how these two containers reach each other and Koha:

- What is decided: neither container gets a network of its own. Each one shares the machine's network, so `127.0.0.1` inside a container is the machine's `127.0.0.1`.
- Why: brief 001 accepts plain `http` to Koha only for a loopback host, such as `localhost`, `127.0.0.1`, or `[::1]`, and `FE-004` requires nginx and the backend to listen on localhost only. On Docker's own network, `127.0.0.1` inside a container is the container itself, so neither requirement could be met without a change to brief 001.
- What follows for the connections: the backend reaches Koha at `http://127.0.0.1:<Koha's port>` with no change to its code, nginx calls the backend at `127.0.0.1:5000`, and Cloudflare Tunnel reaches nginx at `127.0.0.1:8090`. No port is published, because each service binds its own listening address on `127.0.0.1`. `docker-compose.yml` sets the backend's address, `ASPNETCORE_URLS`, under `environment`, and passes the backend only twelve required and three optional `MINIOASIS_*` names from `.env`, each named on its own line, the storage's address, `MINIOASIS_STORAGE_URL`, which it fixes at `http://127.0.0.1:5100/s3`, and the address of the Telegram links' database, `MINIOASIS_TELEGRAM_DB_ADDRESS`, which it fixes at `127.0.0.1:5306`. Any other name in `.env` does not reach the backend's container. So a name in `.env` that ASP.NET Core would read as a listening address, such as `URLS`, `DOTNET_URLS`, `ASPNETCORE_URLS`, or `Kestrel__Endpoints__Http__Url`, leaves the backend on `127.0.0.1:5000`; this was tested with all four names set to addresses on `0.0.0.0`. Docker Compose also reads its own variables from `.env`, such as `COMPOSE_FILE`, which can add another Compose file and so change any setting; `.env` must hold only the settings of section 6. The ports 5000, 5100, 5306, and 8090 must be free on the machine. Koha's packages put both of an instance's sites, the OPAC and the staff interface, on port 80 by default and tell them apart by name, and 8080 is a port that many installations choose for the staff interface; 8090 avoids both.
- What follows for isolation: the containers are less isolated from the machine than on Docker's own network. A process in either container can reach every service that listens on the machine, including Koha's database and memcached, which Koha's packages run on the machine's `127.0.0.1`. This is accepted because the two containers run only two small services, built from code that the maintainer reviews before it reaches production, on a machine that the maintainer controls. The backend needs no access to the database or memcached, and holds no credentials for the database.

**The storage and its database have their own Docker network, `storage` (brief 012, decision 4).** The storage publishes one port, on the machine's `127.0.0.1:5100`, because the backend already uses port 5000, the storage's own port; the backend reaches the storage there. The database publishes no port, so only the storage reaches it. Nothing outside the machine reaches either. The backend accepts plain `http` to the storage only on a loopback host, as it does for Koha (brief 001).

**The links between Telegram chats and patrons are in their own MariaDB, `telegram-db`** (brief 062). It runs whether or not the bot runs, because the staff page "Telegram" shows the links. It publishes port 5306 on the machine's `127.0.0.1` only, because the backend uses the machine's network and Koha's database uses port 3306. Nothing outside the machine reaches it. The backend does not wait for this database: when the database is down, only the bot and the page "Telegram" fail, and the backend tries again until it answers. Section 10 says how to open the database, insert a link, and back the links up.

**There is no backup of the cover photos and portraits yet** (brief 012, decision 10). The files in `storage-files` have generated names, and only the database in `storage-db-data` maps them to their keys, so a future backup must copy both volumes together. `docker compose down -v` deletes every volume, and with them every cover photo, portrait, and Telegram link; never run it on a server.

## 2. Install Docker

Install Docker Engine and its Compose plugin as Docker's own documentation describes for the server's Linux distribution ("Install Docker Engine", docs.docker.com). Then check both, and make Docker start when the machine starts, so that the containers come back after a reboot:

```bash
docker version
docker compose version
sudo systemctl enable --now docker
```

Every `docker` command needs root or membership of the group `docker`, because it talks to the Docker daemon, which runs as root. Either start each `docker` command in this file with `sudo`, or add the user who deploys to the group with `sudo usermod -aG docker "$USER"` and sign in again. Membership of the group `docker` is equivalent to root on the machine: a member can start a container that mounts the machine's whole file system and change any file in it. So add only a user who may already act as root.

## 3. Get the code

Choose a folder on the server for the code, for example `/opt/minioasis`, and run every later command in this file from that folder. Only `root` can create a folder in `/opt`, so first create the folder and give it to the user who deploys, who then runs `git clone` without `sudo`. The deploy key below belongs to that user, so `git clone` must run as that user and not as `root`:

```bash
sudo mkdir /opt/minioasis
sudo chown "$USER": /opt/minioasis
```

- **Production:** clone the production repository, `GoldBeluga/minioasis`, over SSH with a deploy key. The repository is private, so the server needs read access to it. Create a key for the user who deploys with `ssh-keygen -t ed25519`, and add its public key, `~/.ssh/id_ed25519.pub`, to the repository on GitHub under Settings, Deploy keys, without write access. Then clone:

  ```bash
  git clone git@github.com:GoldBeluga/minioasis.git /opt/minioasis
  ```

- **The testing copy:** clone this repository, `MinioasisAgent/minioasis-agents`. `git clone` checks out `master` by itself:

  ```bash
  git clone https://github.com/MinioasisAgent/minioasis-agents.git /opt/minioasis
  cd /opt/minioasis
  ```

  The testing copy stays on `master`. The images it runs come from `master` in any case (section 1), so checking out a `ready/*` branch would not change the code that runs.

Production receives `docker-compose.yml` and the image workflow with the first transfer after their merge (`docs/transfer.md`). Its images exist only after the production repository's own workflow has published them from its `master`, which is private: set each of its two packages to public once on GitHub, or the server cannot pull them without signing in. In this repository, the very first publish run was refused by the registry for the second, still new package and passed on a re-run; if the production repository's first run fails the same way, re-run it once.

## 4. Create the Access application

Create the Cloudflare Access application for this deployment's web address exactly as `docs/transfer.md`, section 2, "In Cloudflare Access", describes. Each deployment has its own address and its own Access application.

Create it before the address is added to the tunnel (section 7), so that the address is never reachable without a sign-in. Note two values for `.env`: the application's audience tag, and the team domain, `https://<team>.cloudflareaccess.com`.

## 5. Find Koha's port and test it

Koha's REST API is served by Apache, on the same sites as Koha's OPAC and staff interface. Find the ports and names on which Apache serves Koha:

```bash
sudo apachectl -S
```

The output lists each virtual host with its port and name, and for each port the line `default server` names the virtual host that Apache uses when no name matches. A Koha instance's sites are defined in `/etc/apache2/sites-available/<instance>.conf`.

Koha's packages put both of an instance's sites on port 80 by default, and Apache tells them apart by the name in the request's `Host` header (`debian/templates/koha-sites.conf` in Koha's source). A request to `http://127.0.0.1/` names `127.0.0.1` as its host, which no Koha site names, so it lands on the port's default server: whichever site Apache lists first for that port. That may be the OPAC, the staff interface, Apache's own default page, or another Koha instance. So on a packaged installation, the expected step is to add the line `ServerAlias 127.0.0.1` to the staff interface's virtual host in `/etc/apache2/sites-available/<instance>.conf`, run `sudo apachectl configtest` and then `sudo systemctl reload apache2`. Minioasis's requests to Koha name `127.0.0.1` as their host, so this line is what makes them reach Koha. The alternative is a port on which a Koha site is the only virtual host, for example a staff interface that the server already serves on its own port.

Then test the port from the machine itself, before Minioasis is started:

```bash
curl -s -o /dev/null -w '%{http_code} %{content_type}\n' http://127.0.0.1:<port>/api/v1/
curl -s http://127.0.0.1:<port>/api/v1/ | grep -o '"title":"Koha REST API"'
```

The right port answers `200 application/json; charset=utf8` to the first command, and the second command prints `"title":"Koha REST API"`. The test Koha answered `/api/v1/` this way through its public address on 2026-12-05; nobody has yet run these commands on `127.0.0.1` of a Koha server.

If the answer is different:

- **An HTML page, or another site's answer.** The request reached another virtual host. Add `ServerAlias 127.0.0.1` as described above, or correct it if it was added to the wrong site, and test again.
- **A redirect, status 301 or 302.** That site sends plain `http` on to `https`. Minioasis needs a port on which Koha answers plain `http` on `127.0.0.1`, because brief 001 accepts `http` only for a loopback host, and no certificate is issued for `127.0.0.1`. Use another of Koha's sites, or configure one that answers `http`.
- **Connection refused.** Apache does not listen on `127.0.0.1` for that port, for example because its `Listen` line names only the machine's public address. Make Apache also listen on `127.0.0.1`.

Then check the service account's API key (`koha-config.md`) on the same port. These commands ask for the client ID and the secret, and print only the status of a token request, never the token:

```bash
read -r -p 'Client ID: ' KOHA_ID
read -r -s -p 'Client secret: ' KOHA_SECRET; echo
curl -s -o /dev/null -w '%{http_code}\n' -u "$KOHA_ID:$KOHA_SECRET" -d grant_type=client_credentials http://127.0.0.1:<port>/api/v1/oauth/token
unset KOHA_ID KOHA_SECRET
```

`read -s` does not show the secret as it is typed, and the shell's history holds only the variable names, never the secret. The answer is `200`. Any other status means that the key is wrong or inactive, or that the system preference `RESTOAuth2ClientCredentials` is off. Do not write the secret on the command line itself, because the shell's history keeps it unless the shell is configured to leave such a line out.

## 6. Create `.env` and start

`.env` holds the image owner, the settings of the backend, the four secrets of the file storage, the password of the Telegram links' database, and, when the patrons' Telegram bot runs, its settings. The secret of Koha's API key and the bot's token are secrets too. Create it from the example, readable only by its owner:

```bash
cp .env.example .env
chmod 600 .env
```

Replace every value in `.env`. What each setting means is in `docs/running.md`, section "Settings".

| Setting | Value |
| --- | --- |
| `MINIOASIS_IMAGE_OWNER` | Whose images to pull, in lowercase: `minioasisagent` for the testing copy, `goldbeluga` for production |
| `MINIOASIS_KOHA_BASE_URL` | `http://127.0.0.1:<port>`, with the port that section 5 found |
| `MINIOASIS_KOHA_CLIENT_ID`, `MINIOASIS_KOHA_CLIENT_SECRET` | The service account's API key (`koha-config.md`) |
| `MINIOASIS_KOHA_LIBRARY_ID` | The code of the library in Koha that new patrons belong to |
| `MINIOASIS_CLOUDFLARE_ACCESS_TEAM_DOMAIN` | The team domain from section 4 |
| `MINIOASIS_CLOUDFLARE_ACCESS_AUDIENCE` | The audience tag of this deployment's Access application, from section 4 |
| `MINIOASIS_CLOUDFLARE_ACCESS_EMAILS` | One or more staff email addresses, separated by commas: the same addresses that the Access application's policy admits |
| `MINIOASIS_STORAGE_ACCESS_KEY_ID`, `MINIOASIS_STORAGE_SECRET_ACCESS_KEY` | The key pair with which the backend signs its requests to the storage, and which the storage accepts. Both containers read the same two values. |
| `MINIOASIS_STORAGE_JWT_SECRET` | A secret that the storage needs to start. Minioasis does not use it otherwise. |
| `MINIOASIS_STORAGE_DB_PASSWORD` | The password of the storage's database, which the storage and its database both read. Never change it after the first start: the database keeps the password that it was created with. |
| `MINIOASIS_TIME_ZONE` | The library's time zone, as an IANA name: `Asia/Kuala_Lumpur` for a library in Malaysia |
| `MINIOASIS_LOST_BOOK_PRICE_MULTIPLE` | What a patron owes for a lost book, as a multiple of the copy's price: a number from 1 to 10 with at most two decimals, such as `2` |
| `MINIOASIS_TELEGRAM_DB_PASSWORD` | The password of the Telegram links' database, which the backend and the database both read. It is required whether or not the bot runs. Never change it after the first start: the database keeps the password that it was created with. |
| `MINIOASIS_TELEGRAM_BOT_TOKEN` | Optional, and a secret: the token of the patrons' Telegram bot. Without it, no bot runs. |
| `MINIOASIS_TELEGRAM_API_URL` | Optional: the address of a server that answers in Telegram's place, such as a proxy during a test week. Unset, the bot calls Telegram. |
| `MINIOASIS_TELEGRAM_REMINDER_DAYS` | Optional: how many days ahead the daily loan reminder looks; 3 when unset |

Generate each of the four storage values, and the password of the Telegram links' database, as a random string of at least 32 characters, once for each deployment, and paste it into `.env`. This command prints one such string of 64 characters, which is safe in `.env` and in the database's address:

```bash
openssl rand -hex 32
```

Put a value in single quotes if it holds a `$` sign, a `#` sign, or a space, for example `MINIOASIS_KOHA_CLIENT_SECRET='a$b#c'`. In an unquoted value, Docker Compose reads `$` as the start of a variable, and cuts the value at a space that is followed by `#`, because it reads the rest as a comment. Write any other value without quotes. `.env` holds only these fifteen required and three optional settings. `docker-compose.yml` uses `MINIOASIS_IMAGE_OWNER` only in the images' names. It passes the backend the seven settings of Koha and Cloudflare Access, the storage's key pair, the time zone, the multiple for a lost book, the password of the Telegram links' database, and the three settings of the Telegram bot (section 1). It passes the storage the key pair, the JWT secret, and the password of the storage's database, and each of the two databases only its own password. If a required setting is missing or empty, every `docker compose` command, `ps`, `logs`, and `down` included, stops with an error that names it, so a broken `.env` must be repaired before Compose can show or stop the containers. A variable of the same name that is exported in the shell overrides the value in `.env`, so the shell that runs `docker compose` must export none of these settings; `docs/running.md` tells a developer to export them, which is right on a development machine and wrong here. `.env` is never committed: `.gitignore` ignores it. The command `docker compose config` prints the values, secrets included, so do not paste its output anywhere.

Then pull the images and start the containers:

```bash
docker compose pull
docker compose up -d
docker compose ps
```

All five services show the status `Up`, and `storage-db` and `telegram-db` also show `healthy`, which takes some seconds at the first start. The storage starts only after its database is healthy. A backend that fails at startup shows the status `Restarting` instead, because Docker starts it again after each failure (`restart: unless-stopped`). Read its log with `docker compose logs backend`: it names the setting that is missing or malformed, never its value. Then check, from the machine itself, that nginx serves the frontend and passes API calls to the backend:

```bash
curl -s -o /dev/null -w '%{http_code}\n' http://127.0.0.1:8090/
curl -s -i -H 'X-Requested-With: XMLHttpRequest' http://127.0.0.1:8090/api/v1/items/1
```

The first command prints `200`. The second answers 401 with the code `unauthenticated`, because the request carries no Cloudflare Access token. An answer 503 with the code `internal_error` means that the backend cannot fetch Cloudflare's signing keys: check the team domain in `.env`, and that the machine reaches `https://<team>.cloudflareaccess.com` over HTTPS.

Last, check that the storage answers on its port. The command prints `200`:

```bash
curl -s -o /dev/null -w '%{http_code}\n' http://127.0.0.1:5100/status
```

A storage that fails at startup shows the status `Restarting`; read its log with `docker compose logs storage`. The backend still starts without the storage, and only the cover photos and portraits fail, with 503. A storage that answers while the backend's requests fail with 500 has a key pair that differs from the backend's: check that `.env` holds each of the two values once, and restart both with `docker compose up -d`.

The backend's log shows that it reached the Telegram links' database. The command prints one line:

```bash
docker compose logs backend | grep 'The database of the Telegram links is ready'
```

If the line is missing after half a minute, read the log of the backend and of `telegram-db`. `Access denied` in the backend's log means that `.env` holds a password other than the one that the database was created with (section 10).

## 7. Add the address to the tunnel

Add the deployment's web address as a public hostname to the tunnel that already runs on the machine, with the service `http://127.0.0.1:8090`.

- **A tunnel managed in the Cloudflare dashboard:** in Zero Trust, open Networks, then Tunnels, choose the machine's tunnel, and add a public hostname with the type HTTP and the URL `127.0.0.1:8090`.
- **A tunnel managed with a configuration file:** add an ingress rule with the address as `hostname` and `http://127.0.0.1:8090` as `service`, above the final catch-all rule. Create the DNS record with `cloudflared tunnel route dns <tunnel> <address>`, and restart `cloudflared`.

Write `127.0.0.1`, not `localhost`: `localhost` can resolve to `::1`, on which nginx does not listen.

`cloudflared` reaches nginx only if it runs on the machine's network. A `cloudflared` that runs as a service on the machine does. A `cloudflared` that runs in a container on Docker's own network does not, because `127.0.0.1` in that container is the container itself; run that container with `--network host` instead.

Then open the address in a browser. Cloudflare Access asks for the Google sign-in, and after it Minioasis shows its start page. Last, open the patron types page, `https://<address>/patron-types`. It reads the patron types from Koha, so a list of patron types shows that the whole path works: the sign-in, the tunnel, nginx, the backend's validation of the token, and the backend's calls to Koha with the service account's key.

## 8. Update, read the logs, and stop

**Update.** Get the newest deployment files, then pull the newest published images and restart the containers whose image changed:

```bash
git pull
docker compose pull && docker compose up -d
```

The images are those of `master`'s newest commit that passed the Checks workflow; the branch that is checked out on the server supplies only `docker-compose.yml` and the documentation.

A server set up before 2026-12-08 has no `MINIOASIS_IMAGE_OWNER` in its `.env`: add that line once (section 6) before the first `docker compose pull`, or every `docker compose` command stops with an error that names it. If its checkout is detached from an earlier `git switch --detach`, run `git switch master` once, so that `git pull` works.

A server set up before brief 028 has no `MINIOASIS_TIME_ZONE` in its `.env`: add the line `MINIOASIS_TIME_ZONE=Asia/Kuala_Lumpur` once (section 6) before the first `docker compose up -d` with the new files, or every `docker compose` command stops with an error that names it. The backend also refuses to start when the value is not an IANA time zone name.

A server set up before brief 039 has no `MINIOASIS_LOST_BOOK_PRICE_MULTIPLE` in its `.env`: add the line `MINIOASIS_LOST_BOOK_PRICE_MULTIPLE=` with the multiple that the library charges, such as `2`, once (section 6) before the first `docker compose up -d` with the new files, or every `docker compose` command stops with an error that names it. The backend also refuses to start when the value is not a number from 1 to 10 with at most two decimals.

A server whose `.env` still holds `MINIOASIS_CLOUDFLARE_ACCESS_EMAIL` must rename it once to `MINIOASIS_CLOUDFLARE_ACCESS_EMAILS` (section 6) before the first `docker compose up -d` with the new files, or every `docker compose` command stops with an error that names it. Several staff email addresses are separated by commas, such as `a@example.org,b@example.org`.

A server set up before brief 062 has no `MINIOASIS_TELEGRAM_DB_PASSWORD` in its `.env`: add the line `MINIOASIS_TELEGRAM_DB_PASSWORD=` with a random string (section 6) once, before the first `docker compose up -d` with the new files, or every `docker compose` command stops with an error that names it. The port 5306 must be free. The links of an older version are in an SQLite file in the volume `telegram-data`. Nothing copies them: each patron sends `/register` again, or the maintainer inserts the links (section 10). The new files do not use that volume. When its links are no longer needed, delete it with `docker volume rm minioasis_telegram-data`.

Each CI build runs `docker build --pull`, which fetches the newest image under each base image's tag, so that the security fixes of that release line reach the next published images: the .NET SDK and the ASP.NET Core runtime 10.0 (`10.0`), Node.js 22 (`22-alpine`), and nginx 1.30 (`1.30-alpine`). A new major version of Node.js, a new minor version of .NET or nginx, and any new major version need a change to the Dockerfile. Docker on the server keeps the old images; `docker image prune` removes those that no container uses.

**Read the logs.** Each service writes its log to Docker:

```bash
docker compose logs backend
docker compose logs --since 1h web
docker compose logs -f
```

`-f` follows the log as it grows; stop it with Ctrl+C. What each container logs:

- **`backend`:**
  - ASP.NET Core's lines at startup, such as the address it listens on.
  - ASP.NET Core's other lines for each request: the endpoint that runs, with its route template and handler name (`Executing endpoint 'HTTP: GET /api/v1/patrons/{id} => GetPatronAsync'`); the status and the .NET type of each JSON answer; for a refused token, the JWT library's `Failed to validate the token.` with its exception and stack trace, the token's key ID, and its values hidden; and, for an unknown path, a line that names the path.
  - For every API request, ASP.NET Core's line `Request starting` with the method and the whole address, path and query included, and its line `Request finished` with the status and the duration. The address names `127.0.0.1:5000`, because nginx sends that as the request's host. In the sandbox these lines were seen for accepted and refused requests.
  - For every call that the backend makes, lines of the categories `System.Net.Http.HttpClient.*` with the method and the address of the call up to its path, with `?*` in place of any query, and, when the call fails, its exception. In the sandbox these lines named the address of Cloudflare's signing keys and, with a stand-in for Koha, the addresses of the calls to Koha, for example `GET http://127.0.0.1:<port>/api/v1/patron_categories?*`.
  - When the Telegram bot runs (brief 038): its start, each command and button press with the chat ID, the patron's card number, the command, and the outcome, and each failure to reach Telegram. It never logs a mobile number, a name, or the text of a message.
  - For the Telegram links (brief 062): one line when their database is ready; one line for each link that staff remove on the page "Telegram", with the chat ID, the patron's number in Koha, and the card number when Koha gives it; and each failure of the database. It never logs the text of a search, a name, or the database's password.
  - Each refused request, with the reason and the `traceId`; and each failure, with its cause and the `traceId` that the client also receives (briefs 001 and 002).

  So the path and query of every API request reach the backend's log. Today the paths of Minioasis's routes hold only Koha's record numbers, such as the number of an item or of a patron (`/api/v1/patrons/{id}`), patron type codes, and, when staff remove a Telegram link, the chat ID. Four routes take query parameters, and those are only `page` and `pageSize`. The backend's calls to Koha carry such numbers, and the name of a fixed list of values, in their paths; their queries, which hold only options of a list, such as the number of entries per page, are not logged. So a patron's number in Koha can appear in the log, and the Telegram bot and the removal of a link add a chat ID and a card number; no name, address, or other contact detail appears. Beyond those lines, an accepted request logs nothing about the person (brief 002, part 3). No line holds the Koha client secret, a Koha access token, a whole Cloudflare Access token, a token's email, or a configured email (briefs 001 and 002, part 3 of each). The backend's logging levels are unchanged by the deployment; whether to quiet ASP.NET Core's and the HTTP client's lines is an open question for the maintainer (`docs/STATE.md`).
- **`storage`:** one line in JSON for each request of the backend, with the method, the path, which holds the bucket and the key, such as `/s3/catalogue/cover/42-standard.webp` or `/s3/patrons/portrait/42-standard.webp`, the status, and the address of Docker's network as the client. In the sandbox these lines held no credential and no photo content. The key names only a title's or a patron's number in Koha.
- **`storage-db`:** Postgres's startup lines and its errors.
- **`telegram-db`:** MariaDB's startup lines and its errors. It does not log the statements that it runs, and it does not print its password.
- **`web`:** the image's startup lines, nginx's `[notice]` startup lines, and nginx's error log. Nginx keeps no access log (`web/nginx/minioasis.conf`), because the access log line of the nginx image holds the staff member's IP address, which Cloudflare passes in `X-Forwarded-For`. The path and query of each API request still reach the backend's log, as above. An error line, for example when the backend does not answer, holds as its client `127.0.0.1`, which is `cloudflared`, not the staff member; the request line, with its path and query; the address of the backend that nginx called, again with the path and query; the deployment's web address as `host`; and the page that made the request as `referrer`. It does not hold `X-Forwarded-For`.

`docker-compose.yml` limits each service's log to five files of 10 MB, so that the logs cannot fill the machine's disk. Older lines are lost.

**Change a setting.** Edit `.env`, then run `docker compose up -d`. Compose recreates each container whose settings changed.

**Stop.** `docker compose down` stops and removes the five containers and keeps the volumes, so the cover photos, portraits, and Telegram links are kept. The containers otherwise restart by themselves after a failure and after a reboot (`restart: unless-stopped`).

## 9. The testing copy and production

The two deployments use the same `docker-compose.yml` and the same commands. Only these differ:

| What | Testing copy | Production |
| --- | --- | --- |
| Machine | The test Koha's own server | The server that runs production Koha |
| Deployment files | This repository, at `master` (section 3) | The production repository |
| Images (`MINIOASIS_IMAGE_OWNER`) | `minioasisagent`, built from this repository's `master` | `goldbeluga`, built from the production repository's `master` |
| `.env` | The test Koha's port, API key, and library; the testing copy's team domain and audience tag | Production Koha's port, API key, and library; production's team domain and audience tag |
| Web address | Its own address | Its own address |
| Access application | Its own, for the testing copy's address, with its own audience tag | Its own, for production's address, with its own audience tag |

Each machine runs one deployment, because both deployments listen on the same four ports, 5000, 5100, 5306, and 8090.

## 10. The Telegram links' database

The table `telegram_chat` holds one row for each linked Telegram chat (brief 062, decision 3). The backend creates it at its first start.

| Column | Value |
| --- | --- |
| `chat_id` | The number of the Telegram chat, negative for a group |
| `patron_id` | The patron's number in Koha, which is the number in the address of the patron's page. It is not the card number. |
| `reminder` | `1` when the patron receives the daily loan reminder, otherwise `0`. Left out of an `INSERT`, it is `1`. |
| `registered_at` | The moment of the registration, in UTC |

The commands below take the password from the container's own settings, so that it is not typed and does not enter the shell's history.

**Open the database.** Leave it again with `exit`:

```bash
docker compose exec telegram-db sh -c 'MYSQL_PWD="$MARIADB_PASSWORD" mariadb -u minioasis_telegram minioasis_telegram'
```

**Insert a link.** Give the chat ID and the patron's number in Koha. `UTC_TIMESTAMP()` is the present moment in UTC; do not use `NOW()`, which depends on the server's time zone. Several links can follow `VALUES`, separated by commas:

```sql
INSERT INTO telegram_chat (chat_id, patron_id, registered_at) VALUES (123456789, 51, UTC_TIMESTAMP());
```

The bot reads a link at each message, reminder, and notice, so an inserted link works at once, without a restart. Staff remove a link on the page "Telegram".

**Back up the links.** Nothing does this by itself. The command writes every link to a file that only its owner can read. Keep the file private, because it connects patrons with their Telegram chats:

```bash
(umask 077; docker compose exec -T telegram-db sh -c 'MYSQL_PWD="$MARIADB_PASSWORD" mariadb-dump --single-transaction -u minioasis_telegram minioasis_telegram' > telegram-links.sql)
```

Write the file outside the folder of the code, or move it away, so that it is never committed.

**Restore the links.** The command replaces the whole table with the one in the file, so links that were added after the backup are lost:

```bash
docker compose exec -T telegram-db sh -c 'MYSQL_PWD="$MARIADB_PASSWORD" mariadb -u minioasis_telegram minioasis_telegram' < telegram-links.sql
```

**The password.** MariaDB stores the password at its first start, when the volume `telegram-db-data` is empty. A later change in `.env` alone makes the backend's sign-in to the database fail. The server's root account has the same password and is allowed only from inside the container.
