- **Access:** Level 2
- **Last Updated:** 2026-12-10

# External systems

Rules `EX-001` to `EX-013`. The examples use a made-up feature, renewing a loan; they show one shape that satisfies a rule, not a design to copy.

Koha is the only external system that Minioasis works with today. The backend also fetches the public signing keys of Cloudflare Access, as `docs/briefs/002-staff-access-control.md` describes; these rules were written for Koha. `EX-001` to `EX-003` cover contracts and generated clients. `EX-004` to `EX-009` and `EX-013` describe how Minioasis authenticates to Koha; a capability uses that mechanism and does not rebuild it. `EX-010` to `EX-012` apply to every external call.

A change that departs from `EX-004` to `EX-013` touches how Minioasis authenticates to Koha or retries a write, and is Level 2 (`CLAUDE.md`, section 4, item 3). A security decision that these rules leave open, such as how the client secret is sent, is Level 2 unless an approved brief states it (item 3). Tuning a value such as the timeout is neither.

Read the "When to use it" column, and open only the rule files that apply to your change.

| ID | Rule summary | When to use it |
| --- | --- | --- |
| [`EX-001`](EX-001.md) | Base every provider operation on the checked-in contract | When you write a call to Koha. |
| [`EX-002`](EX-002.md) | Never edit the official contract; derive a focused one | When a feature needs a Koha operation that no focused contract has yet. |
| [`EX-003`](EX-003.md) | Never edit generated code by hand; regenerate it | When a focused contract or the client generator's settings change, or generated code looks wrong. |
| [`EX-004`](EX-004.md) | Implement authentication once, in the integration project | When an adapter needs to call a protected Koha endpoint. |
| [`EX-005`](EX-005.md) | Use a least-privilege service identity, and keep credentials out of source | When you touch the Koha service account, its permissions, or how its credentials are read. |
| [`EX-006`](EX-006.md) | Authenticate to Koha with OAuth 2 client credentials | When you touch how Minioasis gets its Koha token. |
| [`EX-007`](EX-007.md) | Use separate HTTP clients for getting a token and for protected calls | When you add or change an HTTP client for Koha. |
| [`EX-008`](EX-008.md) | Validate every token, cache it until shortly before it expires, and share one refresh | When you touch token validation, caching, or refresh. |
| [`EX-009`](EX-009.md) | After a 401 on a GET, get a new token and retry exactly once | When you touch what happens after Koha answers 401. |
| [`EX-010`](EX-010.md) | Never replay a state-changing request automatically, and limit every retry | When a feature writes to Koha, or when any retry is added. |
| [`EX-011`](EX-011.md) | Put one deadline on all external work | When you add or change any call to an external system, or its timeout. |
| [`EX-012`](EX-012.md) | Pass cancellation through every layer | When you write an async method in an endpoint, use case, gateway, or HTTP call. |
| [`EX-013`](EX-013.md) | Report a failure to get a token as an authentication failure | When you handle a failure while getting a Koha token. |
| [`EX-014`](EX-014.md) | Read a list that can grow from Koha one page at a time | When an endpoint returns a list of Koha records that has no fixed upper limit, such as patrons, titles, or checkouts. |