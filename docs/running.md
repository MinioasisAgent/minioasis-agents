- **Access:** Level 1
- **Last Updated:** 2026-12-05

# Running Minioasis

How to build, test, and run the application on a development machine. Keep this file current when a step changes. How to deploy it on a server is in `docs/deploying.md`. The backend is in `backend/` and the frontend in `web/`.

## Prerequisites

- The .NET 10 SDK, for the backend.
- Node.js 22.22 or later, with the npm that comes with it, for the frontend. CI uses Node.js 22.
- No Koha server and no credentials. The ordinary tests never need either (`TS-008`).
- For the test Koha checks only (`TS-013`): the five `MINIOASIS_TEST_KOHA_*` variables, which the maintainer sets in the environment's settings. See "Run the test Koha checks" below.

## Run every check

```bash
bash scripts/preflight.sh
```

On Windows, run `pwsh scripts/preflight.ps1`. The script restores, checks formatting, runs the tests, and builds the API for publishing, as `docs/process.md`, section 7, describes. It checks the backend only. The frontend's checks are in "The frontend" below.

## Build and test

The backend is in `backend/`. Run every `dotnet` command in this file from that folder.

```bash
dotnet build minioasis.slnx
dotnet test minioasis.slnx
```

The test projects use xUnit v3 through the VSTest runner, which is what `dotnet test minioasis.slnx` starts. They reference `xunit.v3.mtp-off`, the variant of xUnit v3 without Microsoft.Testing.Platform, because the .NET 10 SDK refuses to run a Microsoft.Testing.Platform project through VSTest. A test file needs `using Xunit;`.

Each test run prints a warning that `VSTEST_ARTIFACTS_DIRECTORY` was not found and that `Microsoft.NET.Test.Sdk` may be outdated. The package is the latest version; the warning comes from the SDK's bundled test platform and is harmless. Do not downgrade to silence it.

## Run the API

The API needs the three Koha settings of brief 001, part 3, the Koha setting `MINIOASIS_KOHA_LIBRARY_ID` of brief 003, part 3, and the three Cloudflare Access settings of brief 002, part 3. It refuses to start when one is missing, blank, or malformed, and the message names the setting and never its value.

```bash
export MINIOASIS_KOHA_BASE_URL='https://koha.example.org'
export MINIOASIS_KOHA_CLIENT_ID='…'
export MINIOASIS_KOHA_CLIENT_SECRET='…'
export MINIOASIS_KOHA_LIBRARY_ID='…'
export MINIOASIS_CLOUDFLARE_ACCESS_TEAM_DOMAIN='https://<team>.cloudflareaccess.com'
export MINIOASIS_CLOUDFLARE_ACCESS_AUDIENCE='…'
export MINIOASIS_CLOUDFLARE_ACCESS_EMAIL='…'
dotnet run --project Minioasis.Api
```

The Koha base URL has no path; Minioasis adds `/api/v1`. `http` is accepted only for `localhost`, `127.0.0.1`, and `[::1]`. The first token is requested on the first request, so the API starts even when Koha is down. The application sends no Cloudflare Access headers, so it cannot reach the test Koha through the test Koha's public address, which Cloudflare Access protects. A deployment on the test Koha's own server is designed to reach Koha directly at `127.0.0.1`; nobody has run it there yet (`docs/deploying.md`).

| Setting | Value |
| --- | --- |
| `MINIOASIS_KOHA_LIBRARY_ID` | The code of the library in Koha that every new member belongs to, and in which the payment of the enrolment fee is recorded: 1 to 10 characters, as Koha's library codes are. |
| `MINIOASIS_CLOUDFLARE_ACCESS_TEAM_DOMAIN` | The team's address at Cloudflare Access: an absolute `https` URL without a user name, password, path, query, or fragment. A trailing `/` and a port are accepted. `http` is never accepted. |
| `MINIOASIS_CLOUDFLARE_ACCESS_AUDIENCE` | The audience tag that Cloudflare shows on the page of the Access application. |
| `MINIOASIS_CLOUDFLARE_ACCESS_EMAIL` | The one email address that may use Minioasis. Set it only where the application runs; it is never written in the repository. |

Minioasis cannot check at startup that `MINIOASIS_KOHA_LIBRARY_ID` names a library that Koha has. A wrong value shows itself at the first add: every `POST /api/v1/members` answers 502, and its warning in the log, `Koha addPatron failed in members.add`, holds Koha's status 400 and no `error_code`, because Koha answers an unknown library without one.

The signing keys are fetched from `<team domain>/cdn-cgi/access/certs` on the first request, not at startup, so the API starts even when Cloudflare cannot be reached. Until the keys can be fetched, every request is answered 503.

## Call the API by hand

Every request, on every path, needs two headers. Without them the API answers before routing, so even an unknown path gets 401 or 403, not 404.

| Header | Value | Without it |
| --- | --- | --- |
| `Cf-Access-Jwt-Assertion` | A token that Cloudflare Access issued for the application of `MINIOASIS_CLOUDFLARE_ACCESS_AUDIENCE` to the email of `MINIOASIS_CLOUDFLARE_ACCESS_EMAIL` | 401 `unauthenticated` |
| `X-Requested-With` | `XMLHttpRequest`, exactly | 403 `request_refused` |

