import { beforeEach, describe, expect, test, vi } from "vitest";
import {
  loadRenewalOptions,
  loadTerminationFacts,
  loadUpgradeOptions,
  renewMembership,
  terminatePatron,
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

test("a termination sends the reason and the amount owed that the dialog showed (brief 030, rule 7)", async () => {
  const result = { payment: "recorded", stoppedAt: null };
  client.POST.mockResolvedValue(ok(result));
  const body = { reason: "deposit_withdrawn" as const, owed: 12.35 };

  expect(await terminatePatron("42", body)).toEqual({ ok: true, data: result });
  expect(client.POST).toHaveBeenCalledWith("/api/v1/patrons/{id}/termination", {
    params: { path: { id: "42" } },
    body,
  });
});

test("a termination answer of another shape is no usable answer", async () => {
  client.POST.mockResolvedValue(ok({ payment: "recorded", stoppedAt: "x" }));

  expect(
    await terminatePatron("42", { reason: "rules_broken", owed: 0 }),
  ).toEqual({ ok: false, failure: { kind: "no-answer" } });
});

describe("the facts of the dialog Terminate (brief 030, step 8)", () => {
  const signal = new AbortController().signal;
  const fines = {
    owed: 12.35,
    unappliedCredit: 0,
    lateBooks: [],
    lateBooksEstimate: 0,
    deferredOwed: 0,
  };
  const loan = {
    itemId: "1",
    bibliographicRecordId: "1",
    barcode: "MO-1",
    title: "A",
    checkoutDate: "2026-12-01T10:00:00+08:00",
    dueDate: "2026-12-15",
    overdue: false,
    renewals: 0,
    lost: false,
  };
  const reservation = {
    id: "5",
    titleId: "1",
    title: "A",
    reservedOn: "2026-12-01",
    state: "queued",
    queuePosition: 1,
    barcode: null,
    lastDay: null,
  };
  const answers = (loans: unknown[], reservations: unknown[]) => {
    client.GET.mockImplementation((path: string) => {
      if (path === "/api/v1/patrons/{id}/fines") {
        return Promise.resolve(ok(fines));
      }
      if (path === "/api/v1/patrons/{id}/loans") {
        return Promise.resolve(ok({ loans, renewalsAllowed: 2 }));
      }
      return Promise.resolve(ok({ reservations }));
    });
  };

  test("a patron with neither loans nor reservations may be terminated", async () => {
    answers([], []);
    expect(await loadTerminationFacts("42", signal)).toEqual({
      ok: true,
      data: { fines, loansOrReservations: false },
    });
  });

  test.each([
    ["a loan", [loan], []],
    ["a reservation", [], [reservation]],
  ])("a patron with %s may not", async (_, loans, reservations) => {
    answers(loans, reservations);
    const outcome = await loadTerminationFacts("42", signal);
    expect(outcome.ok && outcome.data.loansOrReservations).toBe(true);
  });

  test("a failed read of one of them fails the whole", async () => {
    answers([], []);
    client.GET.mockImplementationOnce(() =>
      Promise.resolve({
        error: undefined,
        response: new Response("bad", { status: 502 }),
      }),
    );
    expect((await loadTerminationFacts("42", signal)).ok).toBe(false);
  });
});
