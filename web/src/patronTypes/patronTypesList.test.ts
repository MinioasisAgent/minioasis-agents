import { expect, test } from "vitest";
import { notLoaded } from "@/lib/load";
import type { PatronType } from "@/patrons/answers";
import {
  pressChange,
  reloadsAfterClose,
  shownRows,
  typeToChangeAfterLoad,
  type PatronTypesList,
} from "./patronTypesList";

const saved: PatronType = {
  deposit: null,
  id: "3BOOKMEMBE",
  name: "3-book patron",
  enrolmentFee: 10,
  membershipMonths: 12,
  bookLimit: 9,
  loanDays: 21,
  renewals: 2,
  renewalDays: 14,
  finePerDay: 0.5,
  fineCap: null,
  fineCapToSet: null,
  fineStopsAtPrice: true,
  fineStopsAtPriceToSet: true,
  reservationsAllowed: 5,
  pickupDays: 3,
  newMembershipEnd: "2027-12-11",
};
const old: PatronType = { ...saved, bookLimit: 3 };

const loaded: PatronTypesList = { state: "loaded", data: [old] };
const reloading: PatronTypesList = { state: "loading", data: [old] };

test("the first load, and Try again after a failure, show the table with no row", () => {
  expect(shownRows(notLoaded)).toEqual([]);
});

test("a load after a write keeps the old rows in the table", () => {
  expect(shownRows(reloading)).toEqual([old]);
});

test("a load that fails shows the failure, not the old table", () => {
  expect(
    shownRows({ state: "failed", failure: { kind: "internal", status: 503 } }),
  ).toBeUndefined();
});

test("closing a form loads the list again after every request it sent, and only then", () => {
  expect(reloadsAfterClose(true)).toBe(true);
  expect(reloadsAfterClose(false)).toBe(false);
});

test("Change on a loaded list opens the form with that row at once", () => {
  expect(pressChange(loaded, old)).toEqual({ kind: "open", type: old });
});

test("Change while the list loads again waits for the load (brief 005, step 7)", () => {
  expect(pressChange(reloading, old)).toEqual({ kind: "wait", id: old.id });
});

test("when the load ends, the form opens with the fresh row, never the old one", () => {
  expect(typeToChangeAfterLoad(old.id, { ok: true, data: [saved] })).toBe(
    saved,
  );
});

test("when the load ends with no Change waiting, no form opens", () => {
  expect(
    typeToChangeAfterLoad(undefined, { ok: true, data: [saved] }),
  ).toBeUndefined();
});

test("when the load fails, no form opens", () => {
  expect(
    typeToChangeAfterLoad(old.id, {
      ok: false,
      failure: { kind: "internal", status: 503 },
    }),
  ).toBeUndefined();
});

test("when the type is no longer in the fresh list, no form opens", () => {
  expect(
    typeToChangeAfterLoad(old.id, {
      ok: true,
      data: [{ ...saved, id: "CHILD", name: "Child" }],
    }),
  ).toBeUndefined();
});

test("of several presses while the list loads, the last counts", () => {
  const child: PatronType = { ...saved, id: "CHILD", name: "Child" };
  let waiting: string | undefined;
  for (const type of [old, child]) {
    const press = pressChange(reloading, type);
    if (press.kind === "wait") {
      waiting = press.id;
    }
  }
  expect(
    typeToChangeAfterLoad(waiting, { ok: true, data: [saved, child] }),
  ).toBe(child);
});
