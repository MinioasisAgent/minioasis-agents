- **Access:** Level 1
- **Last Updated:** 2027-01-01

# Running Minioasis

The exact commands to build, test, and run Minioasis on a development machine. This file exists because these commands are not obvious from the code: the Koha client generator needs a variable on every run, the test Koha needs its machine started and its own variables, the tests of the file storage and of the Telegram links need a throwaway storage and a throwaway MariaDB running, and the backend refuses to start without twelve settings. Without one place for them, every session would work them out again. How to deploy on a server is in `docs/deploying.md`.

## Prerequisites

- Linux, Debian or Ubuntu. No other system is supported.
- The .NET 10 SDK, for the backend.
- Node.js 22.22 or later, with its npm, for the frontend.
- Docker, for the throwaway file storage and the throwaway MariaDB that `bash scripts/preflight.sh` and the tests of `Minioasis.Files` and `Minioasis.Telegram` need.
- For the test Koha only: the AWS CLI (`pip install awscli`), Python 3 with the package `cryptography`, and the variables that `TS-013` and "The test Koha" below name. The ordinary tests need no Koha and no credentials (`TS-008`).

## Backend

Run every `dotnet` command from `backend/`.

| To | Run |
| --- | --- |
| Run every check (restore, formatting, tests, publish build) | `bash scripts/preflight.sh`, from the repository root. It starts the throwaway storage and the throwaway MariaDB before the tests and stops them after them. |
| Build | `dotnet build minioasis.slnx` |
| Test | `dotnet test minioasis.slnx`, with the throwaway storage and the throwaway MariaDB running (below) |
| Start the API | `dotnet run --project Minioasis.Api --no-launch-profile` (below) |

Each test run warns that `VSTEST_ARTIFACTS_DIRECTORY` was not found and that `Microsoft.NET.Test.Sdk` may be outdated. The warning is harmless; do not downgrade the package to silence it.

`--no-launch-profile` makes the API listen on `http://localhost:5000`, the address to which `npm run dev` passes `/api/` and which the example under "Calling the API by hand" uses. Without it, `dotnet run` uses the profile for an IDE in `Minioasis.Api/Properties/launchSettings.json`: the API then listens on `https://localhost:64579` and `http://localhost:64580`, runs in the Development environment, and opens a browser.

### Settings

The API refuses to start when a setting is missing or malformed, and names the setting, never its value.

| Setting | Value |
| --- | --- |
| `MINIOASIS_KOHA_BASE_URL` | Koha's address without a path, such as `https://koha.example.org`. `http` only for a loopback host, such as `localhost`, `127.0.0.1`, or `[::1]`. |
| `MINIOASIS_KOHA_CLIENT_ID`, `MINIOASIS_KOHA_CLIENT_SECRET` | The Koha service account's API client. |
| `MINIOASIS_KOHA_LIBRARY_ID` | The Koha library code that new patrons belong to. A wrong value makes every `POST /api/v1/patrons` answer 502. |
| `MINIOASIS_CLOUDFLARE_ACCESS_TEAM_DOMAIN` | The team's `https` address at Cloudflare Access. |
| `MINIOASIS_CLOUDFLARE_ACCESS_AUDIENCE` | The audience tag of the Access application. |
| `MINIOASIS_CLOUDFLARE_ACCESS_EMAILS` | One or more staff email addresses that may use Minioasis, separated by commas, such as `a@example.org,b@example.org`. Never written in the repository. |
| `MINIOASIS_STORAGE_URL` | The address of the file storage's S3 endpoint, such as `http://127.0.0.1:5100/s3`. `http` only for a loopback host, such as `localhost`, `127.0.0.1`, or `[::1]`. |
| `MINIOASIS_STORAGE_ACCESS_KEY_ID`, `MINIOASIS_STORAGE_SECRET_ACCESS_KEY` | The key pair that the storage accepts. |
| `MINIOASIS_TIME_ZONE` | The library's time zone, as an IANA name, such as `Asia/Kuala_Lumpur`. The backend takes today's date in this time zone, for example for a new member's registration date (brief 028). A Windows time zone name is refused. |
| `MINIOASIS_LOST_BOOK_PRICE_MULTIPLE` | What a patron owes for a lost book, as a multiple of the copy's price: a number from 1 to 10 with at most two decimals, such as `2` (brief 039). A late fine of the loan is owed on top of it. Staff cannot change it; the maintainer changes it when deploying. |

