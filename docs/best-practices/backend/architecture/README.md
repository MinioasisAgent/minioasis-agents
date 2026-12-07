- **Access:** Level 2
- **Last Updated:** 2026-12-07

# Architecture and naming

Rules `AR-001` to `AR-012`. The examples use a made-up feature, renewing a loan; they show one shape that satisfies a rule, not a design to copy.

Open only the rule files that your change touches.

| ID | Rule |
| --- | --- |
| [`AR-001`](AR-001.md) | Give each project one responsibility |
| [`AR-002`](AR-002.md) | Point dependencies inward: Api and Koha depend on Application, Application depends on neither |
| [`AR-003`](AR-003.md) | Keep HTTP, provider, and generated types out of Application |
| [`AR-004`](AR-004.md) | Keep endpoints thin |
| [`AR-005`](AR-005.md) | Wire the application together in Api only |
| [`AR-006`](AR-006.md) | Declare external-system interfaces in Application, in Application's own types |
| [`AR-007`](AR-007.md) | Keep generated types and provider exceptions inside the integration project |
| [`AR-008`](AR-008.md) | Organise code by feature first, then by role |
| [`AR-009`](AR-009.md) | Move code to `Shared/` only after real reuse |
| [`AR-010`](AR-010.md) | Put one top-level type in each file, and make namespaces follow folders |
| [`AR-011`](AR-011.md) | Name a type for its concept and its role |
| [`AR-012`](AR-012.md) | Keep request, response, result, and outcome distinct |
