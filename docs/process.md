- **Access:** Level 2
- **Last Updated:** 2026-12-08

# Process

How a feature goes from an idea to production. `CLAUDE.md` says who decides; this file says what happens.

## 1. The workflow

| Step | What happens | Who |
| --- | --- | --- |
| 1. Discuss | Settle with tundx what staff do, what they see, what happens when something fails, and what is left out. | Coordinator and tundx |
| 2. Brief | Write the brief and the API contract (section 2). A new `checker` checks it, unless the feature is small. | Coordinator, `checker` |
| 3. Accept | tundx accepts the brief's pull request. | tundx |
| 4. Build | One `coder` for each component, working at the same time from the brief and the contract (section 3). | `coder` |
| 5. Check | One new `checker` checks the whole feature (section 4). | `checker` |
| 6. Finish | Merge, set the status to `built`, and create the `ready/` branch (section 5). | Coordinator |
| 7. Transfer | tundx tries the feature and merges it into production (`docs/transfer.md`). | tundx |

tundx is needed at steps 1, 3, and 7 only. Steps 4 to 6 run without tundx.

New behavior is built only from an accepted brief. A fix that restores described behavior, and a spike, need no brief. A spike is throwaway code or commands against the test Koha (`TS-013`), kept outside the repository, to learn how Koha behaves before a decision is written.

A good idea that is not part of the current feature goes to `docs/ROADMAP.md`.

## 2. The brief

Copy `docs/briefs/TEMPLATE.md` to `docs/briefs/<NNN>-<short-name>.md`: three digits, in order and never reused, and a lowercase kebab-case name.

- **Keep it to about three pages (12 KB).** A longer brief is two features, or holds detail that belongs in the code. Split it, or ask tundx.
- **Write the size at the top:** small, normal, or risky, with one sentence of reason (`CLAUDE.md`, section 2).
- **Settle every one-way decision** (`CLAUDE.md`, section 4). For a decision about Koha, security, or a standard, give the evidence: a result from the test Koha, Koha's source at version 26.11, or the standard. "The contract says so" is not evidence that no better way exists (`EX-001`). Two-way decisions are left to the coder.
- **Leave no question open.** Ask tundx while the brief is written, not during the build.
- **Change the API contract in the same pull request.** `contracts/minioasis.openapi.json` holds every route, request, response field, and status. The brief names the routes and says what each answer means to staff; it does not repeat the fields.

**The brief check.** For a normal or risky feature, one new `checker` checks the brief. It blocks only on a decision that the evidence shows is wrong, a one-way decision left open, or an API that two coders would build differently. Anything else is a note for the coordinator, who decides. One check, then the brief goes to tundx. A small feature goes to tundx without a check.

**Status.** The `Status:` line of the brief is the only record: `draft`, then `approved` when tundx accepts it, `built` when it is checked (set in its last pull request), `transferred` when tundx reports the transfer. A brief that tundx drops is `rejected`, with the reason.

## 3. Build

1. **The brief sets limits, not steps.** Its steps, API, rules, and decisions are limits. How to build inside them is the coder's choice; a different approach from the brief's notes is fine, with the reason in the pull request.
2. **Fix without asking** a bug in the code you touch, a piece of validation or error handling that a stated behavior implies, or a blocker such as a build error. List each in the pull request.
3. **Stop and tell the coordinator** when the work needs a different route, field, error code, or decision; a package, project, or layer that the brief does not list; or a departure from a step or rule of the brief. The coordinator decides whether it is within the brief. If it is not, the coordinator either cuts the piece (section 4) or, for a package, project, or one-way decision, opens a Level 2 pull request for it and builds the rest (`CLAUDE.md`, section 4).
4. **Stay in your component.** A coder changes neither the other component's folder nor the API contract.
5. **Check Koha behavior against the test Koha** wherever the code relies on it (`TS-013`).
6. **Deliver what the brief states, in full.** No "simplified" or "placeholder" version of a stated behavior. Only the coordinator may leave a piece out, as section 4 says.

## 4. Check

After both components are built, the coordinator starts one new `checker` for the whole feature. It reads the brief and the code once, and does three things: it reviews the code, it breaks each numbered rule of the brief to see a test fail, and, when the feature has a frontend, it follows the brief's steps in a real browser against the running backend and the test Koha. Its procedure is in `.claude/agents/checker.md`.

**Blocking findings are real harm only:**

- a step or rule of the brief that is missing or wrong in a way that staff would notice or that changes the result;
- wrong or lost data in Koha, including a write in several steps that can stop half-way in a way the brief did not plan for;
- a security problem: a secret or patron data exposed, or a way around staff sign-in;
- an error or a wrong screen on a reachable path (`CLAUDE.md`, section 2), or exotic input that makes the backend write wrong data to Koha;
- a numbered rule of the brief, or a failure outcome of part 5, that no test catches when it is broken.

Everything else is a note. Notes are written in the pull request and are not fixed in this build, unless the coordinator judges a fix trivial.

**Rounds.** The first check is round one. The coder fixes the blocking findings, and a new `checker` checks only the fixes and what they touch (round two). Something new that it finds in unchanged code blocks only if it is real harm. After round two, the coordinator decides each finding that is still open, without waiting for tundx:

- **fix it** once more. The check that exposed the finding (the test, the broken rule, the browser step, or the test Koha check) must then pass on the final commit, run by a new `checker` limited to that finding;
- **record it as a known limitation** in the pull request and in `docs/ROADMAP.md`. Never for a security problem or for wrong or lost data in Koha;
- **cut that piece** of the feature: remove it from the code, mark it "not built" in the brief, and add it to `docs/ROADMAP.md`. The rest of the feature is then complete and can become `built`.

