import { beforeEach, expect, test, vi } from "vitest";
import {
  finishDeposit,
  loadCharges,
  payFines,
  sendConfirmedAction,
  waiveCharge,
} from "./fineApi";

// The API client is replaced, so that each test gives the answer that the
// backend would give.
const client = vi.hoisted(() => ({
  GET: vi.fn(),
  POST: vi.fn(),
}));
vi.mock("@/api/api", () => ({ api: client }));

const noContent = () => ({
  data: undefined,
  response: new Response(null, { status: 204 }),
});

beforeEach(() => {
  client.GET.mockReset();
  client.POST.mockReset();
});

test("a payment sends the amount on the button, and a 204 is a success (rule 4)", async () => {
  client.POST.mockResolvedValue(noContent());

  expect(await payFines("42", 5.5)).toEqual({ ok: true, data: undefined });
  expect(client.POST).toHaveBeenCalledWith(
    "/api/v1/patrons/{id}/fines/payment",
    { params: { path: { id: "42" } }, body: { amount: 5.5 } },
  );
});

test("a waiver names the charge and sends the reason (rule 5)", async () => {
  client.POST.mockResolvedValue(noContent());

  expect(await waiveCharge("42", "71", "Checked in on time.")).toEqual({
    ok: true,
    data: undefined,
  });
  expect(client.POST).toHaveBeenCalledWith(
    "/api/v1/patrons/{id}/fines/charges/{chargeId}/waiver",
    {
      params: { path: { id: "42", chargeId: "71" } },
      body: { reason: "Checked in on time." },
    },
  );
});

test.each([
  [
    { kind: "payment", amount: 5.5 },
    "/api/v1/patrons/{id}/fines/payment",
    { params: { path: { id: "42" } }, body: { amount: 5.5 } },
  ],
  [
    { kind: "waiver", amount: 2.5, chargeId: "71" },
    "/api/v1/patrons/{id}/fines/charges/{chargeId}/waiver",
    {
      params: { path: { id: "42", chargeId: "71" } },
      body: { reason: "Checked in on time." },
    },
  ],
  [
    { kind: "settlement", difference: 20 },
    "/api/v1/patrons/{id}/deposit/settlement",
    { params: { path: { id: "42" } }, body: { difference: 20 } },
  ],
  [
    { kind: "settlement", difference: -20.5 },
    "/api/v1/patrons/{id}/deposit/settlement",
    { params: { path: { id: "42" } }, body: { difference: -20.5 } },
  ],
] as const)(
  "what staff confirm goes to its own route with the amount of the dialog: %j (brief 060, part 3)",
  async (action, path, request) => {
    client.POST.mockResolvedValue(noContent());

    expect(
      await sendConfirmedAction("42", action, {
        reason: "Checked in on time.",
      }),
    ).toEqual({ ok: true, data: undefined });
    expect(client.POST).toHaveBeenCalledExactlyOnceWith(path, request);
  },
);

test.each([
  "deposit_collected",
  "deposit_handed_back",
  "donation",
  "deposit_kept",
] as const)(
  "the correction of a charge of the kind %s sends only the reason (brief 061, part 3)",
  async (kind) => {
    client.POST.mockResolvedValue(noContent());
    const entry = { id: "71", kind, correctable: 20, waitsForCredit: false };

    expect(
      await sendConfirmedAction(
        "42",
        { kind: "correction", entry },
        { reason: "Recorded twice" },
      ),
    ).toEqual({ ok: true, data: undefined });
    expect(client.POST).toHaveBeenCalledExactlyOnceWith(
      "/api/v1/patrons/{id}/fines/charges/{chargeId}/correction",
      {
        params: { path: { id: "42", chargeId: "71" } },
        body: { reason: "Recorded twice" },
      },
    );
  },
);

test.each([
  ["payment", 12.5, 12.5],
  ["waiver", undefined, 30.1],
] as const)(
  "the correction of a %s sends the amount and what the screen showed as correctable (brief 061, part 3)",
  async (kind, typed, amount) => {
    client.POST.mockResolvedValue(noContent());
    const entry = { id: "80", kind, correctable: 30.1, waitsForCredit: false };

    await sendConfirmedAction(
      "42",
      { kind: "correction", entry },
      { reason: "Recorded twice", amount: typed },
    );

    expect(client.POST).toHaveBeenCalledExactlyOnceWith(
      "/api/v1/patrons/{id}/fines/credits/{creditId}/correction",
      {
        params: { path: { id: "42", creditId: "80" } },
        body: { reason: "Recorded twice", amount, correctable: 30.1 },
      },
    );
  },
);

test("Finish sends no body (brief 060, part 3)", async () => {
  client.POST.mockResolvedValue(noContent());

  expect(await finishDeposit("42")).toEqual({ ok: true, data: undefined });
  expect(client.POST).toHaveBeenCalledExactlyOnceWith(
    "/api/v1/patrons/{id}/deposit/completion",
    { params: { path: { id: "42" } } },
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
