- **Access:** Level 2
- **Last Updated:** 2026-12-05

# Frontend tests

What the frontend tests. The backend rules of `backend/testing.md` do not apply under `web/`. The examples use a made-up feature, renewing a loan.

| ID | Rule |
| --- | --- |
| `FE-006` | Test only the logic that the frontend owns |

## FE-006 Test only the logic that the frontend owns

A thin frontend has little logic. A test that only repeats what a component renders costs more to keep than it catches. What staff see is checked once, against the running backend, when the checker follows the brief's steps in a browser (`docs/process.md`, section 4).

- Write a test where the frontend has logic of its own: a function that formats a date, or a component that chooses between two states.
- Write no test for a component that only shows what it is given.
- The rules of [`backend/testing.md`](../backend/testing.md) apply to the backend. They do not apply under `web/`.

```tsx
// BAD: the test repeats what the component renders
test("shows the barcode", () => {
  render(<Barcode value="MO-1" />);
  expect(screen.getByText("MO-1")).toBeVisible();
});

// GOOD: logic that the frontend owns has a test
test("formats a due date for staff", () => {
  expect(formatDueDate("2026-12-01")).toBe("1 December 2026");
});
```
