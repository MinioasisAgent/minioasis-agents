import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import {
  patronDetailsProblems,
  patronUpdateRequest,
  requiredMessage,
} from "./addPatronForm";
import type { PatronRecord, PatronType } from "./answers";
import {
  changesSavedState,
  editPageState,
  formValuesOfRecord,
  readChangesSaved,
} from "./editPatron";

const adult: PatronType = {
  deposit: null,
  id: "ADULT",
  name: "Adult",
  enrolmentFee: 10,
  membershipMonths: 12,
  bookLimit: 5,
  loanDays: 14,
  renewals: 2,
  renewalDays: 14,
  finePerDay: 0.2,
  fineCap: null,
  fineCapToSet: null,
  fineStopsAtPrice: true,
  fineStopsAtPriceToSet: true,
  reservationsAllowed: 5,
  pickupDays: 3,
  newMembershipEnd: "2027-12-11",
};

const record: PatronRecord = {
  status: {
    state: "active",
    suspendedBecause: null,
    owed: 0,
    deposit: 0,
    terminatedOn: null,
    terminationReason: null,
    terminationExplanation: null,
    donated: null,
  },
  id: "42",
  cardNumber: "123",
  firstName: "Mei Ling",
  lastName: "Tan",
  chineseName: "陈美玲",
  dateEnrolled: "2026-12-04",
  expiryDate: "2027-06-30",
  patronTypeId: "ADULT",
  gender: "female",
  idNumber: "900101011234",
  mobile: "0123456789",
  email: "mei@example.com",
  addressLine1: "1 Jalan Satu",
  addressLine2: "Taman Dua",
  city: "Ipoh",
  state: "Perak",
  postcode: "30000",
  country: "Malaysia",
  note: "Prefers large print",
  expired: false,
  nextPatronTypeId: null,
  nextPatronTypeFrom: null,
  lastModified: null,
};

/** A patron migrated into Koha, with only some values. */
const migrated: PatronRecord = {
  ...record,
  chineseName: null,
  patronTypeId: "OLDTYPE",
  gender: null,
  idNumber: null,
  email: null,
  addressLine2: null,
  note: null,
};

const ok = <T>(data: T): Outcome<T> => ({ ok: true, data });
const failed = <T>(failure: Failure): Outcome<T> => ({ ok: false, failure });
const notFound: Failure = {
  kind: "problem",
  status: 404,
  title: "Patron not found",
  detail: "No patron was found with identifier 42.",
  code: "patrons.not_found",
};

describe("formValuesOfRecord (brief 009, part 2, step 2)", () => {
  test("fills every field of the form with the record, without the patron type and the dates (brief 028, step 6)", () => {
    expect(formValuesOfRecord(record)).toEqual({
      firstName: "Mei Ling",
      lastName: "Tan",
      chineseName: "陈美玲",
      gender: "female",
      idNumber: "900101011234",
      mobile: "0123456789",
      email: "mei@example.com",
      addressLine1: "1 Jalan Satu",
      addressLine2: "Taman Dua",
      city: "Ipoh",
      state: "Perak",
      postcode: "30000",
      country: "Malaysia",
      note: "Prefers large print",
    });
  });

  test("a field that Koha holds no value for is empty", () => {
    const values = formValuesOfRecord(migrated);

    expect(values.chineseName).toBe("");
    expect(values.gender).toBe("");
    expect(values.idNumber).toBe("");
    expect(values.email).toBe("");
    expect(values.addressLine2).toBe("");
    expect(values.note).toBe("");
    expect(values.addressLine1).toBe("1 Jalan Satu");
  });
});

test("a state and a country outside the lists are kept, and a save without touching them sends them unchanged (brief 024, step 8)", () => {
  const values = formValuesOfRecord({
    ...record,
    state: "Selangor Darul Ehsan",
    country: "Singapore",
  });

  expect(values.state).toBe("Selangor Darul Ehsan");
  expect(values.country).toBe("Singapore");
  expect(patronDetailsProblems(values)).toEqual({});
  const request = patronUpdateRequest({ ...values, mobile: "0198765432" });
  expect(request.state).toBe("Selangor Darul Ehsan");
  expect(request.country).toBe("Singapore");
});

test("a migrated patron with a missing required value can be saved only after staff fill it in (step 4)", () => {
  const values = formValuesOfRecord(migrated);
  const problems = patronDetailsProblems(values);

  // A patron type that is not in the list is no problem: the edit does not
  // send it (brief 028, rule 4).
  expect(problems).toEqual({
    gender: requiredMessage,
    idNumber: requiredMessage,
  });
  expect(
    patronDetailsProblems({
      ...values,
      gender: "female",
      idNumber: "900101-01-1234",
    }),
  ).toEqual({});
});

describe("editPageState (step 3)", () => {
  test("the record and a list with entries show the form", () => {
    expect(editPageState(ok(record), ok([adult]))).toEqual({
      kind: "ready",
      record,
      patronTypes: [adult],
    });
  });

  test("a patron that Koha does not have is not found, without Try again", () => {
    expect(editPageState(failed(notFound), ok([adult]))).toEqual({
      kind: "not-found",
      failure: notFound,
    });
  });

  test("a patron that is not found comes before a failure of the list", () => {
    expect(editPageState(failed(notFound), failed(noAnswer)).kind).toBe(
      "not-found",
    );
  });

  test.each<[string, Failure]>([
    ["no answer", noAnswer],
    ["a server failure", { kind: "internal", status: 503, traceId: "t1" }],
  ])("a failure of the record, %s, shows with Try again", (_, failure) => {
    expect(editPageState(failed(failure), ok([adult]))).toEqual({
      kind: "failed",
      failure,
    });
  });

  test("a failure of the list shows with Try again", () => {
    const types: Failure = { kind: "internal", status: 502, traceId: "a" };

    expect(editPageState(ok(record), failed(types))).toEqual({
      kind: "failed",
      failure: types,
    });
  });

  test("an empty list shows its message in place of the form, as on the add page", () => {
    expect(editPageState(ok(record), ok([]))).toEqual({
      kind: "empty",
      message: "No patron types are set up. Add one under Patron types.",
    });
  });
});

test("only the state that a save passes shows Changes saved (step 5)", () => {
  expect(readChangesSaved(changesSavedState)).toBe(true);
  expect(readChangesSaved(undefined)).toBe(false);
  expect(readChangesSaved(null)).toBe(false);
  expect(readChangesSaved({ changesSaved: "yes" })).toBe(false);
  expect(
    readChangesSaved({
      patronAdded: { enrolmentFee: 0, enrolmentFeePayment: "none" },
    }),
  ).toBe(false);
});
