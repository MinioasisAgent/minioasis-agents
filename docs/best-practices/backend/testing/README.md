- **Access:** Level 2
- **Last Updated:** 2026-12-07

# Backend tests

Rules `TS-001` to `TS-013`. The examples use a made-up feature, renewing a loan; they show one shape that satisfies a rule, not a design to copy.

A test exists to fail when the behavior it covers breaks. Every rule here serves that purpose.

Open only the rule files that your change touches.

| ID | Rule |
| --- | --- |
| [`TS-001`](TS-001.md) | Write the test first and watch it fail |
| [`TS-002`](TS-002.md) | Test a behavior through the component that owns it |
| [`TS-003`](TS-003.md) | Keep provider knowledge inside the integration project's tests |
| [`TS-004`](TS-004.md) | Use the right test double for each project |
| [`TS-005`](TS-005.md) | Prove the wiring separately from the behavior |
| [`TS-006`](TS-006.md) | Cover what the requirement's words cover |
| [`TS-007`](TS-007.md) | Make a broken behavior fail the test, not hang it |
| [`TS-008`](TS-008.md) | Keep tests free of live systems |
| [`TS-009`](TS-009.md) | Use one shared API test host, and keep its configuration isolated |
| [`TS-010`](TS-010.md) | Assert outcomes, not log wording |
| [`TS-011`](TS-011.md) | Mirror production folders, and put reusable doubles under `TestDoubles` |
| [`TS-012`](TS-012.md) | Add tests for every changed behavior and the failure paths that can happen |
| [`TS-013`](TS-013.md) | Check Koha's behavior against the test Koha |