The API fetches a Koha token and the Cloudflare signing keys on the first request, and calls the storage only for a cover photo or a portrait, so it starts even when Koha, Cloudflare, or the storage is down.

### The patrons' Telegram bot and its links

A dedicated MariaDB holds the links between Telegram chats and patrons (brief 062). The bot and the staff page "Telegram" both read it. The backend starts the bot (brief 038) only when `MINIOASIS_TELEGRAM_BOT_TOKEN` is set. The page needs only the two settings of the database, so it works while the bot is off.

| Setting | Value |
| --- | --- |
| `MINIOASIS_TELEGRAM_DB_ADDRESS` | The address of the MariaDB, of the form `<host>:<port>`, such as `127.0.0.1:5306`. Required with the token. The database and its user are both named `minioasis_telegram`. |
| `MINIOASIS_TELEGRAM_DB_PASSWORD` | The password of that user. A secret. Required with the token. |
| `MINIOASIS_TELEGRAM_BOT_TOKEN` | Optional. The bot's token from Telegram's BotFather, of the form `<digits>:<text>`. A secret. |
| `MINIOASIS_TELEGRAM_API_URL` | Optional, and read only with the token. The address of a server that answers in Telegram's place, such as `http://127.0.0.1:8081`. Unset, the bot calls Telegram's own server. Only the scheme, the host, and the port are used: the bot calls `<address>/bot<token>/<method>`, and sends `parse_mode` as `Html`. |
| `MINIOASIS_TELEGRAM_REMINDER_DAYS` | Optional, and read only with the token. The daily loan reminder lists the loans that are overdue or due within this many days. A whole number, 0 or more; 3 when unset. |

- **With a token,** the API refuses to start when a setting of the database is missing, or when a setting in the table is malformed. It names the setting, never its value.
- **Without a token,** the API also starts when one of the two settings of the database is missing. The routes of the page then answer 503, and the log names the two settings.

At startup, the backend creates the table `telegram_chat` when the database does not hold it, whether or not the bot runs. When MariaDB does not answer, the backend starts all the same, logs the failure once, and tries again every 5 seconds. The bot starts when MariaDB has answered. When MariaDB stops answering later, the bot tells patrons that the library system is not available, the routes of the page answer 503, and everything else works.

The bot fetches messages by long polling, so it needs no public address. It sends the daily reminders at 21:00 in `MINIOASIS_TIME_ZONE`.

### The throwaway file storage

The tests of `Minioasis.Files` run against a real storage (brief 012, decision 9), and they fail when it is not running; they never skip. `scripts/test-storage.sh` starts one in Docker, with the images of `docker-compose.yml`, the throwaway credentials written in the script, and no stored files, on `http://127.0.0.1:5101/s3`. Port 5101 keeps it apart from a deployment's storage on port 5100.

```bash
scripts/test-storage.sh start   # waits until the storage answers; removes an earlier throwaway storage first
dotnet test minioasis.slnx      # in backend/
scripts/test-storage.sh stop    # removes the containers and everything they stored
```

In the agents' cloud containers, Docker is installed but its daemon does not start by itself. If `docker info` cannot connect, start the daemon once with `sudo dockerd > /tmp/dockerd.log 2>&1 &`.

To run the API by hand against the same storage, set the three storage settings to the script's values:

```bash
export MINIOASIS_STORAGE_URL=http://127.0.0.1:5101/s3
export MINIOASIS_STORAGE_ACCESS_KEY_ID=minioasis-test-storage-key-id
export MINIOASIS_STORAGE_SECRET_ACCESS_KEY=minioasis-test-storage-secret-not-a-real-secret
```

