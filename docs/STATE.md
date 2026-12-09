- **Access:** Level 1
- **Last Updated:** 2026-12-09

# State

A snapshot of where the work stands. Agents overwrite this file in the pull request that changes it; it is not a log. Read it first in every session.

This file holds only what GitHub and Git cannot show. Work in progress is the list of open pull requests, and the maintainer's queue is the open pull requests labelled `needs-human`.

## Current work

- Brief 005, instant form checks (`docs/briefs/005-instant-form-checks.md`), is `built` (2026-12-08) and waits for the maintainer's transfer from the branch `ready/005-instant-form-checks`. It changes the add member and member types pages only, and no data in Koha, so the maintainer may skip manual acceptance.
- Brief 006, find member (`docs/briefs/006-find-member.md`), is `built` (2026-12-08) and waits for the maintainer's transfer from the branch `ready/006-find-member-2`, which adds the maintainer's change of rule 2.2 (an IC typed with spaces or hyphens is found) to `ready/006-find-member`. It changes no data in Koha, so the maintainer may skip manual acceptance.
- Brief 004, manage member types (`docs/briefs/004-manage-member-types.md`), is `built` (2026-12-05) and waits for the maintainer's transfer from the branch `ready/004-manage-member-types`. It changes data in Koha, so manual acceptance is required.
- Brief 003, add member (`docs/briefs/003-add-member.md`), is `built` (2026-12-05) and waits for the maintainer's transfer from the branch `ready/003-add-member`. It changes data in Koha, so manual acceptance is required (`docs/process.md`, section 5).
- Brief 002, staff access control (`docs/briefs/002-staff-access-control.md`), is `built` (2026-11-26) and waits for the maintainer's transfer from the branch `ready/002-staff-access-control`. It changed no frontend.
- Brief 001, get item (`docs/briefs/001-get-item.md`), is `built` (2026-11-23) and waits for the maintainer's transfer from the branch `ready/001-get-item`.

## What exists

Each brief describes what its feature does; the code and `docs/running.md` say how to run it.

- **Backend** (`backend/`): the three projects of `AR-001`, each with a `.Tests` project (xUnit v3), and `scripts/preflight.sh`. The connection to Koha (client-credentials token, deadline, bearer and charset handlers), the API error contract with `backend/Minioasis.Api/Resources/errors.en.json`, and staff access control (Cloudflare Access JWT, one configured email).
- **Frontend** (`web/`): the tools of `FE-001`, the app shell, the API client (`web/src/api/client.ts`) with the 401 rule of `FE-004`, the add member page, the member page, the member types page, and the find member page. Since brief 005, the add member and member type forms check every field at once when staff press their button, and no control on them is ever disabled (`FE-007`).
- **Features built:** brief 001 get item, 002 staff access control, 003 add member, 004 manage member types, 005 instant form checks, 006 find member. Each waits for transfer from its `ready/` branch.
- **Deployment** (2026-12-05): `docker-compose.yml`, `backend/Dockerfile`, `web/Dockerfile`, `web/nginx/minioasis.conf`, and `.env.example`; both containers use the machine's network and listen on `127.0.0.1` only.
- **Test Koha data:** the categories `FREE` (fee 0) and `SPIKE` (fee 30), and the `Bsort1` value `Family`, which the test Koha checks rely on. `JOINTCHECK` stays until the maintainer deletes it.
- **Not seen against the test Koha,** because it cannot be made to give these answers (stand-in tests cover them): brief 003's unconfirmed-payment warning, empty lists, and the masked 502; brief 004's empty list, a member type that no longer exists, and a type without a membership length.
- **Rulebook:** `CLAUDE.md`, `docs/process.md`, `docs/best-practices/`, and the roles `coder` and `checker` (2026-12-05).

## Next

- Brief 007, lend a book (`docs/briefs/007-lend-a-book.md`), is a `draft` and waits for the maintainer's acceptance. Briefs 005 and 006 are built, and their `ready/` branches wait for the maintainer's transfer.
- Brief 008, return books (`docs/briefs/008-return-books.md`), is a `draft` that waits for the maintainer's acceptance. It is built after brief 007, lend a book. Before its test Koha checks run, the maintainer turns on `HoldsAutoFill` in the test Koha (`koha-config.md`, section 5).

