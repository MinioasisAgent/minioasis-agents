import { expect, test } from "vitest";
import type { MemberType } from "@/members/answers";
import {
  loadingList,
  nextList,
  reloadsAfterClose,
  rowsToOffer,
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

test.each([
  ["the first load", loadingList],
  ["a load after a write, while the old list is shown", loaded],
  ["Try again after a failure", failed],
  ["a second load while one runs", loadingList],
])("%s shows the loading state and offers no row", (_, before) => {
  const list = nextList(before, { kind: "load-started" });
  expect(list).toEqual({ state: "loading" });
  expect(rowsToOffer(list)).toBeUndefined();
});

test("the rows offered after a load are the new ones, never the old ones", () => {
  const loading = nextList(loaded, { kind: "load-started" });
  const list = nextList(loading, {
    kind: "load-ended",
    outcome: { ok: true, data: [saved] },
  });
  expect(rowsToOffer(list)).toEqual([saved]);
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
  expect(rowsToOffer(list)).toBeUndefined();
});

test("an empty list is offered, so that Add member type is there", () => {
  const list = nextList(loadingList, {
    kind: "load-ended",
    outcome: { ok: true, data: [] },
  });
  expect(rowsToOffer(list)).toEqual([]);
});

test("closing a form loads the list again after every request it sent, and only then", () => {
  expect(reloadsAfterClose(true)).toBe(true);
  expect(reloadsAfterClose(false)).toBe(false);
});
