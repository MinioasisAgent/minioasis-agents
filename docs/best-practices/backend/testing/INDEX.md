- **Access:** Level 2
- **Last Updated:** 2026-12-07

# Backend tests

Rules `TS-001` to `TS-013`. The examples use a made-up feature, renewing a loan; they show one shape that satisfies a rule, not a design to copy.

A test exists to fail when the behavior it covers breaks. Every rule here serves that purpose.

Read the "When to use it" column, and open only the rule files that apply to your change.

| ID | Rule summary | When to use it |
| --- | --- | --- |
| [`TS-001`](TS-001.md) | Write the test first and watch it fail | When you start on a behavior that needs a test. |
| [`TS-002`](TS-002.md) | Test a behavior through the component that owns it | When you decide which test file a backend test goes in. |
| [`TS-003`](TS-003.md) | Keep provider knowledge inside the integration project's tests | When a test outside `Minioasis.Koha.Tests` mentions a Koha path, payload, or token. |
| [`TS-004`](TS-004.md) | Use the right test double for each project | When you choose a fake, a stub, or a test host for a backend test. |
| [`TS-005`](TS-005.md) | Prove the wiring separately from the behavior | When you add a registration, a handler, or a feature's endpoint. |
| [`TS-006`](TS-006.md) | Cover what the requirement's words cover | When a requirement says "any", "every", "all", or "never", or names several kinds of input. |
| [`TS-007`](TS-007.md) | Make a broken behavior fail the test, not hang it | When a test waits for a task, a signal, or a cancellation. |
| [`TS-008`](TS-008.md) | Keep tests free of live systems | When a test might reach a network, a server, or real credentials. |
| [`TS-009`](TS-009.md) | Use one shared API test host, and keep its configuration isolated | When you write an Api test that starts the application. |
| [`TS-010`](TS-010.md) | Assert outcomes, not log wording | When you are tempted to assert the text of a log message. |
| [`TS-011`](TS-011.md) | Mirror production folders, and put reusable doubles under `TestDoubles` | When you create a test file or a test double. |
| [`TS-012`](TS-012.md) | Add tests for every changed behavior and the failure paths that can happen | When you change backend behavior and decide which tests it needs. |
| [`TS-013`](TS-013.md) | Check Koha's behavior against the test Koha | When code or a brief relies on how Koha behaves. |