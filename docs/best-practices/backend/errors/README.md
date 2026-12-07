- **Access:** Level 2
- **Last Updated:** 2026-12-07

# Errors

Rules `ER-001` to `ER-011`. The examples use a made-up feature, renewing a loan; they show one shape that satisfies a rule, not a design to copy.

These rules describe one error contract for the whole API. Every capability follows it, so that clients handle every endpoint's failures the same way. Changing any part of the contract that a client can see is a Level 2 change (see `CLAUDE.md`).

Open only the rule files that your change touches.

| ID | Rule |
| --- | --- |
| [`ER-001`](ER-001.md) | Let Application define errors and Api present them |
| [`ER-002`](ER-002.md) | Define each error once, in its feature's error-definition group |
| [`ER-003`](ER-003.md) | Give every outcome the user can act on a stable public code and a helpful message |
| [`ER-004`](ER-004.md) | Map each error category to its fixed HTTP status |
| [`ER-005`](ER-005.md) | Return errors as Problem Details with `code` and `traceId`, and without `type` or `instance` |
| [`ER-006`](ER-006.md) | Mask every server failure |
| [`ER-007`](ER-007.md) | Log the real cause with the same trace identifier |
| [`ER-008`](ER-008.md) | Never put a secret or a token in a log or a response |
| [`ER-009`](ER-009.md) | Treat caller cancellation as cancellation, not as a failure |
| [`ER-010`](ER-010.md) | Translate provider failures once, at the gateway boundary |
| [`ER-011`](ER-011.md) | Keep client-visible messages in the resource file, and check them at startup |
