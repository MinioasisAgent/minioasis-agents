import { beforeEach, expect, test, vi } from "vitest";
import {
  loadRenewalOptions,
  loadUpgradeOptions,
  renewMembership,
  upgradeMembership,
} from "./membershipApi";

// The API client is replaced, so that each test gives the answer that the
// backend would give.
const client = vi.hoisted(() => ({ GET: vi.fn(), POST: vi.fn() }));
vi.mock("@/api/api", () => ({ api: client }));

const ok = (data: unknown) => ({
  data,
  response: new Response(null, { status: 200 }),
});

const change = { patronTypeId: "GOLD", amount: 27.4, expiryDate: "2027-06-29" };

beforeEach(() => {
  client.GET.mockReset();
  client.POST.mockReset();
});

test("an upgrade sends the type, the amount, and the expiration date that the dialog showed (rule 4)", async () => {
  const result = {
    patronTypeId: "GOLD",
    expiryDate: "2027-06-29",
    amount: 27.4,
    payment: "recorded",
    stoppedAt: null,
  };
  client.POST.mockResolvedValue(ok(result));

  expect(await upgradeMembership("42", change)).toEqual({
    ok: true,
    data: result,
  });
  expect(client.POST).toHaveBeenCalledWith(
    "/api/v1/patrons/{id}/membership/upgrade",
    { params: { path: { id: "42" } }, body: change },
  );
});

test("a renewal sends the same body to its own route", async () => {
  const result = {
    expiryDate: "2028-06-28",
    nextPatronTypeId: "GOLD",
    nextPatronTypeFrom: "2027-06-30",
    fee: 150,
    payment: "not_confirmed",
    stoppedAt: "payment",
  };
  client.POST.mockResolvedValue(ok(result));

  expect(await renewMembership("42", change)).toEqual({
    ok: true,
    data: result,
  });
  expect(client.POST).toHaveBeenCalledWith(
    "/api/v1/patrons/{id}/membership/renewal",
    { params: { path: { id: "42" } }, body: change },
  );
});

test("a success of another shape counts as no answer, so the dialog tells staff to check the Fines tab", async () => {
  client.POST.mockResolvedValue(ok({ expiryDate: "2028-06-28" }));

  expect(await renewMembership("42", change)).toEqual({
    ok: false,
    failure: { kind: "no-answer" },
  });
});

test("a 409 is the backend's refusal, with its title and detail", async () => {
  const body = {
    title: "Another type is booked",
    detail: "Silver is booked from 2027-06-30.",
    code: "membership.type_booked",
  };
  client.POST.mockResolvedValue({
    error: body,
    response: new Response(JSON.stringify(body), {
      status: 409,
      headers: { "Content-Type": "application/problem+json" },
    }),
  });

  expect(await renewMembership("42", change)).toEqual({
    ok: false,
    failure: { kind: "problem", status: 409, ...body },
  });
});

test("the choices are read from their routes", async () => {
  const signal = new AbortController().signal;
  client.GET.mockResolvedValueOnce(
    ok({ unavailableBecause: "expired", options: [] }),
  );
  client.GET.mockResolvedValueOnce(
    ok({ lastTermPatronTypeId: "ADULT", options: [] }),
  );

  expect((await loadUpgradeOptions("42", signal)).ok).toBe(true);
  expect((await loadRenewalOptions("42", signal)).ok).toBe(true);
  expect(client.GET).toHaveBeenNthCalledWith(
    1,
    "/api/v1/patrons/{id}/membership/upgrade-options",
    { params: { path: { id: "42" } }, signal },
  );
  expect(client.GET).toHaveBeenNthCalledWith(
    2,
    "/api/v1/patrons/{id}/membership/renewal-options",
    { params: { path: { id: "42" } }, signal },
  );
});
