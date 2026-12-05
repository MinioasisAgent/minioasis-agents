- **Access:** Level 2
- **Last Updated:** 2026-12-05

# Deploying Minioasis

How the maintainer deploys Minioasis on a server with Docker Compose. The same files deploy both copies of Minioasis: the testing copy, on the test Koha's own server, and production, on the server that runs production Koha. Only the values in `.env` and the web address differ (section 9). How to build and run the application on a development machine is in `docs/running.md`.

## 1. What runs where

`compose.yaml`, at the top of the repository, defines two services. The server builds both images itself with `docker compose up -d --build`; no image is built by CI or kept in a registry.

| Service | Image | Listens on | Built from |
| --- | --- | --- | --- |
| `backend` | Minioasis.Api on the ASP.NET Core 10 runtime, run as the image's non-root user `app` | `127.0.0.1:5000` | `backend/Dockerfile` |
| `web` | nginx 1.30, which serves the frontend's built files and passes `/api/` to the backend (`FE-004`) | `127.0.0.1:8090` | `web/Dockerfile`, with `web/nginx/minioasis.conf` |

Koha runs on the same machine, outside Docker. Cloudflare Tunnel, which already runs on the machine, passes each request for the deployment's web address to nginx, after Cloudflare Access has signed the staff member in.

**Both services use the machine's network (`network_mode: host`).** This is the decision about how the containers reach each other and Koha:

- What is decided: neither container gets a network of its own. Each one shares the machine's network, so `127.0.0.1` inside a container is the machine's `127.0.0.1`.
- Why: brief 001 accepts plain `http` to Koha only for `localhost`, `127.0.0.1`, and `[::1]`, and `FE-004` requires nginx and the backend to listen on localhost only. On Docker's own network, `127.0.0.1` inside a container is the container itself, so neither requirement could be met without a change to brief 001.
- What follows: the backend reaches Koha at `http://127.0.0.1:<Koha's port>` with no change to its code, nginx calls the backend at `127.0.0.1:5000`, and Cloudflare Tunnel reaches nginx at `127.0.0.1:8090`. No port is published, because each service binds its own listening address on `127.0.0.1`. The ports 5000 and 8090 must be free on the machine; 8090 was chosen because a standard Koha installation uses 8080 for its staff interface. The containers are less isolated from the machine than on Docker's own network: a process in either container can reach every service that listens on the machine.

## 2. Install Docker

Install Docker Engine and its Compose plugin as Docker's own documentation describes for the server's Linux distribution ("Install Docker Engine", docs.docker.com). Then check both, and make Docker start when the machine starts, so that the containers come back after a reboot:

```bash
docker version
docker compose version
sudo systemctl enable --now docker
```

## 3. Get the code

Choose a folder on the server for the code, for example `/opt/minioasis`, and run every later command in this file from that folder.

- **Production:** clone the production repository, `GoldBeluga/minioasis`. It is private, so the server needs read access to it, for example a read-only deploy key.

  ```bash
  git clone https://github.com/GoldBeluga/minioasis.git /opt/minioasis
  ```

- **The testing copy:** clone this repository, `MinioasisAgent/minioasis-agents`, and check out the branch to try, for example a `ready/*` branch that waits for transfer:

  ```bash
  git clone https://github.com/MinioasisAgent/minioasis-agents.git /opt/minioasis
  cd /opt/minioasis
  git switch --detach origin/ready/<NNN>-<short-name>
  ```

The maintainer has not yet decided which code the testing copy runs. Either way works with these files, because `compose.yaml` and the Dockerfiles are the same in both repositories.

## 4. Create the Access application

Create the Cloudflare Access application for this deployment's web address exactly as `docs/transfer.md`, section 2, "In Cloudflare Access", describes. Each deployment has its own address and its own Access application.

Create it before the address is added to the tunnel (section 7), so that the address is never reachable without a sign-in. Note two values for `.env`: the application's audience tag, and the team domain, `https://<team>.cloudflareaccess.com`.

## 5. Find Koha's port and test it

Koha's REST API is served by Apache, on the same sites as Koha's OPAC and staff interface. Find the ports on which Apache serves Koha:

```bash
sudo apachectl -S
```

The output lists each virtual host with its port and name; a Koha instance's sites are defined in `/etc/apache2/sites-available/<instance>.conf`. Then test the port from the machine itself, before Minioasis is started:

```bash
curl -s -o /dev/null -w '%{http_code} %{content_type}\n' http://127.0.0.1:<port>/api/v1/
curl -s http://127.0.0.1:<port>/api/v1/ | grep -o '"title":"Koha REST API"'
```

The right port answers `200 application/json; charset=utf8` to the first command, and the second command prints `"title":"Koha REST API"`. The test Koha answered `/api/v1/` this way through its public address on 2026-12-05; nobody has yet run these commands on `127.0.0.1` of a Koha server.

If the answer is different:

- **An HTML page, or another site's answer.** Apache chooses the virtual host by the request's `Host` header, which names `127.0.0.1`. When no virtual host names `127.0.0.1`, Apache uses the first virtual host defined for that port, which may be Apache's default page or another Koha instance. Add the line `ServerAlias 127.0.0.1` to Koha's virtual host for that port in `/etc/apache2/sites-available/<instance>.conf`, run `sudo apachectl configtest` and then `sudo systemctl reload apache2`, and test again. Minioasis's requests to Koha also name `127.0.0.1` as their host, so this change is what makes them reach Koha.
- **A redirect, status 301 or 302.** That site sends plain `http` on to `https`. Minioasis needs a port on which Koha answers plain `http` on `127.0.0.1`, because brief 001 accepts `http` only for localhost, and no certificate is issued for `127.0.0.1`. Use another of Koha's sites, or configure one that answers `http`.
- **Connection refused.** Apache does not listen on `127.0.0.1` for that port, for example because its `Listen` line names only the machine's public address. Make Apache also listen on `127.0.0.1`.

