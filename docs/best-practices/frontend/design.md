- **Access:** Level 2
- **Last Updated:** 2026-12-06

# Frontend design

What the frontend may decide, and how it calls the API. The examples use a made-up feature, renewing a loan.

| ID | Rule |
| --- | --- |
| `FE-002` | Keep the frontend thin: it shows, collects, and calls |
| `FE-005` | Take the API's types from the contract |

## FE-002 Keep the frontend thin: it shows, collects, and calls

The backend owns every library rule and every check of one (`CLAUDE.md`, section 1). A rule that the frontend also holds becomes a second copy, and the two drift apart. The frontend also runs in a browser, where anyone can change it, so nothing it checks can be trusted.

- The frontend may refuse to send a form whose required field is empty. It makes no other check of its own.
- It shows the backend's error text as the backend returns it.
- Everything it shows is in English. It holds no translations and no language setting.
- It never calls Koha, and it holds no secret.

```tsx
// BAD: the frontend decides a library rule
if (loan.renewalCount >= 3) {
  return <p>This loan cannot be renewed again.</p>;
}

// GOOD: the frontend asks, and shows the backend's answer
async function renew() {
  const { error, response } = await api.POST("/api/v1/loans/{id}/renewal", {
    params: { path: { id } },
  });
  if (!response.ok) {
    setProblem(error);
  }
}

// The backend's title is always there. Its detail is not (`ER-006`).
{problem && (
  <div role="alert">
    <p>{problem.title}</p>
    {problem.detail && <p>{problem.detail}</p>}
  </div>
)}
```

---

## FE-005 Take the API's types from the contract

The API contract (`docs/process.md`, section 2) is the one description of the API that both components build from. Types written by hand are a second description, and they drift from the backend without any check failing.

- Generate the types from the contract with openapi-typescript. Regenerate them when the contract changes.
- Call the API only through the openapi-fetch client that uses those types.
- Never change the contract to suit the frontend. If the contract is wrong or incomplete, stop and report it (`docs/process.md`, section 3).

```ts
// BAD: a type written by hand
type Loan = { id: number; dueDate: string };
const loan = (await (await fetch(`/api/v1/loans/${id}`)).json()) as Loan;

// GOOD: the type comes from the contract, so a wrong route or field fails the build
const { data: loan } = await api.GET("/api/v1/loans/{id}", {
  params: { path: { id } },
});
```

**Checked by:** the frontend's build, and the checker
