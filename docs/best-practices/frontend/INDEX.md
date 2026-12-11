- **Access:** Level 2
- **Last Updated:** 2026-12-11

# Frontend

The rules for everything under `web/`, and how the frontend is served. The backend rules do not apply under `web/`.

Read the "When to use it" column, and open only the rule files that apply to your change.

| ID | Rule summary | When to use it |
| --- | --- | --- |
| [`FE-001`](FE-001.md) | Build the frontend only with the approved tools | When you add a package or tool to `web/`, or pick one for a job. |
| [`FE-002`](FE-002.md) | Keep the frontend thin: it shows, collects, and calls | When a screen is about to decide, check, or calculate something. |
| [`FE-003`](FE-003.md) | Ship static files only | When you change how the frontend is built or served. |
| [`FE-004`](FE-004.md) | Serve the frontend and the API through nginx on one address | When you change nginx, the address, or how the frontend reaches the backend. |
| [`FE-005`](FE-005.md) | Take the API's types from the contract | When the frontend calls the API or needs a type of its data. |
| [`FE-006`](FE-006.md) | Test only the logic that the frontend owns | When you decide whether frontend code needs a test. |
| [`FE-007`](FE-007.md) | Check each field as staff change it, and enable a save button only when its form is valid | When you build a form, a button, or what a screen does while it waits for an answer. |
| [`FE-008`](FE-008.md) | Show a list that can grow one page at a time, sized to the window | When a screen shows a list of records that has no fixed upper limit, such as patrons, titles, or returns. |
| [`FE-009`](FE-009.md) | Let staff change the width of every table column | When you build or change a table. |
