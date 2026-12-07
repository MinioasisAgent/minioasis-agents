- **Access:** Level 2
- **Last Updated:** 2026-12-07

# Code design

Rules `CD-001` to `CD-008`. The examples use a made-up feature, renewing a loan; they show one shape that satisfies a rule, not a design to copy.

The architecture rules say where code lives. These rules say how a type or a method is shaped. The aim: a reader can say in one sentence what a component is for, and can find every rule in exactly one place.

Braces and layout are not rules here: `.editorconfig` sets them, and `dotnet format` in `scripts/preflight.sh` enforces them.

Read the "When to use it" column, and open only the rule files that apply to your change.

| ID | Rule summary | When to use it |
| --- | --- | --- |
| [`CD-001`](CD-001.md) | Give each type and each method one responsibility | When a method or type you write does more than one job, or its description needs the word "and". |
| [`CD-002`](CD-002.md) | Validate caller input in Application, not in a gateway | When you decide where a caller's input is checked. |
| [`CD-003`](CD-003.md) | Make identifiers and value objects validate when they are created | When you add an identifier or a value object. |
| [`CD-004`](CD-004.md) | Return expected outcomes; throw only for the unexpected and for cancellation | When you decide whether a case is returned as an outcome or thrown as an exception. |
| [`CD-005`](CD-005.md) | Do not steer a neighbouring component with a private exception | When you are about to throw or catch an exception that crosses from one component to another. |
| [`CD-006`](CD-006.md) | Give each cross-cutting behavior one implementation and one registration | When you add behavior that applies to many operations, such as a deadline, a token, or error handling. |
| [`CD-007`](CD-007.md) | Remove code that cannot be reached | When you write handling for a failure, and before you keep handling that you found. |
| [`CD-008`](CD-008.md) | Add an abstraction only when a second real use needs it | When you are about to add an interface, a factory, an option, or an extension point. |