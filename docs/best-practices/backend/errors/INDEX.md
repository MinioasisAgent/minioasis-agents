- **Access:** Level 2
- **Last Updated:** 2026-12-17

# Errors

Rules `ER-001` to `ER-011`. The examples use a made-up feature, renewing a loan; they show one shape that satisfies a rule, not a design to copy.

These rules describe one error contract for the whole API. Every capability follows it, so that clients handle every endpoint's failures the same way. Changing any part of the contract that a client can see is a Level 2 change (see `CLAUDE.md`).

Read the "When to use it" column, and open only the rule files that apply to your change.

| ID | Rule summary | When to use it |
| --- | --- | --- |
| [`ER-001`](ER-001.md) | Let Application define errors and Api present them | When you add an error, or decide where its status code or message is chosen. |
| [`ER-002`](ER-002.md) | Define each error once, in its feature's error-definition group | When you add or change an error code. |
| [`ER-003`](ER-003.md) | Give every outcome the user can act on a stable public code and a helpful message | When an outcome is something staff can act on, such as invalid input, a missing record, or a refusal. |
| [`ER-004`](ER-004.md) | Map each error category to its fixed HTTP status | When you add an error category or wonder which HTTP status an error gets. |
| [`ER-005`](ER-005.md) | Return errors as Problem Details with `code` and `traceId`, and without `type` or `instance` | When you shape an error response body. |
| [`ER-006`](ER-006.md) | Mask every server failure | When an endpoint can answer 500, 502, or 503. |
| [`ER-007`](ER-007.md) | Log the real cause with the same trace identifier | When you log a server failure. |
| [`ER-008`](ER-008.md) | Never put a secret or a token in a log or a response | When you log anything, or return patron data, near a credential, a token, or personal data. |
| [`ER-009`](ER-009.md) | Treat caller cancellation as cancellation, not as a failure | When code receives a `CancellationToken` or catches `OperationCanceledException`. |
| [`ER-010`](ER-010.md) | Translate provider failures once, at the gateway boundary | When an adapter turns a Koha answer or a Koha failure into something Application understands. |
| [`ER-011`](ER-011.md) | Keep client-visible messages in the resource file, and check them with one test | When you add or change text that clients see in an error, or an entry in `errors.en.json`. |