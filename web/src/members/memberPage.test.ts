import { expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { MemberGroup, MemberRecord, MemberType } from "./answers";
import { loadingMemberPage, memberPageState } from "./memberPage";

const record: MemberRecord = {
  id: "42",
  cardNumber: "7",
  firstName: "Mei Ling",
  lastName: "Tan",
  chineseName: null,
  dateEnrolled: "2026-12-04",
  expiryDate: "2027-12-04",
  memberTypeId: "M3",
  groupId: "FAMILY",
  gender: "female",
  ic: "900101011234",
  mobile: "0123456789",
  email: null,
  addressLine1: null,
  addressLine2: null,
  city: null,
  state: null,
  postcode: null,
  country: null,
  note: null,
};
const memberType: MemberType = {
  id: "M3",
  name: "3-book member",
  enrolmentFee: 10,
  membershipMonths: null,
  bookLimit: null,
  loanDays: null,
  renewals: null,
  renewalDays: null,
  finePerDay: null,
};
const group: MemberGroup = { id: "FAMILY", name: "Family" };
const masked: Failure = { kind: "internal", status: 502, traceId: "t1" };

const ok = <T>(data: T): Outcome<T> => ({ ok: true, data });
const failed = <T>(failure: Failure): Outcome<T> => ({ ok: false, failure });
const row = (state: ReturnType<typeof memberPageState>, label: string) =>
  state.kind === "loaded"
    ? state.rows.find((entry) => entry.label === label)?.lines
    : undefined;

test("a member that Koha does not have is not found, without Try again", () => {
  const notFound: Failure = {
    kind: "problem",
    status: 404,
    title: "Member not found",
    detail: "No member was found with identifier 42.",
    code: "members.not_found",
  };

  expect(memberPageState(failed(notFound), ok([]), ok([]))).toEqual({
    kind: "not-found",
    failure: notFound,
  });
});

test.each<[string, Failure]>([
  ["a masked failure", masked],
  ["no answer", noAnswer],
  [
    "a 404 of a path that matches no route",
    { kind: "problem", status: 404, title: "Not found", code: "not_found" },
  ],
  [
    "an invalid identifier",
    {
      kind: "problem",
      status: 400,
      title: "Invalid member identifier",
      code: "members.invalid_identifier",
    },
  ],
  ["access denied", { kind: "problem", status: 403, title: "Access denied" }],
])("%s is a failure with Try again", (_, failure) => {
  expect(memberPageState(failed(failure), ok([]), ok([]))).toEqual({
    kind: "failed",
    failure,
  });
});

test("the record shows the names from both lists", () => {
  const state = memberPageState(ok(record), ok([memberType]), ok([group]));

  expect(row(state, "Card Number")).toEqual(["0007"]);
  expect(row(state, "Member type")).toEqual(["3-book member"]);
  expect(row(state, "Group")).toEqual(["Family"]);
});

test("the record still shows, with the codes, when a list cannot be loaded", () => {
  const state = memberPageState(ok(record), failed(masked), ok([group]));

  expect(row(state, "Member type")).toEqual(["M3"]);
  expect(row(state, "Group")).toEqual(["Family"]);

  const other = memberPageState(ok(record), ok([memberType]), failed(noAnswer));

  expect(row(other, "Member type")).toEqual(["3-book member"]);
  expect(row(other, "Group")).toEqual(["FAMILY"]);
});

test("while the record loads, the page shows every label of the record with no value", () => {
  const loaded = memberPageState(ok(record), ok([memberType]), ok([group]));
  const labels =
    loaded.kind === "loaded" ? loaded.rows.map((r) => r.label) : [];

  expect(loadingMemberPage).toEqual({
    kind: "loading",
    rows: labels.map((label) => ({ label, lines: [] })),
  });
});