### The throwaway MariaDB

The tests of `Minioasis.Telegram` run against a real MariaDB (brief 062, decision 7), and they fail when it is not running; they never skip. `scripts/test-telegram-db.sh` starts one in Docker, with the image of `docker-compose.yml`, the throwaway password written in the script, and no links, on `127.0.0.1:5307`. Port 5307 keeps it apart from a deployment's database on port 5306.

```bash
scripts/test-telegram-db.sh start   # waits until MariaDB answers; removes an earlier throwaway database first
dotnet test Minioasis.Telegram.Tests   # in backend/
scripts/test-telegram-db.sh stop    # removes the container and every link in it
```

To run the API by hand against the same database, set the two settings to the script's values:

```bash
export MINIOASIS_TELEGRAM_DB_ADDRESS=127.0.0.1:5307
export MINIOASIS_TELEGRAM_DB_PASSWORD=minioasis-test-telegram-db-password
```

### Calling the API by hand

Every request needs the header `X-Requested-With: XMLHttpRequest` (otherwise 403) and a Cloudflare Access token in `Cf-Access-Jwt-Assertion` (otherwise 401). On a development machine, get the token from the helper in `tools/browser-check/`, or sign in to the real Access application in a browser and copy its cookie `CF_Authorization`.

```bash
curl -i -H "Cf-Access-Jwt-Assertion: $TOKEN" -H 'X-Requested-With: XMLHttpRequest' \
  http://localhost:5000/api/v1/items/12
```

The routes, their bodies, and their answers are in `contracts/minioasis.openapi.json`.

## The test Koha

The test Koha (`TS-013`) runs on an EC2 machine that is stopped when nobody tests. Start it before the test Koha checks or a browser check, and stop it when they are done, also when they fail:

```bash
scripts/test-koha-machine.sh start   # waits until the test Koha answers
dotnet test minioasis.slnx --filter "Category=TestKoha"   # in backend/
scripts/test-koha-machine.sh stop
```

The script waits until the test Koha issues a token to the test client, so "ready" means Koha really answered with the right credentials. It refuses to start when a setting is missing, and stops a machine that it started if Koha never becomes ready. Every `start` must be paired with a `stop`. Within one session, starts and stops are counted, so the coder or checker that the coordinator starts may run them too; the machine stops only after the last one. Sessions in different threads share no state: only one thread at a time may use the test Koha, and a session that finds the machine already running leaves it to whoever started it. `bash scripts/test-koha-machine.test.sh` tests the script without credentials, and CI runs it.

