- **Access:** Level 2
- **Last Updated:** 2026-12-17

# Architecture and naming

Rules `AR-001` to `AR-012`. The examples use a made-up feature, renewing a loan; they show one shape that satisfies a rule, not a design to copy.

Read the "When to use it" column, and open only the rule files that apply to your change.

| ID | Rule summary | When to use it |
| --- | --- | --- |
| [`AR-001`](AR-001.md) | Give each project one responsibility | When you decide which backend project a new class, file, or piece of logic belongs in. |
| [`AR-002`](AR-002.md) | Point dependencies inward: Api, Koha, Files, and Telegram depend on Application, Application depends on none of them | When you add or change a project reference or a `using` that crosses Application, Api, Koha, Files, and Telegram. |
| [`AR-003`](AR-003.md) | Keep HTTP, provider, and generated types out of Application | When you write a use case, request, response, or interface in `Minioasis.Application`. |
| [`AR-004`](AR-004.md) | Keep endpoints thin | When you add or change an endpoint in `Minioasis.Api`. |
| [`AR-005`](AR-005.md) | Wire the application together in Api only | When you register a service, or a class needs a dependency it does not have yet. |
| [`AR-006`](AR-006.md) | Declare external-system interfaces in Application, in Application's own types | When Application needs something from Koha or another external system. |
| [`AR-007`](AR-007.md) | Keep generated types and provider exceptions inside the integration project | When you write an adapter in `Minioasis.Koha` or `Minioasis.Files` that uses generated or provider types or catches a provider exception. |
| [`AR-008`](AR-008.md) | Organise code by feature first, then by role | When you create a file or a folder in the backend. |
| [`AR-009`](AR-009.md) | Move code to `Shared/` only after real reuse | When you are about to put code in a `Shared/` folder. |
| [`AR-010`](AR-010.md) | Put one top-level type in each file, and make namespaces follow folders | When you create a backend file or type, or move one. |
| [`AR-011`](AR-011.md) | Name a type for its concept and its role | When you name a new backend type. |
| [`AR-012`](AR-012.md) | Keep request, response, result, and outcome distinct | When you design what a use case takes in, returns, or can end with. |