import { beforeEach, expect, test, vi } from "vitest";
import type { Charge } from "./answers";
import {
  loadCharges,
  loadOwedCharges,
  payFines,
  setChargeDeferral,
  waiveCharge,
} from "./fineApi";

// The API client is replaced, so that each test gives the answer that the
// backend would give.
const client = vi.hoisted(() => ({
  GET: vi.fn(),
  POST: vi.fn(),
  DELETE: vi.fn(),
}));
vi.mock("@/api/api", () => ({ api: client }));

const noContent = () => ({
  data: undefined,
  response: new Response(null, { status: 204 }),
});

beforeEach(() => {
  client.GET.mockReset();
  client.POST.mockReset();
  client.DELETE.mockReset();
});

test("a payment sends the amount on the button, and a 204 is a success (rule 4)", async () => {
  client.POST.mockResolvedValue(noContent());

  expect(await payFines("42", 5.5)).toEqual({ ok: true, data: undefined });
  expect(client.POST).toHaveBeenCalledWith(
    "/api/v1/patrons/{id}/fines/payment",
    { params: { path: { id: "42" } }, body: { amount: 5.5 } },
  );
});

test("a waiver names the charge and sends no body (rule 5)", async () => {
  client.POST.mockResolvedValue(noContent());

  expect(await waiveCharge("42", "71")).toEqual({ ok: true, data: undefined });
  expect(client.POST).toHaveBeenCalledWith(
    "/api/v1/patrons/{id}/fines/charges/{chargeId}/waiver",
    { params: { path: { id: "42", chargeId: "71" } } },
  );
});

test("a 409 to a payment is the backend's refusal, with its title and detail (step 6)", async () => {
  const body = {
    title: "Amount changed",
    detail: "The amount to pay is now 7.00. Check the charges and pay again.",
    code: "fines.amount_changed",
  };
  client.POST.mockResolvedValue({
    error: body,
    response: new Response(JSON.stringify(body), {
      status: 409,
      headers: { "Content-Type": "application/problem+json" },
    }),
  });

  expect(await payFines("42", 5)).toEqual({
    ok: false,
    failure: { kind: "problem", status: 409, ...body },
  });
});

test("a page of charges asks for the page and the page size (FE-008)", async () => {
  const signal = new AbortController().signal;
  client.GET.mockResolvedValue({
    data: { total: 0, charges: [] },
    response: new Response(null, { status: 200 }),
  });

  expect(await loadCharges("42", 2, 7, signal)).toEqual({
    ok: true,
    data: { total: 0, charges: [] },
  });
  expect(client.GET).toHaveBeenCalledWith(
    "/api/v1/patrons/{id}/fines/charges",
    { params: { path: { id: "42" }, query: { page: 2, pageSize: 7 } }, signal },
  );
});

const charge = (id: string, owed: number): Charge => ({
  id,
  date: "2026-12-11T10:15:00+08:00",
  kind: "overdue",
  itemId: null,
  titleId: null,
  title: null,
  barcode: null,
  amount: 3,
  owed,
  deferred: false,
  stillOnLoan: false,
});

const chargePage = (total: number, charges: Charge[]) => ({
  data: { total, charges },
  response: new Response(null, { status: 200 }),
});

test("the owed charges for the Check out notice come from one page of 100 when it ends with a settled charge (brief 037, step 3)", async () => {
  const signal = new AbortController().signal;
  client.GET.mockResolvedValue(
    chargePage(250, [charge("1", 2), charge("2", 0)]),
  );

  expect(await loadOwedCharges("42", signal)).toEqual({
    ok: true,
    data: [charge("1", 2)],
  });
  expect(client.GET).toHaveBeenCalledOnce();
  expect(client.GET).toHaveBeenCalledWith(
    "/api/v1/patrons/{id}/fines/charges",
    {
      params: { path: { id: "42" }, query: { page: 1, pageSize: 100 } },
      signal,
    },
  );
});

test("the owed charges are read on the next page while a full page ends with an owed charge", async () => {
  const signal = new AbortController().signal;
  const full = Array.from({ length: 100 }, (_, index) =>
    charge(String(index), 1),
  );
  client.GET.mockResolvedValueOnce(chargePage(101, full)).mockResolvedValueOnce(
    chargePage(101, [charge("100", 1)]),
  );

  const outcome = await loadOwedCharges("42", signal);

  expect(outcome.ok && outcome.data.length).toBe(101);
  expect(client.GET).toHaveBeenCalledTimes(2);
});

test("a failure to read the owed charges is that failure", async () => {
  client.GET.mockRejectedValue(new TypeError("Failed to fetch"));

  expect(
    await loadOwedCharges("42", new AbortController().signal),
  ).toMatchObject({ ok: false });
});

test("Defer posts to the charge's deferral, and Undo deletes it (brief 030, rule 5)", async () => {
  client.POST.mockResolvedValue(noContent());
  client.DELETE.mockResolvedValue(noContent());
  const route = "/api/v1/patrons/{id}/fines/charges/{chargeId}/deferral";
  const params = { params: { path: { id: "42", chargeId: "71" } } };

  expect(await setChargeDeferral("42", "71", true)).toEqual({
    ok: true,
    data: undefined,
  });
  expect(client.POST).toHaveBeenCalledWith(route, params);
  expect(await setChargeDeferral("42", "71", false)).toEqual({
    ok: true,
    data: undefined,
  });
  expect(client.DELETE).toHaveBeenCalledWith(route, params);
});
