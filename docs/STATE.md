- **Access:** Level 1
- **Last Updated:** 2026-12-05

# State

A snapshot of where the work stands. Agents overwrite this file in the pull request that changes it; it is not a log. Read it first in every session.

This file holds only what GitHub and Git cannot show. Work in progress is the list of open pull requests, and the maintainer's queue is the open pull requests labelled `needs-human`.

## Current work

- The frontend foundation (`docs/ROADMAP.md`), a Level 2 change that the maintainer accepted as a plan on 2026-11-30. It is not a capability, so it has no brief and no verification.
- Brief 003, add member (`docs/briefs/003-add-member.md`), is `built` (2026-12-05) and waits for the maintainer's transfer from the branch `ready/003-add-member`. It changes data in Koha, so manual acceptance is required (`docs/process.md`, section 9).
- Brief 002, staff access control (`docs/briefs/002-staff-access-control.md`), is `built` (2026-11-26) and waits for the maintainer's transfer from the branch `ready/002-staff-access-control`. It changed no frontend.
- Brief 001, get item (`docs/briefs/001-get-item.md`), is `built` (2026-11-23) and waits for the maintainer's transfer from the branch `ready/001-get-item`.

## What exists

- **`koha-config.md`** (2026-12-04): what must be configured in Koha for Minioasis to work. `limitation.md` records what Minioasis cannot do because of Koha.
- **The rulebook,** and the starting configuration: `.editorconfig`, `.gitattributes`, `.gitignore`, the official Koha contract (`contracts/official_koha_openapi.json`), which the maintainer supplied on 2026-12-04 as the contract of Koha 26.11, and the pinned NSwag client generator (`backend/dotnet-tools.json`, `backend/nswag.json`).
- **The foundation,** in `backend/` since 2026-11-25: `minioasis.slnx` and the three projects of `AR-001` (`Minioasis.Application`, `Minioasis.Api`, `Minioasis.Koha`), and a `.Tests` project for each (`TS-004`), with the test framework xUnit v3. `scripts/preflight.sh` runs on them. How to build, test, and run is in `docs/running.md`.
- **Brief 001 (`built`, reviewed and verified on 2026-11-23):**
  - `GET /api/v1/items/{id}`, which returns an item's identifiers, barcode, and call number.
  - The API error contract: Problem Details with `code` and `traceId`, masked server failures, `not_found` and `method_not_allowed`, the errors of HTTP itself that Api defines, the message file `backend/Minioasis.Api/Resources/errors.en.json`, and its startup check.
  - The connection to Koha: the three `MINIOASIS_KOHA_*` settings and their startup check, the client-credentials token provider, the deadline, bearer, and charset handlers, and the focused contracts `contracts/oauth.openapi.json` and `contracts/items.openapi.json` with their generated clients.
  - The test Koha checks for behaviors 1, 5, 8, 12, 14, and 26 (`Category=TestKoha`).
