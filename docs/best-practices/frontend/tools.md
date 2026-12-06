- **Access:** Level 2
- **Last Updated:** 2026-12-06

# Frontend tools

Which tools the frontend is built with, and how packages are added. The examples use a made-up feature, renewing a loan.

| ID | Rule |
| --- | --- |
| `FE-001` | Build the frontend only with the approved tools |

## FE-001 Build the frontend only with the approved tools

Each tool has one job, so no two tools compete for it. A second tool for a job that is already covered doubles what a reader must learn and what an upgrade can break.

| Tool | Its one job |
| --- | --- |
| React | Components, state, and rendering |
| TypeScript, in strict mode | Static types. No source file is plain JavaScript. |
| Vite | The development server and the production build. Vite does not check types, so the build runs the TypeScript compiler's check first and stops on a type error. |
| Tailwind CSS | Styling |
| Base UI | Accessible, unstyled interactive parts, such as a dialog or a menu. It is the only library of this kind. |
| shadcn/ui | Styled components, set up with Base UI as their base and copied into `web/` as source |
| React Router, used as a library | Mapping an address to a screen. Its framework mode is not used (`FE-003`). |
| openapi-typescript | Generating the API's types from the contract (`FE-005`) |
| openapi-fetch | Calling the API with those types |
| Vitest | Tests (`FE-006`) |
| ESLint and Prettier | Finding mistakes, and formatting |
| npm | Installing packages |

- **Any other library needs the maintainer's acceptance** (`CLAUDE.md`, section 4, Level 2, item 4). That includes a state library, a forms library, and a data-fetching library.
- **A package that an approved tool needs in order to work is still a package.** A plugin, a package that a shadcn/ui component imports, or a library that Vitest needs to test a component is listed in part 4 of the brief, or in the Level 2 pull request that adds it, like any other.
- **`web/package.json` and its lock file are the one place for versions.** A major version upgrade is Level 2.
- **A shadcn/ui component is our source code once it is copied in.** Editing it is normal work. The generated API types are generated code and are never edited by hand.

**Checked by:** the frontend's build, which fails on a type error, and the checker
