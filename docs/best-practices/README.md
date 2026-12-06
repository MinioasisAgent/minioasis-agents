- **Access:** Level 2
- **Last Updated:** 2026-12-05

# Best practices

How code and tests are written in Minioasis. Use this folder like a dictionary: open the file for the topic your change touches, find the entries you need in the table at its top, and read only those. Nobody reads the whole folder.

- **The rules describe good code for this application,** at the effort that `CLAUDE.md`, section 2, sets. They are not a checklist to satisfy at any cost.
- **A broken rule blocks a merge only when it causes real harm** (`docs/process.md`, section 4). Otherwise the checker notes it.
- **If you have a good reason to depart from a rule,** do it and say why in the pull request, unless the rule restates a Level 2 or Level 3 item of `CLAUDE.md`, section 4 (for example `EX-002`, `EX-003`, `TS-013`, `ER-006`, `ER-008`, `FE-001`). Departing from `EX-004` to `EX-013` (authentication to Koha and retries) is Level 2, because it is a security decision.
- **The rules apply to code that a change adds or modifies.** Older code is not brought into line as a side effect.
- **IDs are never changed or reused,** because code and earlier checks cite them. A missing number is a rule that was removed.

To add a rule, propose it in a pull request (Level 2), only for a problem that has really happened.

## Backend (`backend/`)

A path that starts with `Minioasis.` is inside `backend/`.

| File | IDs | Read it when your change touches |
| --- | --- | --- |
| [`backend/architecture.md`](backend/architecture.md) | `AR` | Where code goes, project references, folders, names |
| [`backend/code-design.md`](backend/code-design.md) | `CD` | The shape of a type or method, validation, outcomes |
| [`backend/errors.md`](backend/errors.md) | `ER` | An error, a failure path, an endpoint's response, `Minioasis.Api/Resources/` |
| [`backend/external-systems.md`](backend/external-systems.md) | `EX` | `Minioasis.Koha/`, a Koha contract, the client generator |
| [`backend/testing.md`](backend/testing.md) | `TS` | A backend test, or the test Koha (`TS-013`) |

## Frontend (`web/`)

| File | IDs | Read it when your change touches |
| --- | --- | --- |
| [`frontend/tools.md`](frontend/tools.md) | `FE-001` | A tool or package |
| [`frontend/design.md`](frontend/design.md) | `FE-002`, `FE-005` | What a screen decides, or a call to the API |
| [`frontend/serving.md`](frontend/serving.md) | `FE-003`, `FE-004` | The build, nginx, or how requests reach the backend |
| [`frontend/testing.md`](frontend/testing.md) | `FE-006` | A frontend test |