A token for another email, or one without an email, such as a service token's, gets 403 `access_denied`.

The application has no development mode, and the stand-in for Cloudflare Access that the checker uses in the browser is not in the repository (`docs/process.md`, section 4). So a token comes only from the real Cloudflare setup: sign in to the Access application in a browser, and copy the value of its cookie `CF_Authorization`, which holds the application token, from the browser's developer tools. The token expires; after that, sign in again and copy the new value.

```bash
export TOKEN='…'
curl -i -H "Cf-Access-Jwt-Assertion: $TOKEN" -H 'X-Requested-With: XMLHttpRequest' \
  http://localhost:5000/api/v1/items/12
```

The port is the one that `dotnet run` prints. The API has these routes:

| Method | Route | Brief |
| --- | --- | --- |
| GET | `/api/v1/items/{id}` | 001 |
| POST | `/api/v1/members` | 003 |
| GET | `/api/v1/members/{id}` | 003 |
| GET | `/api/v1/member-types` | 003, changed by 004 |
| POST | `/api/v1/member-types` | 004 |
| PUT | `/api/v1/member-types/{id}/limits` | 004 |
| GET | `/api/v1/member-groups` | 003 |

`POST /api/v1/members`, `POST /api/v1/member-types`, and `PUT /api/v1/member-types/{id}/limits` need the header `Content-Type: application/json` and a JSON object as their body, as `contracts/minioasis.openapi.json` describes.

## Run the test Koha checks

The test Koha checks (`TS-013`) are in `backend/Minioasis.Koha.Tests/TestKoha/`, for briefs 001, 003, and 004, and in `backend/Minioasis.Api.Tests/TestKoha/`, for brief 002. Each carries the xUnit trait `Category=TestKoha`. Run them alone with:

```bash
dotnet test minioasis.slnx --filter "Category=TestKoha"
```

They read the five `MINIOASIS_TEST_KOHA_*` variables. `MINIOASIS_TEST_KOHA_BASE_URL` has the format of `MINIOASIS_KOHA_BASE_URL`, with `https://`. When any of the five is missing or blank, each check reports itself as skipped, so `scripts/preflight.sh` and CI pass without them. When all five are set, `dotnet test minioasis.slnx` and `scripts/preflight.sh` run them too. A skipped check is "test Koha: not run", never a pass.

The checks add the two Cloudflare Access headers through a test-only handler. The checks for behaviors 1 and 5 create a bibliographic record with one item, and delete both. The barcode starts with `MO` and is unique per run.

The checks of brief 003 add members through the application's use cases, and delete every patron that they create. Each last name starts with `MO` and is unique per run. Before a patron is deleted, the check records a payment of what the patron still owes, because Koha refuses to delete a patron who owes money. The checks of behaviors 1, 9, 10, 13, 14, 21, and 25 need what `koha-config.md`, section 2, lists: a member type with the enrolment fee 0, a member type with a fee of more than 0, at least one value in `Bsort1`, and the service account's category of the type Staff, besides the patron attribute type `IC` and the preferences. Each check demands only what it uses, takes the member types and the group from Koha's own lists, and fails with a message that names what the test Koha does not hold. The clean-up tries to delete every patron that the check created, and then reports each one that it could not delete.

The check of brief 004, for behaviors 1 and 12, changes the limits of the category `SPIKE` and lists the member types through the application's use cases, then sets the rules of `SPIKE` back to the values that `koha-config.md`, section 3, records, also when it fails. It creates no category, because Koha's REST API cannot delete one, and it changes no other category. It sends its requests one after another and never removes a rule (brief 004, part 6). It needs `SPIKE` as `koha-config.md`, section 3, describes it.

The check for behavior 16 of brief 002 asks the test Koha's address with the Cloudflare Access service token, and takes the application token that Cloudflare returns in the cookie `CF_Authorization`. It reads the team domain and the audience from that token, starts the API with them, and lets the API fetch the real signing keys from the team's `/cdn-cgi/access/certs`. It needs the session's network to reach the team's address at Cloudflare. It prints no value that it reads.

## Generate a Koha client

The clients are generated by NSwag 14.7.1, pinned in `backend/dotnet-tools.json`, from the focused contracts in `contracts/` (`EX-002`, `EX-003`). `backend/nswag.json` takes four variables. Regenerate only the client whose contract or configuration changed, inspect the generated diff, and commit the contract, the configuration, and the generated files together.

