- **Access:** Level 2
- **Last Updated:** 2026-12-05

# Best practices

How code and tests are written in Minioasis. Use this folder like a dictionary: find the entries that your change touches in the index below, and read only those sections of their files (`AR` is `architecture.md`, `CD` is `code-design.md`, `ER` is `errors.md`, `EX` is `external-systems.md`, `TS` is `testing.md`, `FE` is `frontend.md`). Nobody reads the whole folder.

- **The rules describe good code for this application,** at the effort that `CLAUDE.md`, section 2, sets. They are not a checklist to satisfy at any cost.
- **A broken rule blocks a merge only when it causes real harm** (`docs/process.md`, section 4). Otherwise the checker notes it.
- **If you have a good reason to depart from a rule,** do it and say why in the pull request, unless the rule restates a Level 2 or Level 3 item of `CLAUDE.md`, section 4 (for example `EX-002`, `EX-003`, `TS-013`, `ER-006`, `ER-008`, `FE-001`). Departing from `EX-004` to `EX-013` (authentication to Koha and retries) is Level 2, because it is a security decision.
- **The rules apply to code that a change adds or modifies.** Older code is not brought into line as a side effect.
- **A path that starts with `Minioasis.`** is inside `backend/`.
- **IDs are never changed or reused,** because code and earlier reviews cite them. A missing number is a rule that was removed.

To add a rule, propose it in a pull request (Level 2), only for a problem that has really happened.

## Which entries to look up

| Your change touches | Look in |
| --- | --- |
| Where code goes, project references, folders, names | `AR` |
| The shape of a type or method, validation, outcomes | `CD` |
| An error, a failure path, an endpoint's response, `Minioasis.Api/Resources/` | `ER` |
| `Minioasis.Koha/`, a Koha contract, the client generator, the test Koha | `EX`, and `TS-013` |
| A test | `TS` |
| Anything under `web/` | `FE` only |

## Index

| ID | Rule |
| --- | --- |
| `AR-001` | Give each project one responsibility |
| `AR-002` | Point dependencies inward: Api and Koha depend on Application, Application depends on neither |
| `AR-003` | Keep HTTP, provider, and generated types out of Application |
| `AR-004` | Keep endpoints thin |
| `AR-005` | Wire the application together in Api only |
| `AR-006` | Declare external-system interfaces in Application, in Application's own types |
| `AR-007` | Keep generated types and provider exceptions inside the integration project |
| `AR-008` | Organise code by feature first, then by role |
| `AR-009` | Move code to `Shared/` only after real reuse |
| `AR-010` | Put one top-level type in each file, and make namespaces follow folders |
| `AR-011` | Name a type for its concept and its role |
| `AR-012` | Keep request, response, result, and outcome distinct |
| `CD-001` | Give each type and each method one responsibility |
| `CD-002` | Validate caller input in Application, not in a gateway |
| `CD-003` | Make identifiers and value objects validate when they are created |
| `CD-004` | Return expected outcomes; throw only for the unexpected and for cancellation |
| `CD-005` | Do not steer a neighbouring component with a private exception |
| `CD-006` | Give each cross-cutting behavior one implementation and one registration |
| `CD-007` | Remove code that cannot be reached |
| `CD-008` | Add an abstraction only when a second real use needs it |
| `ER-001` | Let Application define errors and Api present them |
| `ER-002` | Define each error once, in its feature's error-definition group |
| `ER-003` | Give every outcome the user can act on a stable public code and a helpful message |
| `ER-004` | Map each error category to its fixed HTTP status |
| `ER-005` | Return errors as Problem Details with `code` and `traceId`, and without `type` or `instance` |
| `ER-006` | Mask every server failure |
| `ER-007` | Log the real cause with the same trace identifier |
| `ER-008` | Never put a secret or a token in a log or a response |
| `ER-009` | Treat caller cancellation as cancellation, not as a failure |
| `ER-010` | Translate provider failures once, at the gateway boundary |
| `ER-011` | Keep client-visible messages in the resource file, and check them at startup |
| `EX-001` | Base every provider operation on the checked-in contract |
| `EX-002` | Never edit the official contract; derive a focused one |
| `EX-003` | Never edit generated code by hand; regenerate it |
| `EX-004` | Implement authentication once, in the integration project |
| `EX-005` | Use a least-privilege service identity, and keep credentials out of source |
| `EX-006` | Authenticate to Koha with OAuth 2 client credentials |
| `EX-007` | Use separate HTTP clients for getting a token and for protected calls |
| `EX-008` | Validate every token, cache it until shortly before it expires, and share one refresh |
| `EX-009` | After a 401 on a GET, get a new token and retry exactly once |
| `EX-010` | Never replay a state-changing request automatically, and limit every retry |
| `EX-011` | Put one deadline on all external work |
| `EX-012` | Pass cancellation through every layer |
| `EX-013` | Report a failure to get a token as an authentication failure |
| `TS-001` | Write the test first and watch it fail |
| `TS-002` | Test a behavior through the component that owns it |
| `TS-003` | Keep provider knowledge inside the integration project's tests |
| `TS-004` | Use the right test double for each project |
| `TS-005` | Prove the wiring separately from the behavior |
| `TS-006` | Cover what the requirement's words cover |
| `TS-007` | Make a broken behavior fail the test, not hang it |
| `TS-008` | Keep tests free of live systems |
| `TS-009` | Use one shared API test host, and keep its configuration isolated |
| `TS-010` | Assert outcomes, not log wording |
| `TS-011` | Mirror production folders, and put reusable doubles under `TestDoubles` |
| `TS-012` | Add tests for every changed behavior and the failure paths that can happen |
| `TS-013` | Check Koha's behavior against the test Koha |
| `FE-001` | Build the frontend only with the approved tools |
| `FE-002` | Keep the frontend thin: it shows, collects, and calls |
| `FE-003` | Ship static files only |
| `FE-004` | Serve the frontend and the API through nginx on one address |
| `FE-005` | Take the API's types from the contract |
| `FE-006` | Test only the logic that the frontend owns |
