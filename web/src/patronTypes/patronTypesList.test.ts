import { expect, test } from "vitest";
import type { PatronType } from "@/patrons/answers";
import {
  loadingList,
  nextList,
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
  reservationsAllowed: 5,
  pickupDays: 3,
  newMembershipEnd: "2027-12-11",
};
const old: PatronType = { ...saved, bookLimit: 3 };

const loaded: PatronTypesList = { state: "loaded", types: [old] };
const failed: PatronTypesList = {
  state: "failed",
  failure: { kind: "no-answer" },
};

test("the first load shows the table with no row", () => {
  expect(shownRows(loadingList)).toEqual([]);
});

test("a load after a write keeps the old rows in the table", () => {
  const list = nextList(loaded, { kind: "load-started" });
  expect(shownRows(list)).toEqual([old]);
});

test("a second load while one runs keeps the rows", () => {
  const loading = nextList(loaded, { kind: "load-started" });
  const list = nextList(loading, { kind: "load-started" });
  expect(shownRows(list)).toEqual([old]);
});

test("Try again after a failure shows the table with no row", () => {
  const list = nextList(failed, { kind: "load-started" });
  expect(shownRows(list)).toEqual([]);
});

test("the rows shown after a load are the new ones", () => {
  const loading = nextList(loaded, { kind: "load-started" });
  const list = nextList(loading, {
    kind: "load-ended",
    outcome: { ok: true, data: [saved] },
  });
  expect(shownRows(list)).toEqual([saved]);
});

test("a load that fails after a write shows the failure, not the old table", () => {
  const loading = nextList(loaded, { kind: "load-started" });
  const list = nextList(loading, {
    kind: "load-ended",
    outcome: { ok: false, failure: { kind: "internal", status: 503 } },
  });
  expect(list).toEqual({
    state: "failed",
    failure: { kind: "internal", status: 503 },
  });
  expect(shownRows(list)).toBeUndefined();
});

test("an empty list shows no row, so that Add patron type is there", () => {
  const list = nextList(loadingList, {
    kind: "load-ended",
    outcome: { ok: true, data: [] },
  });
  expect(shownRows(list)).toEqual([]);
});

test("closing a form loads the list again after every request it sent, and only then", () => {
  expect(reloadsAfterClose(true)).toBe(true);
  expect(reloadsAfterClose(false)).toBe(false);
});

test("Change on a loaded list opens the form with that row at once", () => {
  expect(pressChange(loaded, old)).toEqual({ kind: "open", type: old });
});

test("Change while the list loads again waits for the load (brief 005, step 7)", () => {
  const loading = nextList(loaded, { kind: "load-started" });
  expect(pressChange(loading, old)).toEqual({ kind: "wait", id: old.id });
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
  const loading = nextList(loaded, { kind: "load-started" });
  let waiting: string | undefined;
  for (const type of [old, child]) {
    const press = pressChange(loading, type);
    if (press.kind === "wait") {
      waiting = press.id;
    }
  }
  expect(
    typeToChangeAfterLoad(waiting, { ok: true, data: [saved, child] }),
  ).toBe(child);
});
