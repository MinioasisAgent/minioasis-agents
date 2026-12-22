import { beforeEach, expect, test, vi } from "vitest";
import type { Loan } from "./answers";
import { checkOutBook } from "./loanApi";

// The API client is replaced, so that each test sees the request that the
// page sends.
const post = vi.hoisted(() => vi.fn());
vi.mock("@/api/api", () => ({ api: { POST: post } }));

const loan: Loan = {
  itemId: "232",
  bibliographicRecordId: "233",
  barcode: "MO-0001",
  title: "The Little Prince",
  checkoutDate: "2026-12-09T10:15:00+08:00",
  dueDate: "2026-12-23",
  overdue: false,
  renewals: 1,
  lost: false,
  lostCharge: 50,
};

beforeEach(() => {
  post.mockReset();
  post.mockResolvedValue({
    data: loan,
    response: new Response(JSON.stringify(loan), { status: 201 }),
  });
});

test("Check out sends the barcode alone, as brief 007 does", async () => {
  expect(
    await checkOutBook("42", { barcode: "MO-0001", checkOutAnyway: false }),
  ).toEqual({ ok: true, data: loan });
  expect(post).toHaveBeenCalledTimes(1);
  expect(post).toHaveBeenCalledWith("/api/v1/patrons/{id}/loans", {
    params: { path: { id: "42" } },
    body: { barcode: "MO-0001" },
  });
});

test("Check out anyway sends the barcode with checkOutAnyway true (brief 045, part 3)", async () => {
  await checkOutBook("42", { barcode: "MO-0001", checkOutAnyway: true });

  expect(post).toHaveBeenCalledTimes(1);
  expect(post).toHaveBeenCalledWith("/api/v1/patrons/{id}/loans", {
    params: { path: { id: "42" } },
    body: { barcode: "MO-0001", checkOutAnyway: true },
  });
});
