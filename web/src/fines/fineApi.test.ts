import { beforeEach, expect, test, vi } from "vitest";
import {
  loadCharges,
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
    detail: "This patron now owes 7.00. Check the charges and pay again.",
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