## Recent decisions

- How the containers reach each other and Koha (2026-12-05, proposed by the agent on 2026-12-05 and accepted by the maintainer with the pull request of the deployment files): both containers use the machine's network (`network_mode: host`). Brief 001 accepts plain `http` to Koha only for localhost, and inside a container on Docker's own network `localhost` is the container itself. On the machine's network, the backend reaches Koha at `http://127.0.0.1:<port>` with no change to brief 001, and nginx and the backend listen on the machine's `127.0.0.1` themselves, so no port is published. Brief 002, part 4, was amended to match. The consequence is that the containers can reach every service that listens on the machine (`docs/deploying.md`, section 1).
- The deployment (2026-12-05, the maintainer): Docker Compose, and the same files for the testing copy, on the test Koha's own server, and for production, on the server that runs production Koha. What differs is the machine, the values in `.env`, the web address, and its Access application. Since 2026-12-08, neither server builds images: CI builds both only from `master` commits that passed the Checks workflow and pushes them to GitHub's container registry (`.github/workflows/publish-images.yml`), and each server pulls the `latest` images of the owner that `MINIOASIS_IMAGE_OWNER` in `.env` names. So the testing copy runs this repository's `master`, not a `ready/*` branch. Each deployment has its own web address and its own Cloudflare Access application, and the Cloudflare Tunnel that already runs on the server points the address to nginx on localhost.
- The first staff capability (2026-12-04): add member, the maintainer's decision, which replaces the choice of check-in of 2026-12-03. The move to Koha 26.11 stays, because check-in will need it later.
- Koha 26.11 (2026-12-03): the project moves from Koha 26.05 to Koha 26.11, the maintainer's decision. The reason is check-in, which the maintainer had chosen as the first staff capability: Koha 26.05 has no REST route that checks an item in, and Koha 26.11 adds `POST /checkins`, which Koha marks as experimental. The consequence is that every later brief takes its evidence from Koha 26.11. Briefs 001 and 002 keep the evidence that they recorded on Koha 26.05, and their test Koha checks passed again on Koha 26.11 on 2026-12-04. The two focused contracts, `contracts/oauth.openapi.json` and `contracts/items.openapi.json`, and their generated clients follow the Koha 26.11 contract since 2026-12-04 (`EX-002`): the barcode's maximum length is 32, and Koha's error answer has the optional property `policy`.
- The test framework, xUnit v3 (`xunit.v3.mtp-off`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`), accepted by merging the foundation pull request.

- The frontend (2026-11-24): a single-page application in `web/`, served by nginx, and built by its own coder from the API contract (`CLAUDE.md`, section 1, and `docs/best-practices/frontend/`). Its foundation exists since 2026-11-30. The browser check of a feature (`docs/process.md`, section 4) first ran for brief 003 on 2026-12-04.
- The frontend foundation (2026-11-30): the plan, the app shell of the maintainer's design without sample content, and the extra packages lucide-react, class-variance-authority, clsx, tailwind-merge, and `@fontsource-variable/inter`, accepted by the maintainer in the session. On 2026-12-01 the maintainer removed the narrow-screen layout, because staff use only full-size desktop screens.
- The production path (2026-11-24): browser, Cloudflare Access, Cloudflare Tunnel, nginx, backend (`FE-004`). Everything runs in Docker except Koha (2026-11-25). Since 2026-12-05 both containers use the machine's network, nginx and the backend listen on the machine's `127.0.0.1` only, and no port is published.
- The browser check and the test Koha (2026-11-25): nothing in the application's code sends the Cloudflare Access headers. For the browser check, the backend reaches the test Koha through a helper program in `tools/browser-check/` that adds them (since 2026-12-05 in the repository, at tundx's request; before that it was kept outside). It worked with plain requests on 2026-11-25, and with the running backend behind it on 2026-12-04.

## Open questions for the maintainer

- **How the cover photos are backed up (brief 012).** The maintainer decided on 2026-12-09 that the photos have no backup for now. A backup needs the storage's folder and its database together, because the database maps the generated file names on disk. It must be settled before brief 012 reaches production.
- **The one-time setup** in `docs/transfer.md`, section 2: is the `needs-human` label created, is `GoldBeluga` a collaborator, and is branch protection set?
- **How the deployment files first reach production.** They are on `master` since their merge, but no existing `ready/*` branch holds them: `ready/001-get-item` to `ready/004-manage-member-types` were cut before it. So production receives them with the transfer of the next `ready/*` branch, which is cut from `master`. Until then, production cannot be deployed with `docs/deploying.md`; after it, the production repository's workflow must also have published its two images, and they must be set to public (`docs/deploying.md`, section 3). Whether the maintainer waits for that transfer or wants the files transferred on their own is the maintainer's decision.
- **Calling the API in local development.** Vite's development server passes `/api/` to the backend, but after brief 002 the backend refuses every call without a Cloudflare Access token, and nothing in development adds one. So in development every API call gets 401, and a screen that calls the API cannot be tried locally against a real backend. The application holds no development mode (brief 002, part 4). The stand-in for Cloudflare Access in `tools/browser-check/` can supply a token (`docs/running.md`). Whether developers need more is the maintainer's decision.
- **When production Koha moves to Koha 26.11.** The project uses Koha 26.11 since 2026-12-04, and production Koha must run it before a capability that is built on it is transferred. Briefs 001 and 002 were verified on Koha 26.05, and their test Koha checks passed again on Koha 26.11 on 2026-12-04. Whether their `ready/` branches are transferred before or after the upgrade of production Koha is the maintainer's decision.
- **Whether the backend's framework log lines are quieted.** At its current logging levels the backend logs, for every API request, ASP.NET Core's lines `Request starting` and `Request finished` with the request's whole address, path and query included, and, for each call that it makes, `System.Net.Http.HttpClient.*` lines with the call's address up to its path and `?*` in place of any query. These lines were seen for the call for Cloudflare's signing keys and, with a stand-in for Koha, for the calls to Koha (`docs/deploying.md`, section 8). Today the paths hold Koha's record numbers, a member's number included (`/api/v1/members/{id}`), and member type codes, and no route takes a query parameter, so these lines hold no name, address, or other contact detail. A later route with a person's details in its path or query would put them into the log, which brief 002, part 3, rules out for an accepted request. Lowering the level of the categories `Microsoft.AspNetCore` and `System.Net.Http.HttpClient` would remove the lines, and with them the record of which calls were made. The deployment does not change the levels; whether to lower them, now or when such a route is planned, is the maintainer's decision.
- **Whether CI's jobs `frontend` and `rulebook` become required checks.** `docs/process.md`, section 5, requires CI's required checks, and only `backend` is required today, and branch protection is the maintainer's setting (`docs/transfer.md`, section 2). `rulebook` runs the rule index check and the test of the test Koha machine script, which ran in `backend` until 2026-12-07.

## Production transfers

| Capability | Transfer branch | Merged into production | Manual acceptance |
| --- | --- | --- | --- |
| — | — | none yet | — |

## Environment

- Agents need the .NET 10 SDK to run the backend's checks, and Node.js 22.22 or later with npm to run the frontend's.
- The test Koha runs on an EC2 machine that agents start and stop with `scripts/test-koha-machine.sh` (2026-12-05). It started and stopped the machine for the first time on 2026-12-07: Koha issued a token 38 seconds after the start, and answered Cloudflare 530 again 20 seconds after the stop.
- `web/` uses TypeScript 5.9, not the newest major version: openapi-typescript 7 accepts TypeScript 5 only, and typescript-eslint 8 accepts TypeScript below 6.1 (checked 2026-11-30). A move to a newer major version is Level 2, and waits for both.
- The project uses Koha 26.11 (`CLAUDE.md`, section 1). Manual acceptance runs against that version. The contract file does not state its Koha version: its `info.version` is the REST API version, `1`.
- Agents may call only the test Koha that the maintainer provides (`TS-013`). It runs Koha 26.11 since 2026-12-04, as the maintainer states; no response shows the version, but it answers on the check-in routes that exist only from Koha 26.11. It sits behind Cloudflare Access, so every request sends the two Cloudflare Access headers (`TS-013`). A session reached it on 2026-11-23: a client-credentials token request with HTTP Basic, and one with the credentials in the body, returned 200; an API call with the token returned 200. It holds one hand-made record: bibliographic record 1 with item 1, barcode `MINIOASIS-TEST-0001`, added on 2026-11-23 at the maintainer's word. No check depends on it.
