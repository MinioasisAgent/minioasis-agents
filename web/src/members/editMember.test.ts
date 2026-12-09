import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import {
  memberFormProblems,
  requiredMessage,
  valuesAfterChange,
} from "./addMemberForm";
import type { MemberGroup, MemberRecord, MemberType } from "./answers";
import {
  changesSavedState,
  editPageState,
  formValuesOfRecord,
  readChangesSaved,
} from "./editMember";

const adult: MemberType = {
  id: "ADULT",
  name: "Adult",
  enrolmentFee: 10,
  membershipMonths: 12,
  bookLimit: 5,
  loanDays: 14,
  renewals: 2,
  renewalDays: 14,
  finePerDay: 0.2,
};
const family: MemberGroup = { id: "FAMILY", name: "Family" };

const record: MemberRecord = {
  id: "42",
  cardNumber: "123",
  firstName: "Mei Ling",
  lastName: "Tan",
  chineseName: "陈美玲",
  dateEnrolled: "2026-12-04",
  expiryDate: "2027-06-30",
  memberTypeId: "ADULT",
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
};

/** A member migrated into Koha, with only some values. */
const migrated: MemberRecord = {
  ...record,
  chineseName: null,
  memberTypeId: "OLDTYPE",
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
  title: "Member not found",
  detail: "No member was found with identifier 42.",
  code: "members.not_found",
};

describe("formValuesOfRecord (brief 009, part 2, step 2)", () => {
  test("fills every field of the form with the record", () => {
    expect(formValuesOfRecord(record, [adult], [family])).toEqual({
      firstName: "Mei Ling",
      lastName: "Tan",
      chineseName: "陈美玲",
      dateEnrolled: "2026-12-04",
      expiryDate: "2027-06-30",
      memberTypeId: "ADULT",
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

  test("a field that Koha holds no value for is empty, and a member type or group not in its list is unselected", () => {
    const values = formValuesOfRecord(migrated, [adult], [family]);

    expect(values.chineseName).toBe("");
    expect(values.memberTypeId).toBe("");
    expect(values.groupId).toBe("");
    expect(values.gender).toBe("");
    expect(values.ic).toBe("");
    expect(values.email).toBe("");
    expect(values.addressLine2).toBe("");
    expect(values.note).toBe("");
    expect(values.addressLine1).toBe("1 Jalan Satu");
  });

  test("a group that is in the list stays selected when the member type is not", () => {
    const values = formValuesOfRecord(
      { ...record, memberTypeId: "OLDTYPE" },
      [adult],
      [family],
    );

    expect(values.memberTypeId).toBe("");
    expect(values.groupId).toBe("FAMILY");
  });
});

test("a migrated member with a missing required value can be saved only after staff fill it in (step 4)", () => {
  const values = formValuesOfRecord(migrated, [adult], [family]);
  const problems = memberFormProblems(values);

  expect(problems).toEqual({
    memberTypeId: requiredMessage,
    groupId: requiredMessage,
    gender: requiredMessage,
    ic: requiredMessage,
  });
  expect(
    memberFormProblems({
      ...values,
      memberTypeId: "ADULT",
      groupId: "FAMILY",
      gender: "female",
      ic: "900101-01-1234",
    }),
  ).toEqual({});
});

test("on the edit form, choosing a member type does not change Expiry Date (step 2)", () => {
  const values = formValuesOfRecord(record, [adult], [family]);

  const after = valuesAfterChange(values, "memberTypeId", "ADULT", [adult], {
    sending: false,
    memberTypeSetsExpiry: false,
  });

  expect(after).toEqual({ ...values, memberTypeId: "ADULT" });
  expect(after.expiryDate).toBe("2027-06-30");
});

describe("editPageState (step 3)", () => {
  test("the record and two lists with entries show the form", () => {
    expect(editPageState(ok(record), ok([adult]), ok([family]))).toEqual({
      kind: "ready",
      record,
      memberTypes: [adult],
      groups: [family],
    });
  });

  test("a member that Koha does not have is not found, without Try again", () => {
    expect(editPageState(failed(notFound), ok([adult]), ok([family]))).toEqual({
      kind: "not-found",
      failure: notFound,
    });
  });

  test("a member that is not found comes before a failure of a list", () => {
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

  test("a failure of either list shows with Try again, the member types' first", () => {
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
      message: "No member types are set up in Koha. Ask the maintainer.",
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
      memberAdded: { enrolmentFee: 0, enrolmentFeePayment: "none" },
    }),
  ).toBe(false);
});
