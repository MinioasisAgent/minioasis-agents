import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter, Route, Routes } from "react-router";
import { beforeEach, expect, test, vi } from "vitest";
import type { usePatronFines } from "@/fines/PatronFines";
import type { PatronRecord } from "@/patrons/answers";
import { PatronPage } from "./PatronPage";

/**
 * What the patron's page does while Koha may still be recording an entry
 * (brief 060, part 2, step 6).
 *
 * The server renderer runs no effect, so no load starts. The page therefore
 * starts with a record here, and each test gives the state of the amounts.
 */
const usePatronFinesHere = vi.hoisted(() => vi.fn<typeof usePatronFines>());
vi.mock("@/fines/PatronFines", async (importActual) => ({
  ...(await importActual<typeof import("@/fines/PatronFines")>()),
  usePatronFines: usePatronFinesHere,
}));
// It needs the data router of `App`.
vi.mock("@/components/LeaveGuard", () => ({ LeaveGuard: () => null }));
vi.mock("@/patrons/editPatron", async (importActual) => {
  const record: PatronRecord = {
    status: {
      state: "active",
      suspendedBecause: null,
      owed: 0,
      deposit: 50,
      terminatedOn: null,
      terminationReason: null,
      terminationExplanation: null,
      donated: null,
    },
    id: "42",
    cardNumber: "123",
    firstName: "Mei Ling",
    lastName: "Tan",
    chineseName: null,
    dateEnrolled: "2026-12-04",
    expiryDate: "2027-06-30",
    patronTypeId: "ADULT",
    gender: "female",
    idNumber: null,
    mobile: null,
    email: null,
    addressLine1: null,
    addressLine2: null,
    city: null,
    state: null,
    postcode: null,
    country: null,
    note: null,
    expired: false,
    nextPatronTypeId: null,
    nextPatronTypeFrom: null,
    lastModified: null,
  };
  return {
    ...(await importActual<typeof import("@/patrons/editPatron")>()),
    loadingEditPage: { kind: "ready", record, patronTypes: [] },
  };
});

beforeEach(() => {
  usePatronFinesHere.mockReset();
});

function page(
  { held = false, finishing = false } = {},
  state?: unknown,
): string {
  usePatronFinesHere.mockReturnValue({
    fines: { state: "loading", data: undefined },
    reload: () => undefined,
    answer: undefined,
    held,
    tables: 0,
    answered: () => undefined,
    changed: () => undefined,
    finishing,
    finish: () => Promise.resolve(),
  });
  return renderToStaticMarkup(
    createElement(
      MemoryRouter,
      { initialEntries: [{ pathname: "/patrons/42", state }] },
      createElement(
        Routes,
        null,
        createElement(Route, {
          path: "/patrons/:id",
          element: createElement(PatronPage),
        }),
      ),
    ),
  );
}

/** Whether each of the three membership buttons is disabled. */
const disabled = (html: string) =>
  ["Upgrade", "Renew membership", "Terminate"].map((label) => {
    const tag = new RegExp(`(<button\\b[^>]*>)${label}</button>`).exec(html);
    expect(tag, label).not.toBeNull();
    return /\sdisabled[=\s>]/.test(tag?.[1] ?? "");
  });

test("Upgrade, Renew membership, and Terminate are enabled for a patron whose record has arrived", () => {
  expect(disabled(page())).toEqual([false, false, false]);
});

test("they are disabled for the minute that hides the buttons of the Fines tab", () => {
  expect(disabled(page({ held: true }))).toEqual([true, true, true]);
});

test("they are disabled while Finish runs", () => {
  expect(disabled(page({ finishing: true }))).toEqual([true, true, true]);
});

test("the page gives the Fines tab the rest of the minute after an add that stopped half-way, and 0 otherwise", () => {
  const firstHoldMs = () => usePatronFinesHere.mock.calls[0]?.[2]();
  const added = (stoppedAt: "deposit" | null) => ({
    patronAdded: {
      enrolmentFee: 30,
      enrolmentFeePayment: "not_confirmed",
      deposit: 50,
      stoppedAt,
      addedAt: Date.now(),
      portraitNotSaved: false,
    },
  });

  page({}, added("deposit"));
  expect(firstHoldMs()).toBeGreaterThan(50_000);

  usePatronFinesHere.mockReset();
  page({}, added(null));
  expect(firstHoldMs()).toBe(0);

  usePatronFinesHere.mockReset();
  page();
  expect(firstHoldMs()).toBe(0);
});
