import { expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { PatronGroup, PatronRecord, PatronType } from "./answers";
import { loadingPatronPage, patronPageState } from "./patronPage";

const record: PatronRecord = {
  id: "42",
  cardNumber: "7",
  firstName: "Mei Ling",
  lastName: "Tan",
  chineseName: null,
  dateEnrolled: "2026-12-04",
  expiryDate: "2027-12-04",
  patronTypeId: "M3",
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
const patronType: PatronType = {
  id: "M3",
  name: "3-book patron",
  enrolmentFee: 10,
  membershipMonths: null,
  bookLimit: null,
  loanDays: null,
  renewals: null,
  renewalDays: null,
  finePerDay: null,
};
const group: PatronGroup = { id: "FAMILY", name: "Family" };
const masked: Failure = { kind: "internal", status: 502, traceId: "t1" };

const ok = <T>(data: T): Outcome<T> => ({ ok: true, data });
const failed = <T>(failure: Failure): Outcome<T> => ({ ok: false, failure });
const row = (state: ReturnType<typeof patronPageState>, label: string) =>
  state.kind === "loaded"
    ? state.rows.find((entry) => entry.label === label)?.lines
    : undefined;

test("a patron that Koha does not have is not found, without Try again", () => {
  const notFound: Failure = {
    kind: "problem",
    status: 404,
    title: "Patron not found",
    detail: "No patron was found with identifier 42.",
    code: "patrons.not_found",
  };

  expect(patronPageState(failed(notFound), ok([]), ok([]))).toEqual({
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
      title: "Invalid patron identifier",
      code: "patrons.invalid_identifier",
    },
  ],
  ["access denied", { kind: "problem", status: 403, title: "Access denied" }],
])("%s is a failure with Try again", (_, failure) => {
  expect(patronPageState(failed(failure), ok([]), ok([]))).toEqual({
    kind: "failed",
    failure,
  });
});

test("the record shows the names from both lists", () => {
  const state = patronPageState(ok(record), ok([patronType]), ok([group]));

  expect(row(state, "Card number")).toEqual(["0007"]);
  expect(row(state, "Patron type")).toEqual(["3-book patron"]);
  expect(row(state, "Group")).toEqual(["Family"]);
});

test("the record still shows, with the codes, when a list cannot be loaded", () => {
  const state = patronPageState(ok(record), failed(masked), ok([group]));

  expect(row(state, "Patron type")).toEqual(["M3"]);
  expect(row(state, "Group")).toEqual(["Family"]);

  const other = patronPageState(ok(record), ok([patronType]), failed(noAnswer));

  expect(row(other, "Patron type")).toEqual(["3-book patron"]);
  expect(row(other, "Group")).toEqual(["FAMILY"]);
});

test("while the record loads, the page shows every label of the record with no value", () => {
  const loaded = patronPageState(ok(record), ok([patronType]), ok([group]));
  const labels =
    loaded.kind === "loaded" ? loaded.rows.map((r) => r.label) : [];

  expect(loadingPatronPage).toEqual({
    kind: "loading",
    rows: labels.map((label) => ({ label, lines: [] })),
  });
});
