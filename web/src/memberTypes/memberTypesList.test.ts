import { expect, test } from "vitest";
import type { MemberType } from "@/members/answers";
import {
  loadingList,
  nextList,
  offersActions,
  reloadsAfterClose,
  shownRows,
  type MemberTypesList,
} from "./memberTypesList";

const saved: MemberType = {
  id: "3BOOKMEMBE",
  name: "3-book member",
  enrolmentFee: 10,
  membershipMonths: 12,
  bookLimit: 9,
  loanDays: 21,
  renewals: 2,
  renewalDays: 14,
  finePerDay: 0.5,
};
const old: MemberType = { ...saved, bookLimit: 3 };

const loaded: MemberTypesList = { state: "loaded", types: [old] };
const failed: MemberTypesList = {
  state: "failed",
  failure: { kind: "no-answer" },
};

test("the first load shows the table with no row, and offers no action", () => {
  expect(shownRows(loadingList)).toEqual([]);
  expect(offersActions(loadingList)).toBe(false);
});

test("a load after a write keeps the old rows in the table, and offers no action on them", () => {
  const list = nextList(loaded, { kind: "load-started" });
  expect(shownRows(list)).toEqual([old]);
  expect(offersActions(list)).toBe(false);
});

test("a second load while one runs keeps the rows, and offers no action", () => {
  const loading = nextList(loaded, { kind: "load-started" });
  const list = nextList(loading, { kind: "load-started" });
  expect(shownRows(list)).toEqual([old]);
  expect(offersActions(list)).toBe(false);
});

test("Try again after a failure shows the table with no row, and offers no action", () => {
  const list = nextList(failed, { kind: "load-started" });
  expect(shownRows(list)).toEqual([]);
  expect(offersActions(list)).toBe(false);
});

test("the rows offered after a load are the new ones, never the old ones", () => {
  const loading = nextList(loaded, { kind: "load-started" });
  const list = nextList(loading, {
    kind: "load-ended",
    outcome: { ok: true, data: [saved] },
  });
  expect(shownRows(list)).toEqual([saved]);
  expect(offersActions(list)).toBe(true);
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
  expect(offersActions(list)).toBe(false);
});

test("an empty list is offered, so that Add member type is there", () => {
  const list = nextList(loadingList, {
    kind: "load-ended",
    outcome: { ok: true, data: [] },
  });
  expect(shownRows(list)).toEqual([]);
  expect(offersActions(list)).toBe(true);
});

test("closing a form loads the list again after every request it sent, and only then", () => {
  expect(reloadsAfterClose(true)).toBe(true);
  expect(reloadsAfterClose(false)).toBe(false);
});