- **Brief 002 (`built`, reviewed and verified on 2026-11-26):**
  - Every request, on every path, is checked in front of routing by `Minioasis.Api/Authentication/`: the Cloudflare Access signing keys, the token in `Cf-Access-Jwt-Assertion` (ASP.NET's JWT bearer authentication, package `Microsoft.AspNetCore.Authentication.JwtBearer`), the one configured email, and `X-Requested-With: XMLHttpRequest`. The answers are 401 `unauthenticated`, 403 `access_denied`, 403 `request_refused`, and the masked 503 with the internal code `access.keys_unavailable`.
  - The three `MINIOASIS_CLOUDFLARE_ACCESS_*` settings and their startup check. How to set them and how to call the API by hand is in `docs/running.md`.
  - The test Koha check for behavior 16 (`Category=TestKoha`, in `backend/Minioasis.Api.Tests/TestKoha/`), which validates a token that Cloudflare Access issued against Cloudflare's real keys.
- **Brief 003 (`built`, reviewed and verified on 2026-12-05):**
  - `POST /api/v1/members`, which adds a member in Koha and records the enrolment fee as paid; `GET /api/v1/members/{id}`; `GET /api/v1/member-types`, to which brief 004 adds six values; and `GET /api/v1/member-groups`. The error category "Conflict" (409) is new.
  - The focused contracts `contracts/patrons.openapi.json`, `contracts/patron_categories.openapi.json`, and `contracts/authorised_values.openapi.json` with their generated clients. Every generation command passes the variable `SerializerOptionsMethod` (`docs/running.md`); the commands in part 7 of the brief lack it.
  - The setting `MINIOASIS_KOHA_LIBRARY_ID` and its startup check (`docs/running.md`).
  - The first two screens: the add member page, laid out in four columns so that the form fits a full-size screen without scrolling, and the member page. The shadcn/ui components Input, Label, Textarea, Native Select, Radio Group, and Alert are copied in.
  - The test Koha checks for behaviors 1, 9, 10, 13, 14, 21, 23, and 25 (`Category=TestKoha`). The test Koha holds for them the categories `FREE` (fee 0) and `SPIKE` (fee 30), and the `Bsort1` value `Family`.
  - The joint check ran in the browser at 1920x930 against the running backend and the test Koha, with the two helper programs outside the repository.
  - Not seen against the test Koha, because it cannot be made to give these answers: the warning for a payment that is not confirmed, the messages for empty lists, and the masked 502. Tests with stand-in answers cover them.
- **Brief 004 (`built`, reviewed and verified on 2026-12-05):**
  - `POST /api/v1/member-types`, which creates a patron category in Koha and then sets its circulation rules; `PUT /api/v1/member-types/{id}/limits`, which sets the circulation rules of an existing member type; and `GET /api/v1/member-types`, which now also reads the circulation rules and answers the membership length and the five limits of each type, or `null` for a value that Koha does not hold.
  - The focused contract `contracts/circulation_rules.openapi.json` with its generated client, and the operation `addCategory` in `contracts/patron_categories.openapi.json`. The read of the rules and the create are sent by hand on the shared Koha HTTP client, for the reasons in the brief's part 7.
  - The member types page (`/member-types`), with the forms "Add member type" and "Change", and the add member form's Expiry Date, which follows the membership length of the chosen type. The shadcn/ui components Dialog and Table are copied in.
  - The test Koha checks for behaviors 1 and 12 (`Category=TestKoha`), which set and restore the circulation rules of the category `SPIKE`. No automatic check creates a category, because Koha's API cannot delete one.
  - The joint check ran in the browser at 1920x1080 against the running backend and the test Koha. With the maintainer's permission it added one member type, "Joint check" (`JOINTCHECK`), which stays in the test Koha until the maintainer deletes it there.
  - Not seen against the test Koha, because it cannot be made to give these answers: the empty list, a member type that no longer exists, and a type without a membership length. Tests with stand-in answers cover them. Koha's own behavior with the limits (what applies until they are saved, and how they affect a loan) needs the maintainer's manual acceptance.
- **The frontend foundation (2026-11-30):**
  - `web/`, built only with the tools of `FE-001`: React, TypeScript in strict mode, Vite, Tailwind CSS, shadcn/ui on Base UI, React Router as a library, openapi-typescript, openapi-fetch, Vitest, ESLint, Prettier, and npm with `web/package-lock.json`. The maintainer also accepted lucide-react, class-variance-authority, clsx, tailwind-merge, and `@fontsource-variable/inter`. Six packages are there because an approved tool needs them (`FE-001`): `@vitejs/plugin-react` and `@tailwindcss/vite` (React and Tailwind CSS inside Vite), `typescript-eslint` (ESLint for TypeScript), and `@types/react`, `@types/react-dom`, and `@types/node` (types for the strict type check; `@types/node` for `vite.config.ts`).
  - The app shell of the maintainer's design, as a skeleton: a 248px sidebar with the logo tile and the one entry "Home", a 56px header with the light and dark theme switch, and an empty Home page. The sidebar always shows: staff use only full-size desktop screens (the maintainer, 2026-12-01), so there is no narrow-screen layout. The design's tokens are the Tailwind theme in `web/src/index.css`. The theme is `data-theme` on the document's root element, and the staff member's choice is kept in localStorage. The one shadcn/ui component copied in is Button.
  - `contracts/minioasis.openapi.json` (OpenAPI 3.1), with `GET /api/v1/items/{id}` and, on it, the answers of briefs 001 and 002. Since 2026-12-04 it also holds the four routes of brief 003. The types generated from it are in `web/src/api/generated/schema.ts`.
  - The one API client (`web/src/api/client.ts`), which calls relative paths under `/api/`, sends `X-Requested-With: XMLHttpRequest` on every call, and handles no token; and the 401 rule of `FE-004` (`web/src/api/signInRecovery.ts`), with its tests.
  - Vite's development server passes `/api/` to the backend at `http://localhost:5000`. Nginx's configuration for production is `web/nginx/minioasis.conf`.
  - CI's job `frontend` in `.github/workflows/checks.yml`, beside the job `backend`. How to install, run, test, build, and regenerate the types is in `docs/running.md`.
- **The deployment files (2026-12-05):** `compose.yaml`, `backend/Dockerfile`, `web/Dockerfile`, `web/nginx/minioasis.conf`, and `.env.example`. `compose.yaml` builds and runs two containers on the server with `docker compose up -d --build`: the backend, which listens on `127.0.0.1:5000`, and nginx with the frontend's files, which listens on `127.0.0.1:8090`, keeps no access log, and forbids framing by other sites. Both use the machine's network (`network_mode: host`). How to deploy is in `docs/deploying.md`. The images were built and run in an agent's sandbox; nobody has yet run them on a Koha server.

## Next

- No brief is in work. Brief 004, manage member types, is built, and the branch `ready/004-manage-member-types` waits for the maintainer's transfer. The maintainer chooses the next capability (`docs/ROADMAP.md`).
- Check in is set aside (`docs/ROADMAP.md`).

## Recent decisions

- How the containers reach each other and Koha (2026-12-05, accepted with the pull request of the deployment files): both containers use the machine's network (`network_mode: host`). Brief 001 accepts plain `http` to Koha only for localhost, and inside a container on Docker's own network `localhost` is the container itself. On the machine's network, the backend reaches Koha at `http://127.0.0.1:<port>` with no change to brief 001, and nginx and the backend listen on the machine's `127.0.0.1` themselves, so no port is published. Brief 002, part 4, was amended to match. The consequence is that the containers can reach every service that listens on the machine (`docs/deploying.md`, section 1).
- The deployment (2026-12-05, the maintainer): Docker Compose, and the same files for the testing copy, on the test Koha's own server, and for production, on the server that runs production Koha. What differs is the machine, the code checked out there, the values in `.env`, the web address, and its Access application. The testing copy runs a `ready/*` branch cut after the deployment files were merged, or `master` until such a branch exists (`docs/deploying.md`, section 3). The server builds the images itself; neither CI nor a registry builds or holds them. Each deployment has its own web address and its own Cloudflare Access application, and the Cloudflare Tunnel that already runs on the server points the address to nginx on localhost.
- The first staff capability (2026-12-04): add member, the maintainer's decision, which replaces the choice of check-in of 2026-12-03. The move to Koha 26.11 stays, because check-in will need it later.
- Koha 26.11 (2026-12-03): the project moves from Koha 26.05 to Koha 26.11, the maintainer's decision. The reason is check-in, which the maintainer had chosen as the first staff capability: Koha 26.05 has no REST route that checks an item in, and Koha 26.11 adds `POST /checkins`, which Koha marks as experimental. The consequence is that every later brief takes its evidence from Koha 26.11. Briefs 001 and 002 keep the evidence that they recorded on Koha 26.05, and their test Koha checks passed again on Koha 26.11 on 2026-12-04. The two focused contracts, `contracts/oauth.openapi.json` and `contracts/items.openapi.json`, and their generated clients follow the Koha 26.11 contract since 2026-12-04 (`EX-002`): the barcode's maximum length is 32, and Koha's error answer has the optional property `policy`.
- The test framework, xUnit v3 (`xunit.v3.mtp-off`, `xunit.runner.visualstudio`, `Microsoft.NET.Test.Sdk`), accepted by merging the foundation pull request.

- The frontend (2026-11-24): a single-page application in `web/`, served by nginx, and built by its own coder from the API contract (`CLAUDE.md`, section 1, and `docs/best-practices/frontend.md`). Its foundation exists since 2026-11-30. The joint check (`docs/process.md`, section 8) first ran for brief 003 on 2026-12-04.
- The frontend foundation (2026-11-30): the plan, the app shell of the maintainer's design without sample content, and the extra packages lucide-react, class-variance-authority, clsx, tailwind-merge, and `@fontsource-variable/inter`, accepted by the maintainer in the session. On 2026-12-01 the maintainer removed the narrow-screen layout, because staff use only full-size desktop screens.
- The production path (2026-11-24): browser, Cloudflare Access, Cloudflare Tunnel, nginx, backend (`FE-004`). Everything runs in Docker except Koha (2026-11-25). Since 2026-12-05 both containers use the machine's network, nginx and the backend listen on the machine's `127.0.0.1` only, and no port is published.
- The joint check and the test Koha (2026-11-25): nothing in the application's code sends the Cloudflare Access headers. For the joint check, the backend reaches the test Koha through a helper program that is kept outside the repository and adds them (`docs/process.md`, section 8). It worked with plain requests on 2026-11-25, and with the running backend behind it on 2026-12-04.

## Open questions for the maintainer

- **The one-time setup** in `docs/transfer.md`, section 2: is the `needs-human` label created, is `GoldBeluga` a collaborator, and is branch protection set?
- **Whether get item is transferred to production before staff access control (brief 002) is built.**
- **How the deployment files first reach production.** They are on `master` since their merge, but no existing `ready/*` branch holds them: `ready/001-get-item` to `ready/004-manage-member-types` were cut before it. So production receives them with the transfer of the next `ready/*` branch, which is cut from `master`. Until then, production cannot be deployed with `docs/deploying.md`. Whether the maintainer waits for that transfer or wants the files transferred on their own is the maintainer's decision.
- **Calling the API in local development.** Vite's development server passes `/api/` to the backend, but after brief 002 the backend refuses every call without a Cloudflare Access token, and nothing in development adds one. So in development every API call gets 401, and a screen that calls the API cannot be tried locally against a real backend. The application holds no development mode (brief 002, part 4). The joint check uses a stand-in outside the repository (`docs/process.md`, section 8). Whether developers need more is the maintainer's decision.
- **When production Koha moves to Koha 26.11.** The project uses Koha 26.11 since 2026-12-04, and production Koha must run it before a capability that is built on it is transferred. Briefs 001 and 002 were verified on Koha 26.05, and their test Koha checks passed again on Koha 26.11 on 2026-12-04. Whether their `ready/` branches are transferred before or after the upgrade of production Koha is the maintainer's decision.
- **Whether CI's job `frontend` becomes a required check.** `docs/process.md`, section 12, names only `backend` as required, and branch protection is the maintainer's setting (`docs/transfer.md`, section 2).

## Production transfers

| Capability | Transfer branch | Merged into production | Manual acceptance |
| --- | --- | --- | --- |
| — | — | none yet | — |

## Environment

- Agents need the .NET 10 SDK to run the backend's checks, and Node.js 22.22 or later with npm to run the frontend's.
- `web/` uses TypeScript 5.9, not the newest major version: openapi-typescript 7 accepts TypeScript 5 only, and typescript-eslint 8 accepts TypeScript below 6.1 (checked 2026-11-30). A move to a newer major version is Level 2, and waits for both.
- The project uses Koha 26.11 (`CLAUDE.md`, section 1). Manual acceptance runs against that version. The contract file does not state its Koha version: its `info.version` is the REST API version, `1`.
- Agents may call only the test Koha that the maintainer provides (`TS-013`). It runs Koha 26.11 since 2026-12-04, as the maintainer states; no response shows the version, but it answers on the check-in routes that exist only from Koha 26.11. It sits behind Cloudflare Access, so every request sends the two Cloudflare Access headers (`TS-013`). A session reached it on 2026-11-23: a client-credentials token request with HTTP Basic, and one with the credentials in the body, returned 200; an API call with the token returned 200. It holds one hand-made record: bibliographic record 1 with item 1, barcode `MINIOASIS-TEST-0001`, added on 2026-11-23 at the maintainer's word. No check depends on it.