```bash
dotnet tool restore
dotnet nswag run nswag.json /variables:Contract=oauth,Feature=OAuth,FeatureSingular=OAuth,SerializerOptionsMethod=
dotnet nswag run nswag.json /variables:Contract=items,Feature=Items,FeatureSingular=Item,SerializerOptionsMethod=
dotnet nswag run nswag.json /variables:Contract=patrons,Feature=Patrons,FeatureSingular=Patron,SerializerOptionsMethod=Minioasis.Koha.Members.Adapters.KohaPatronSerializerSettings.LeaveOutDefaultValues
dotnet nswag run nswag.json /variables:Contract=patron_categories,Feature=PatronCategories,FeatureSingular=PatronCategory,SerializerOptionsMethod=Minioasis.Koha.Members.Adapters.KohaPatronCategorySerializerSettings.ReadUnusableEnrolmentPeriodAsNull
dotnet nswag run nswag.json /variables:Contract=authorised_values,Feature=AuthorisedValues,FeatureSingular=AuthorisedValue,SerializerOptionsMethod=
dotnet nswag run nswag.json /variables:Contract=circulation_rules,Feature=CirculationRules,FeatureSingular=CirculationRule,SerializerOptionsMethod=
```

| Contract | Output |
| --- | --- |
| `contracts/oauth.openapi.json` | `backend/Minioasis.Koha/Generated/OAuth/` |
| `contracts/items.openapi.json` | `backend/Minioasis.Koha/Generated/Items/` |
| `contracts/patrons.openapi.json` | `backend/Minioasis.Koha/Generated/Patrons/` |
| `contracts/patron_categories.openapi.json` | `backend/Minioasis.Koha/Generated/PatronCategories/` |
| `contracts/authorised_values.openapi.json` | `backend/Minioasis.Koha/Generated/AuthorisedValues/` |
| `contracts/circulation_rules.openapi.json` | `backend/Minioasis.Koha/Generated/CirculationRules/` |

`nswag.json` excludes two header parameters, because NSwag 14.7.1 generates code for each that does not compile: `x-koha-embed` and `x-koha-override`. Minioasis never sends `x-koha-override` (brief 003, part 4). It sends `x-koha-embed` only with `getPatron`, and adds it in the adapter, `KohaGetMemberAdapter`, which builds that one request itself (brief 003, part 7).

The variable `SerializerOptionsMethod` fills NSwag's setting `jsonSerializerSettingsTransformationMethod`: the generated client passes its serializer settings through the static method that the variable names. Two clients use it. The patrons client uses `Minioasis.Koha.Members.Adapters.KohaPatronSerializerSettings.LeaveOutDefaultValues`, which leaves out every property that holds its default value, so that the create and the payment send only the fields that the adapter sets (brief 003, part 7). The patron categories client uses `Minioasis.Koha.Members.Adapters.KohaPatronCategorySerializerSettings.ReadUnusableEnrolmentPeriodAsNull`, which reads an `enrolment_period` that is not a JSON number as `null`, so that such a category has no membership length and the list is still returned (brief 004, part 3). Both methods are handwritten code in `backend/Minioasis.Koha/Members/Adapters/`, so `Generated/` holds only generated code (`EX-003`). Every other command passes the variable empty, which generates the same code as without the setting. Every command must pass the variable: without it, NSwag writes the text `$(SerializerOptionsMethod)` into the generated code, and the build fails.

## The frontend

The frontend is in `web/`. Run every `npm` command in this section from that folder. The packages and their versions are in `web/package.json` and `web/package-lock.json` only (`FE-001`).

### Install

```bash
npm ci
```

`npm ci` installs exactly what the lock file holds. Use `npm install <package>` only to add or update a package, and commit `package.json` and `package-lock.json` together.

### Run every check

```bash
npm ci
npm run generate:api && git diff --exit-code -- src/api/generated
npm run lint
npm run format:check
npm run build
npm test
```

These are the checks of CI's `frontend` job, in the same order. `npm run build` runs the TypeScript compiler's check (`tsc -b`) first and stops on a type error, and only then builds with Vite. `npm run typecheck` runs the type check alone. `npm run format` rewrites the files that `npm run format:check` reports.

### Run in development

```bash
npm run dev
```

Vite's development server prints its address, by default `http://localhost:5173`. It passes every request under `/api/` to the backend at `http://localhost:5000`, the address that `dotnet run` uses without settings; the address is in `web/vite.config.ts`. The frontend calls only relative paths under `/api/` and sends no token (`FE-004`).

Since brief 002, the backend refuses every request without a Cloudflare Access token, and nothing in development adds one. So in development every API call gets 401: the frontend reloads the page one time, and then shows the backend's "Sign-in required". The shell itself makes no API call, so it shows no notice until a screen calls the API.

### Test

```bash
npm test
```

Vitest runs the files `src/**/*.test.ts` once. `npx vitest` runs them again on every change. Only the logic that the frontend owns has a test (`FE-006`).

### Build

```bash
npm run build
```

The output is the static files in `web/dist/` (`FE-003`). `npm run preview` serves them on `http://localhost:4173`, and passes `/api/` to the backend like the development server. In production nginx serves them with the configuration `web/nginx/minioasis.conf` (`FE-004`), in the image that `web/Dockerfile` builds. How the backend and the frontend are deployed is in `docs/deploying.md`.

### Regenerate the API types

The types of the API are generated from the contract `contracts/minioasis.openapi.json` by openapi-typescript into `web/src/api/generated/schema.ts` (`FE-005`). The file is generated code: never edit it by hand. Regenerate it whenever the contract changes, and commit the contract and the generated file together.

```bash
npm run generate:api
```

CI regenerates the file and fails when it differs from the committed one.