**Other pull requests.** A fix or refactoring of code is checked by one `checker` session, which reads its diff on the same terms, before it merges. A pull request that changes only documentation needs no check.

**Where a problem started.** For each blocking finding, the checker says whether it started in the brief or in the code. A fix that changes an accepted brief's API, decisions, rules, or packages is Level 2.

## 5. Finish

**Merge.** An agent merges its own Level 1 pull request when:

1. CI's required checks passed on the latest commit;
2. the check found no blocking issue, or the coordinator settled each one as section 4 says;
3. every test Koha check that applies ran and passed. If one could not run, the pull request is Level 2 (`CLAUDE.md`, section 4, item 5: merging without it would relax a check): label it `needs-human`, and say which check and why. If tundx allows the merge, the brief stays `approved` and no `ready/` branch is created until that check has run and passed;
4. the branch holds the latest `master`, merged in, and CI passed on that merge;
5. `docs/STATE.md` and `docs/ROADMAP.md` are updated where their content changed.

Merge with squash, and delete the branch. A production sync merges with a merge commit (`docs/transfer.md`, section 4).

**One feature at a time.** Do not merge a later feature's behavior into `master` until the current feature is `built` and its `ready/` branch exists, so that every transfer holds only complete features.

**`built` and the `ready/` branch.** The coordinator sets `built` only when every check of the feature has passed, the test Koha checks included, with a commit in the feature's last pull request, before it merges. If a test Koha check is still outstanding, `built` is set in a later pull request once it has passed. After that merge, it creates `ready/<NNN>-<short-name>` at the resulting `master` commit. A `ready/` branch is never moved. A fix after that gets its own pull request and check, and a new branch `ready/<NNN>-<short-name>-2`, then `-3`. If a later feature is already on `master`, ask tundx first.

**Transfer.** When tundx reports that the feature is in production, the coordinator writes the report word for word under "Acceptance" in the brief and sets `transferred`. A feature that changes data in Koha needs tundx's manual acceptance; for others tundx may skip it.

## 6. Git

- Start from a fresh `origin/master`, on a clean working tree, with `origin` pointing to `MinioasisAgent/minioasis-agents`. Stop and ask if there is uncommitted work that is not yours.
- Name branches `ai/<category>/<three-digit-id>-<short-name>`:

  | Category | For | ID |
  | --- | --- | --- |
  | `sprint` | Writing a brief, or building or checking its feature | The number of the brief. The short name tells its pull requests apart, for example `ai/sprint/<NNN>-brief` and `ai/sprint/<NNN>-build`. |
  | `bug` | Fixing broken existing behavior | The next number in the `bug` series |
  | `task` | Every other change | The next number in the `task` series |

  Each series continues from the highest number used so far, counting the `ai/*` branches on the remote and the branch names of all pull requests, open or closed. If a name already exists, raise the ID until it is unique. If the agent platform assigns another branch name, use the `ai/` name anyway. This is tundx's permission to push `ai/*` and `ready/*` branches.
- Start each commit message and pull request title with a type:

  | Type | For |
  | --- | --- |
  | `brief` | A brief, at any status, on any branch |
  | `feat` | Code for behavior that an `approved` brief describes. Never for a `draft` brief. |
  | `fix` | Correcting a bug |
  | `test` | Adding or changing tests only |
  | `refactor` | Restructuring code without changing behavior |
  | `docs` | Other documentation, including this rulebook |
  | `chore` | Dependencies, configuration, and tooling |
  | `ci` | The automated checks |
  | `style` | Formatting only |
  | `revert` | Undoing an earlier commit |

  For brief work, add the brief's number: `feat(005): add renewal endpoint`. A pull request is squashed into one commit, so its title takes the type that best describes the whole change.
- Coders that work at the same time each use their own worktree and branch.
- Fill in `.github/pull_request_template.md`. Keep a pull request a draft until it can merge or is ready for tundx. If a session ends with work unfinished, push it and add a short "Hand-off" section.

## 7. Checks

Run the checks for what you changed before you commit. CI runs the backend and frontend checks on every pull request; a check that CI ran need not be repeated in a session.

| Change | Check |
| --- | --- |
| C# code or a project file | `bash scripts/preflight.sh` |
| Code that relies on Koha behavior | The test Koha checks (`TS-013`): start the test Koha's machine, run them, and stop the machine, as `docs/running.md` describes. Only one thread at a time uses the test Koha. CI never runs them. Report "passed", "failed", or "not run" with the reason. |
| A Koha contract or the generator configuration | Regenerate the client (`EX-003`), read the generated diff, then run the C# check |
| Anything under `web/` | In `web/`: `npm ci`, `npm run lint`, `npm run format:check`, `npm run build`, `npm test` |
| `contracts/minioasis.openapi.json` | `npm run generate:api` in `web/`, then commit the contract and `web/src/api/generated/` together |
| Dockerfile or Compose | `docker compose config`, and `docker build` of the changed image's folder, when Docker is available |
| `scripts/test-koha-machine.sh` | `bash scripts/test-koha-machine.test.sh` |
| `docs/best-practices/` | `python3 scripts/check-rule-index.py` |
| Documentation | `git diff --check`, and every path, rule ID, and command you mention exists |

If a check fails before your change, do not widen your task to fix it; nothing merges while a required check fails. If a tool is unavailable, run what can run and report the blocker.

## 8. File headers

Every Markdown document, and every configuration file that allows comments, starts with two lines: **Access** (its level under `CLAUDE.md`, section 4) and **Last Updated** (the date of its last change). Code, contracts, JSON files, and `LICENSE.txt` have none.
