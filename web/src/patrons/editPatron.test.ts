import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import {
  newPatronRequest,
  patronFormProblems,
  requiredMessage,
  valuesAfterChange,
} from "./addPatronForm";
import type { PatronGroup, PatronRecord, PatronType } from "./answers";
import {
  changesSavedState,
  editPageState,
  formValuesOfRecord,
  readChangesSaved,
} from "./editPatron";

const adult: PatronType = {
  id: "ADULT",
  name: "Adult",
  enrolmentFee: 10,
  membershipMonths: 12,
  bookLimit: 5,
  loanDays: 14,
  renewals: 2,
  renewalDays: 14,
  finePerDay: 0.2,
  reservationsAllowed: 5,
  pickupDays: 3,
};
const family: PatronGroup = { id: "FAMILY", name: "Family" };

const record: PatronRecord = {
  id: "42",
  cardNumber: "123",
  firstName: "Mei Ling",
  lastName: "Tan",
  chineseName: "陈美玲",
  dateEnrolled: "2026-12-04",
  expiryDate: "2027-06-30",
  patronTypeId: "ADULT",
  groupId: "FAMILY",
  gender: "female",
  ic: "900101011234",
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
};

/** A patron migrated into Koha, with only some values. */
const migrated: PatronRecord = {
  ...record,
  chineseName: null,
  patronTypeId: "OLDTYPE",
  groupId: null,
  gender: null,
  ic: null,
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
  test("fills every field of the form with the record", () => {
    expect(formValuesOfRecord(record, [adult], [family])).toEqual({
      firstName: "Mei Ling",
      lastName: "Tan",
      chineseName: "陈美玲",
      dateEnrolled: "2026-12-04",
      expiryDate: "2027-06-30",
      patronTypeId: "ADULT",
      groupId: "FAMILY",
      gender: "female",
      ic: "900101011234",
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

  test("a field that Koha holds no value for is empty, and a patron type or group not in its list is unselected", () => {
    const values = formValuesOfRecord(migrated, [adult], [family]);

    expect(values.chineseName).toBe("");
    expect(values.patronTypeId).toBe("");
    expect(values.groupId).toBe("");
    expect(values.gender).toBe("");
    expect(values.ic).toBe("");
    expect(values.email).toBe("");
    expect(values.addressLine2).toBe("");
    expect(values.note).toBe("");
    expect(values.addressLine1).toBe("1 Jalan Satu");
  });

  test("a group that is in the list stays selected when the patron type is not", () => {
    const values = formValuesOfRecord(
      { ...record, patronTypeId: "OLDTYPE" },
      [adult],
      [family],
    );

    expect(values.patronTypeId).toBe("");
    expect(values.groupId).toBe("FAMILY");
  });
});

test("a state and a country outside the lists are kept, and a save without touching them sends them unchanged (brief 024, step 8)", () => {
  const values = formValuesOfRecord(
    { ...record, state: "Selangor Darul Ehsan", country: "Singapore" },
    [adult],
    [family],
  );

  expect(values.state).toBe("Selangor Darul Ehsan");
  expect(values.country).toBe("Singapore");
  expect(patronFormProblems(values)).toEqual({});
  const request = newPatronRequest({ ...values, mobile: "0198765432" });
  expect(request.state).toBe("Selangor Darul Ehsan");
  expect(request.country).toBe("Singapore");
});

test("a migrated patron with a missing required value can be saved only after staff fill it in (step 4)", () => {
  const values = formValuesOfRecord(migrated, [adult], [family]);
  const problems = patronFormProblems(values);

  expect(problems).toEqual({
    patronTypeId: requiredMessage,
    groupId: requiredMessage,
    gender: requiredMessage,
    ic: requiredMessage,
  });
  expect(
    patronFormProblems({
      ...values,
      patronTypeId: "ADULT",
      groupId: "FAMILY",
      gender: "female",
      ic: "900101-01-1234",
    }),
  ).toEqual({});
});

test("on the edit form, choosing a patron type does not change Expiry date (step 2)", () => {
  const values = formValuesOfRecord(record, [adult], [family]);

  const after = valuesAfterChange(values, "patronTypeId", "ADULT", [adult], {
    sending: false,
    patronTypeSetsExpiry: false,
  });

  expect(after).toEqual({ ...values, patronTypeId: "ADULT" });
  expect(after.expiryDate).toBe("2027-06-30");
});

describe("editPageState (step 3)", () => {
  test("the record and two lists with entries show the form", () => {
    expect(editPageState(ok(record), ok([adult]), ok([family]))).toEqual({
      kind: "ready",
      record,
      patronTypes: [adult],
      groups: [family],
    });
  });

  test("a patron that Koha does not have is not found, without Try again", () => {
    expect(editPageState(failed(notFound), ok([adult]), ok([family]))).toEqual({
      kind: "not-found",
      failure: notFound,
    });
  });

  test("a patron that is not found comes before a failure of a list", () => {
    expect(
      editPageState(failed(notFound), failed(noAnswer), failed(noAnswer)).kind,
    ).toBe("not-found");
  });

  test.each<[string, Failure]>([
    ["no answer", noAnswer],
    ["a server failure", { kind: "internal", status: 503, traceId: "t1" }],
  ])("a failure of the record, %s, shows with Try again", (_, failure) => {
    expect(editPageState(failed(failure), ok([adult]), ok([family]))).toEqual({
      kind: "failed",
      failure,
    });
  });

  test("a failure of either list shows with Try again, the patron types' first", () => {
    const types: Failure = { kind: "internal", status: 502, traceId: "a" };
    const groups: Failure = { kind: "internal", status: 503, traceId: "b" };

    expect(editPageState(ok(record), failed(types), failed(groups))).toEqual({
      kind: "failed",
      failure: types,
    });
    expect(editPageState(ok(record), ok([adult]), failed(groups))).toEqual({
      kind: "failed",
      failure: groups,
    });
  });

  test("an empty list shows its message in place of the form, as on the add page", () => {
    expect(editPageState(ok(record), ok([]), ok([]))).toEqual({
      kind: "empty",
      message: "No patron types are set up in Koha. Ask the maintainer.",
    });
    expect(editPageState(ok(record), ok([adult]), ok([]))).toEqual({
      kind: "empty",
      message: "No groups are set up in Koha. Ask the maintainer.",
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