## 6. Create `.env` and start

`.env` holds the backend's seven settings, and two of them are secrets. Create it from the example, readable only by its owner:

```bash
cp .env.example .env
chmod 600 .env
```

Replace every value in `.env`. What each setting means is in `docs/running.md`, "Run the API".

| Setting | Value |
| --- | --- |
| `MINIOASIS_KOHA_BASE_URL` | `http://127.0.0.1:<port>`, with the port that section 5 found |
| `MINIOASIS_KOHA_CLIENT_ID`, `MINIOASIS_KOHA_CLIENT_SECRET` | The service account's API key (`koha-config.md`, section 1) |
| `MINIOASIS_KOHA_LIBRARY_ID` | The code of the library in Koha that new members belong to |
| `MINIOASIS_CLOUDFLARE_ACCESS_TEAM_DOMAIN` | The team domain from section 4 |
| `MINIOASIS_CLOUDFLARE_ACCESS_AUDIENCE` | The audience tag of this deployment's Access application, from section 4 |
| `MINIOASIS_CLOUDFLARE_ACCESS_EMAIL` | The one staff email, the same one that the Access application's policy admits |

Write each value without quotes. Put a value in single quotes only if it holds a `$` sign, because Docker Compose reads `$` in an unquoted value as the start of a variable. `.env` is never committed: `.gitignore` ignores it. The command `docker compose config` prints the values, secrets included, so do not paste its output anywhere.

Then build the images and start the containers:

```bash
docker compose up -d --build
docker compose ps
```

Both services show the status `Up`. If the backend stops at once, its log names the setting that is missing or malformed, never its value (section 8). Then check, from the machine itself, that nginx serves the frontend and passes API calls to the backend:

```bash
curl -s -o /dev/null -w '%{http_code}\n' http://127.0.0.1:8090/
curl -s -i -H 'X-Requested-With: XMLHttpRequest' http://127.0.0.1:8090/api/v1/items/1
```

The first command prints `200`. The second answers 401 with the code `unauthenticated`, because the request carries no Cloudflare Access token. An answer 503 with the code `internal_error` means that the backend cannot fetch Cloudflare's signing keys: check the team domain in `.env`, and that the machine reaches `https://<team>.cloudflareaccess.com` over HTTPS.

## 7. Add the address to the tunnel

Add the deployment's web address as a public hostname to the tunnel that already runs on the machine, with the service `http://127.0.0.1:8090`.

- **A tunnel managed in the Cloudflare dashboard:** in Zero Trust, open Networks, then Tunnels, choose the machine's tunnel, and add a public hostname with the type HTTP and the URL `127.0.0.1:8090`.
- **A tunnel managed with a configuration file:** add an ingress rule with the address as `hostname` and `http://127.0.0.1:8090` as `service`, above the final catch-all rule. Create the DNS record with `cloudflared tunnel route dns <tunnel> <address>`, and restart `cloudflared`.

Write `127.0.0.1`, not `localhost`: `localhost` can resolve to `::1`, on which nginx does not listen.

`cloudflared` reaches nginx only if it runs on the machine's network. A `cloudflared` that runs as a service on the machine does. A `cloudflared` that runs in a container on Docker's own network does not, because `127.0.0.1` in that container is the container itself; run that container with `--network host` instead.

Then open the address in a browser. Cloudflare Access asks for the Google sign-in, and after it Minioasis shows its start page.

## 8. Update, read the logs, and stop

**Update.** Get the new code, then build and restart in the same way:

```bash
git pull
docker compose up -d --build
```

On the testing copy, check out the next branch to try in place of `git pull`, as section 3 shows. Docker keeps the old images; `docker image prune` removes those that no container uses.

**Read the logs.** Each service writes its log to Docker:

```bash
docker compose logs backend
docker compose logs --since 1h web
docker compose logs -f
```

`-f` follows the log as it grows; stop it with Ctrl+C. Docker's default log driver keeps container logs without a size limit. A limit can be set for the whole machine in Docker's `/etc/docker/daemon.json` ("Configure logging drivers", docs.docker.com).

**Change a setting.** Edit `.env`, then run `docker compose up -d`. Compose recreates the backend's container with the new values.

**Stop.** `docker compose down` stops and removes both containers. The containers otherwise restart by themselves after a failure and after a reboot (`restart: unless-stopped`).

## 9. The testing copy and production

The two deployments use the same `compose.yaml`, the same Dockerfiles, and the same commands. Only these differ:

| What | Testing copy | Production |
| --- | --- | --- |
| Machine | The test Koha's own server | The server that runs production Koha |
| Code | This repository, at the branch to try (section 3) | The production repository |
| Web address | Its own address | Its own address |
| Access application | Its own, with its own audience tag | Its own, with its own audience tag |
| `.env` | The test Koha's port, API key, and library; the testing copy's audience tag | Production Koha's port, API key, and library; production's audience tag |

Each machine runs one deployment, because both deployments listen on the same two ports, 5000 and 8090.