The script needs `AWS_ACCESS_KEY_ID`, `AWS_SECRET_ACCESS_KEY`, `MINIOASIS_TEST_KOHA_EC2_ARN` (the machine's ARN, which holds its region and ID), and the five variables of `TS-013`, which tundx sets in the environment's settings. The AWS user may only start and stop the machine.

The checks are in `backend/Minioasis.Koha.Tests/TestKoha/` and `backend/Minioasis.Api.Tests/TestKoha/`, marked `Category=TestKoha`. They skip themselves when one of the five variables of `TS-013` is missing, so CI passes without them; a skipped check is "not run", never a pass. The check of brief 062 also needs the throwaway MariaDB: run `scripts/test-telegram-db.sh start` before the checks. The checks need the test Koha records that `koha-config.md` lists (the patron types `FREE` and `SPIKE`, each with a membership length of 12 months, and the item type `TEST`), and they delete what they create. They create no patron type, because Koha's API cannot delete one, with these exceptions: the check of brief 023 creates the patron type `RESCHECK` when the test Koha lacks it, keeps it for later runs, and sets only its rules (the check of brief 055 uses the same type); and the checks of brief 029, rules 3 and 11, create the monthly patron type `MONTHCHECK` (1 month, fee 10.00) in the same way, because the test Koha has no type of 1 month; and the check of brief 030, rule 1, creates the patron type `DEPCHECK` (fee 0, deposit 50.00) in the same way; and the checks of brief 060 create the patron type `DEPHIGH` (12 months, fee 40.00, deposit 80.00) in the same way. The checks of briefs 030, 037, and 051 save the rules of `DEPCHECK` (book limit 3, fine cap 16.67, `cap_fine_to_replacement_price` 0), and the check of brief 051, rule 2, writes a fine cap for `SPIKE`, whose deposit must be 0, and restores `SPIKE`'s rules afterwards; `SPIKE` then also holds `cap_fine_to_replacement_price` 1. Every check that adds a patron through Minioasis needs the patron attribute types `IDNUMBER` and `TERM_FEE`. The checks of briefs 030 and 060, and every patron who is added with a type that has a deposit, need the debit types `DEPOSIT`, `DEPOSIT_OUT`, `DONATION`, and `DEPOSIT_KEPT` and the credit type `FROM_DEPOSIT`. The checks of brief 061 also need the debit types `PAYMENT_REVERSED` and `WAIVER_REVERSED`, the credit types `OUT_REVERSED`, `DONATION_REVERSED`, and `KEPT_REVERSED`, and the system preference `FinesLog` switched on, because the page "Money" reads Koha's log. They compare the totals of a whole day before and after each step, so nothing else may record money in the test Koha while they run, and they take about 12 minutes. The checks delete their patrons, but Koha keeps the account entries and the log rows of a deleted patron, without a name. So the clean-up first hands back the deposit that a patron still holds; otherwise "Money" would show it for ever. The checks of brief 029 also need the debit type `UPGRADE` and the attribute type `NEXT_TYPE`, the checks of brief 030 the attribute types `IDNUMBER` and `TERMINATED`, and the checks of brief 054 the attribute types `IDNUMBER` and `IC`, because they show that Minioasis neither reads nor matches an old `IC` and keeps it on an edit (`koha-config.md`).

## Koha clients

NSwag 14.7.1 (pinned in `backend/dotnet-tools.json`) generates each client from its focused contract in `contracts/` into `backend/Minioasis.Koha/Generated/<Feature>/` (`EX-002`, `EX-003`). Regenerate only the client whose contract changed, read the generated diff, and commit the contract and the generated files together.

Five focused contracts have no generated client: `checkins`, `checkouts`, `holds`, `libraries`, and `sysprefs`. The hand-written adapters in `backend/Minioasis.Koha/` build the requests for the operations of `checkins`, `checkouts`, and `holds` themselves and cite those three contracts as the source of each path and field (`EX-001`). No code calls the operations of `libraries` or `sysprefs` today. A change to any of these five contracts needs no regeneration.

```bash
dotnet tool restore
dotnet nswag run nswag.json /variables:Contract=oauth,Feature=OAuth,FeatureSingular=OAuth,SerializerOptionsMethod=
dotnet nswag run nswag.json /variables:Contract=items,Feature=Items,FeatureSingular=Item,SerializerOptionsMethod=
dotnet nswag run nswag.json /variables:Contract=patrons,Feature=Patrons,FeatureSingular=Patron,SerializerOptionsMethod=Minioasis.Koha.Patrons.Adapters.KohaPatronSerializerSettings.LeaveOutDefaultValues
dotnet nswag run nswag.json /variables:Contract=patron_categories,Feature=PatronCategories,FeatureSingular=PatronCategory,SerializerOptionsMethod=Minioasis.Koha.Patrons.Adapters.KohaPatronCategorySerializerSettings.ReadUnusableEnrolmentPeriodAsNull
dotnet nswag run nswag.json /variables:Contract=authorised_values,Feature=AuthorisedValues,FeatureSingular=AuthorisedValue,SerializerOptionsMethod=
dotnet nswag run nswag.json /variables:Contract=circulation_rules,Feature=CirculationRules,FeatureSingular=CirculationRule,SerializerOptionsMethod=
dotnet nswag run nswag.json /variables:Contract=item_types,Feature=ItemTypes,FeatureSingular=ItemType,SerializerOptionsMethod=
dotnet nswag run nswag.json /variables:Contract=biblios,Feature=Biblios,FeatureSingular=Biblio,SerializerOptionsMethod=Minioasis.Koha.Titles.Adapters.KohaCopySerializerSettings.LeaveOutDefaultValues
dotnet nswag run nswag.json /variables:Contract=vendors,Feature=Vendors,FeatureSingular=Vendor,SerializerOptionsMethod=Minioasis.Koha.CatalogueLists.Adapters.KohaVendorSerializerSettings.LeaveOutDefaultValues
```

Every command must pass `SerializerOptionsMethod`, even empty; without it the generated code does not compile. `nswag.json` leaves out the headers `x-koha-embed` and `x-koha-override`, because NSwag generates code for them that does not compile.

## Frontend

Run every `npm` command from `web/`. Versions are only in `web/package.json` and `web/package-lock.json` (`FE-001`).

| To | Run |
| --- | --- |
| Install | `npm ci` (use `npm install <package>` only to add or update one) |
| Run every check, as CI does | `npm ci`, `npm run generate:api && git diff --exit-code -- src/api/generated`, `npm run lint`, `npm run format:check`, `npm run build`, `npm test` |
| Develop | `npm run dev`: `http://localhost:5173`, passing `/api/` to the backend on `http://localhost:5000` |
| Build | `npm run build`: static files in `web/dist/`; `npm run preview` serves them on `http://localhost:4173` |
| Regenerate the API types after a contract change | `npm run generate:api`, then commit the contract and `web/src/api/generated/` together |

In development every API call gets 401, because nothing adds a Cloudflare Access token. To use screens that call the API, run the helpers in `tools/browser-check/`.

## Updating dependencies to their latest patches

A patch release changes only the last part of a version number, such as 10.0.15 to 10.0.16. It fixes bugs and security problems and does not change how the package is used, so a patch update that passes every check is Level 1 (`CLAUDE.md`, section 4). A change of the first part is a major upgrade, which is Level 2. Work on a new branch from a fresh `master`.

**Backend.** Run these from `backend/`.

1. Run `dotnet list package --outdated --highest-patch`. It lists, for each project, every package that has a newer patch, with that patch in the column "Latest".
2. In `backend/`, replace each old version with the version in "Latest", in every `.csproj` file that names the package. A find-and-replace across the folder in your editor does this in one step for each package.
3. Run `dotnet list package --vulnerable --include-transitive`. If a project lists a package with a known vulnerability, run `dotnet package update --vulnerable --project <project folder>` for that project. When the vulnerable package is not one that a `.csproj` names, this adds a reference that lifts it to the fixed version; add a comment above it that says why, as `Minioasis.Api/Minioasis.Api.csproj` does.
4. Check the tool in `dotnet-tools.json` by hand: its latest versions are listed on its NuGet page. Change the version only to a later patch.

**Frontend.** Run these from `web/`.

1. Run `npx npm-check-updates --target patch -u`. It writes the latest patch of every package into `package.json` and lists what it changed.
2. Run `npm install`. It updates `package-lock.json`.
3. Run `npm audit`. If it reports a problem, run `npm audit fix`, which updates only the lock file. Never run `npm audit fix --force`, because it can make a major upgrade.

**Docker images.** Only `supabase/storage-api` in `docker-compose.yml` names a full version. Look up its tags on Docker Hub and change `v1.106.<n>` to the highest `v1.106.<n>`. The other images name only a major or minor version, such as `node:22-alpine` or `nginx:1.30-alpine`, so each build already takes their latest patch.

**Check, then open a pull request.** From the repository's root, run `bash scripts/preflight.sh` (Docker must be running, for the throwaway storage and the throwaway MariaDB). From `web/`, run every check in the table under "Frontend". Commit with a title such as `chore: update dependencies to their latest patches`, and open a pull request. CI runs the same checks again.
