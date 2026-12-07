- **Access:** Level 2
- **Last Updated:** 2026-12-07

# Master index of the coding rules

This is the one entry point to the coding rules. It says how to read them and lists every topic index. Use the rules like a dictionary: look up what your change needs, and never read a whole folder.

## How to read the rules

1. **Before you write or check code, a test, or a contract, start here.** The lookup is never skipped (`CLAUDE.md`, section 6).
2. **Pick the topics your change touches** from the tables below. A change usually touches two or three.
3. **Open each of those topics' `INDEX.md`.** Every row gives a rule's ID, its summary, and when to use it.
4. **Open only the rule files whose "When to use it" matches your change,** such as `backend/testing/TS-013.md`. Each file starts with the same two fields, then explains the rule with an example.
5. **Name the rule IDs you used in your report.**

How to apply what you read:

- **The rules describe good code for this application,** at the effort that `CLAUDE.md`, section 2, sets. They are not a checklist to satisfy at any cost.
- **A broken rule blocks a merge only when it causes real harm** (`docs/process.md`, section 4). Otherwise the checker notes it.
- **If you have a good reason to depart from a rule,** do it and say why in the pull request, unless the rule restates a Level 2 or Level 3 item of `CLAUDE.md`, section 4 (for example `EX-002`, `EX-003`, `TS-013`, `ER-006`, `ER-008`, `FE-001`). Departing from `EX-004` to `EX-013` (authentication to Koha and retries) is Level 2, because it is a security decision.
- **The rules apply to code that a change adds or modifies.** Older code is not brought into line as a side effect.

## Backend (`backend/`)

A path that starts with `Minioasis.` is inside `backend/`.

| Topic index | IDs | Open it when your change touches |
| --- | --- | --- |
| [`backend/architecture/INDEX.md`](backend/architecture/INDEX.md) | `AR` | Where code goes, project references, folders, names |
| [`backend/code-design/INDEX.md`](backend/code-design/INDEX.md) | `CD` | The shape of a type or method, validation, outcomes |
| [`backend/errors/INDEX.md`](backend/errors/INDEX.md) | `ER` | An error, a failure path, an endpoint's response, `Minioasis.Api/Resources/` |
| [`backend/external-systems/INDEX.md`](backend/external-systems/INDEX.md) | `EX` | `Minioasis.Koha/`, a Koha contract, the client generator |
| [`backend/testing/INDEX.md`](backend/testing/INDEX.md) | `TS` | A backend test, or the test Koha |

## Frontend (`web/`)

| Topic index | IDs | Open it when your change touches |
| --- | --- | --- |
| [`frontend/INDEX.md`](frontend/INDEX.md) | `FE` | Anything under `web/` |

## Adding or changing a rule

Propose it in a pull request (Level 2), only for a problem that has really happened. A rule file is named by its ID, such as `TS-014.md`. Its title is the ID alone, followed by the fields `Rule summary` and `When to use it`. Its row in the topic's `INDEX.md` carries exactly the same two texts, in the same commit. IDs are never changed or reused, because code and earlier checks cite them; a missing number is a rule that was removed. A new topic gets its own folder with an `INDEX.md` and a row in this file.

CI runs `python3 scripts/check-rule-index.py`, which fails when this file, a topic index, and the rule files disagree.
