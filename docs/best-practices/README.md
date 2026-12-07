- **Access:** Level 2
- **Last Updated:** 2026-12-07

# Best practices

How code and tests are written in Minioasis. Use this folder like a dictionary: every rule is its own file, named by its ID. Open the index of the topic your change touches, then open only the rule files you need. Nobody reads a whole folder.

- **The rules describe good code for this application,** at the effort that `CLAUDE.md`, section 2, sets. They are not a checklist to satisfy at any cost.
- **A broken rule blocks a merge only when it causes real harm** (`docs/process.md`, section 4). Otherwise the checker notes it.
- **If you have a good reason to depart from a rule,** do it and say why in the pull request, unless the rule restates a Level 2 or Level 3 item of `CLAUDE.md`, section 4 (for example `EX-002`, `EX-003`, `TS-013`, `ER-006`, `ER-008`, `FE-001`). Departing from `EX-004` to `EX-013` (authentication to Koha and retries) is Level 2, because it is a security decision.
- **The rules apply to code that a change adds or modifies.** Older code is not brought into line as a side effect.
- **IDs are never changed or reused,** because code and earlier checks cite them. A missing number is a rule that was removed.

To add a rule, propose it in a pull request (Level 2), only for a problem that has really happened. A rule file is named by its ID and its title is `# <ID> <summary>`. Add or change its row in the folder's `README.md` in the same commit, with exactly the same summary: CI runs `python3 scripts/check-rule-index.py`, which fails when an index and its rule files disagree.

## Backend (`backend/`)

A path that starts with `Minioasis.` is inside `backend/`. Each folder has a `README.md` with one line per rule; open it, pick the rules your change touches, and open only those files, such as `backend/testing/TS-013.md`.

| Folder | IDs | Open it when your change touches |
| --- | --- | --- |
| [`backend/architecture/`](backend/architecture/README.md) | `AR` | Where code goes, project references, folders, names |
| [`backend/code-design/`](backend/code-design/README.md) | `CD` | The shape of a type or method, validation, outcomes |
| [`backend/errors/`](backend/errors/README.md) | `ER` | An error, a failure path, an endpoint's response, `Minioasis.Api/Resources/` |
| [`backend/external-systems/`](backend/external-systems/README.md) | `EX` | `Minioasis.Koha/`, a Koha contract, the client generator |
| [`backend/testing/`](backend/testing/README.md) | `TS` | A backend test, or the test Koha (`TS-013`) |

## Frontend (`web/`)

| Folder | IDs | Open it when your change touches |
| --- | --- | --- |
| [`frontend/`](frontend/README.md) | `FE` | Anything under `web/`: tools and packages (`FE-001`), what a screen decides (`FE-002`), serving (`FE-003`, `FE-004`), API types (`FE-005`), tests (`FE-006`) |
