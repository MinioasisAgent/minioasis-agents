import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { MemberGroup, MemberType } from "./answers";
import {
  chosenFee,
  emptyForm,
  failureAfterEmptyFieldStop,
  fieldOfFailure,
  focusAfterFailedAdd,
  firstEmptyRequiredField,
  formListsState,
  localDate,
  newMemberRequest,
  noGroupsMessage,
  noMemberTypesMessage,
  type MemberField,
  type MemberFormValues,
} from "./addMemberForm";

const filled: MemberFormValues = {
  firstName: "Mei Ling",
  lastName: "Tan",
  chineseName: "",
  dateEnrolled: "2026-12-04",
  expiryDate: "2027-12-04",
  memberTypeId: "M3",
  groupId: "FAMILY",
  gender: "female",
  ic: "900101-01-1234",
  mobile: "012-345 6789",
  email: "",
  addressLine1: "",
  addressLine2: "",
  city: "",
  state: "",
  postcode: "",
  country: "",
  note: "",
};

test("localDate is the browser's own date, as YYYY-MM-DD", () => {
  expect(localDate(new Date(2026, 11, 4, 23, 59))).toBe("2026-12-04");
  expect(localDate(new Date(2027, 0, 1, 0, 0))).toBe("2027-01-01");
});

test("an empty form has Date Enrolled filled in with today's date, and nothing else", () => {
  const form = emptyForm("2026-12-04");

  expect(form.dateEnrolled).toBe("2026-12-04");
  expect(
    Object.entries(form).filter(([field]) => field !== "dateEnrolled"),
  ).toEqual(
    Object.keys(form)
      .filter((field) => field !== "dateEnrolled")
      .map((field) => [field, ""]),
  );
});

describe("firstEmptyRequiredField", () => {
  test("is undefined when every required field holds a value", () => {
    expect(firstEmptyRequiredField(filled)).toBeUndefined();
  });

  test("is the first empty required field in the order of the form", () => {
    expect(
      firstEmptyRequiredField({ ...filled, mobile: "", lastName: "" }),
    ).toBe("lastName");
    expect(
      firstEmptyRequiredField({ ...filled, gender: "", groupId: "", ic: "" }),
    ).toBe("groupId");
    expect(firstEmptyRequiredField(emptyForm("2026-12-04"))).toBe("firstName");
    expect(
      firstEmptyRequiredField({
        ...emptyForm(""),
        firstName: "a",
        lastName: "b",
      }),
    ).toBe("dateEnrolled");
  });

  test.each<MemberField>([
    "firstName",
    "lastName",
    "dateEnrolled",
    "expiryDate",
    "memberTypeId",
    "groupId",
    "gender",
    "ic",
    "mobile",
  ])("names the required field %s when it alone is empty", (field) => {
    expect(firstEmptyRequiredField({ ...filled, [field]: "" })).toBe(field);
  });

  test.each<MemberField>([
    "chineseName",
    "email",
    "addressLine1",
    "addressLine2",
    "city",
    "state",
    "postcode",
    "country",
    "note",
  ])("does not name the optional field %s", (field) => {
    expect(firstEmptyRequiredField({ ...filled, [field]: "" })).toBeUndefined();
  });

  test("leaves a field of white space to the backend, which owns that rule", () => {
    expect(firstEmptyRequiredField({ ...filled, ic: "   " })).toBeUndefined();
  });
});

describe("newMemberRequest", () => {
  test("sends what staff typed, unchanged, and leaves out an empty optional field", () => {
    expect(newMemberRequest({ ...filled, firstName: "  Mei Ling  " })).toEqual({
      firstName: "  Mei Ling  ",
      lastName: "Tan",
      dateEnrolled: "2026-12-04",
      expiryDate: "2027-12-04",
      memberTypeId: "M3",
      groupId: "FAMILY",
      gender: "female",
      ic: "900101-01-1234",
      mobile: "012-345 6789",
    });
  });

  test("sends every optional field that holds a value", () => {
    const request = newMemberRequest({
      ...filled,
      chineseName: "陈美玲",
      email: "meiling@example.com",
      addressLine1: "12 Jalan Example",
      addressLine2: "Taman Example",
      city: "Kuala Lumpur",
      state: "Wilayah Persekutuan",
      postcode: "50000",
      country: "Malaysia",
      note: "  ",
    });

    expect(request).toMatchObject({
      chineseName: "陈美玲",
      email: "meiling@example.com",
      addressLine1: "12 Jalan Example",
      addressLine2: "Taman Example",
      city: "Kuala Lumpur",
      state: "Wilayah Persekutuan",
      postcode: "50000",
      country: "Malaysia",
      note: "  ",
    });
  });
});

describe("fieldOfFailure", () => {
  const invalid = (code: string): Failure => ({
    kind: "problem",
    status: 400,
    title: "Invalid",
    detail: "Invalid.",
    code,
  });

  test.each<[string, MemberField]>([
    ["members.invalid_first_name", "firstName"],
    ["members.invalid_last_name", "lastName"],
    ["members.invalid_chinese_name", "chineseName"],
    ["members.invalid_date_enrolled", "dateEnrolled"],
    ["members.invalid_expiry_date", "expiryDate"],
    ["members.invalid_member_type", "memberTypeId"],
    ["members.invalid_group", "groupId"],
    ["members.invalid_gender", "gender"],
    ["members.invalid_ic", "ic"],
    ["members.invalid_mobile", "mobile"],
    ["members.invalid_email", "email"],
    ["members.invalid_address", "addressLine1"],
    ["members.invalid_note", "note"],
  ])("%s names %s", (code, field) => {
    expect(fieldOfFailure(invalid(code))).toBe(field);
  });

  test.each<[string, Failure]>([
    ["the invalid request", invalid("members.invalid_request")],
    ["an unknown code", invalid("members.something_else")],
    ["a code of Object.prototype", invalid("toString")],
    [
      "IC already registered",
      {
        kind: "problem",
        status: 409,
        title: "IC already registered",
        code: "members.ic_already_registered",
      },
    ],
    [
      "a field code with another status",
      {
        kind: "problem",
        status: 403,
        title: "x",
        code: "members.invalid_ic",
      },
    ],
    ["a masked failure", { kind: "internal", status: 500 }],
    ["no answer", noAnswer],
  ])("%s names no field", (_, failure) => {
    expect(fieldOfFailure(failure)).toBeUndefined();
  });
});

const type = (id: string, enrolmentFee: number): MemberType => ({
  id,
  name: id,
  enrolmentFee,
  membershipMonths: null,
  bookLimit: null,
  loanDays: null,
  renewals: null,
  renewalDays: null,
  finePerDay: null,
});
const group: MemberGroup = { id: "FAMILY", name: "Family" };
const masked: Failure = { kind: "internal", status: 503, traceId: "t1" };
const forbidden: Failure = {
  kind: "problem",
  status: 403,
  title: "Access denied",
};
const ok = <T>(data: T): Outcome<T> => ({ ok: true, data });
const failed = <T>(failure: Failure): Outcome<T> => ({ ok: false, failure });

describe("formListsState", () => {
  test("both lists with entries show the form", () => {
    expect(formListsState(ok([type("M3", 10)]), ok([group]))).toEqual({
      kind: "ready",
      memberTypes: [type("M3", 10)],
      groups: [group],
    });
  });

  test("a failure of the member types shows that failure", () => {
    expect(formListsState(failed(masked), ok([group]))).toEqual({
      kind: "failed",
      failure: masked,
    });
  });

  test("a failure of the groups shows that failure", () => {
    expect(formListsState(ok([type("M3", 0)]), failed(forbidden))).toEqual({
      kind: "failed",
      failure: forbidden,
    });
  });

  test("when both fail, the member types' failure shows", () => {
    expect(formListsState(failed(masked), failed(forbidden))).toEqual({
      kind: "failed",
      failure: masked,
    });
  });

  test("a failure comes before an empty list", () => {
    expect(formListsState(ok([]), failed(forbidden))).toEqual({
      kind: "failed",
      failure: forbidden,
    });
  });

  test("no member types shows its message", () => {
    expect(formListsState(ok([]), ok([group]))).toEqual({
      kind: "empty",
      message: "No member types are set up in Koha. Ask the maintainer.",
    });
  });

  test("no groups shows its message", () => {
    expect(formListsState(ok([type("M3", 0)]), ok([]))).toEqual({
      kind: "empty",
      message: noGroupsMessage,
    });
  });

  test("when both are empty, the member types' message shows", () => {
    expect(formListsState(ok([]), ok([]))).toEqual({
      kind: "empty",
      message: noMemberTypesMessage,
    });
  });
});

describe("chosenFee", () => {
  const types = [type("M3", 10), type("FREE", 0)];

  test("is undefined while no member type is chosen", () => {
    expect(chosenFee(types, "")).toBeUndefined();
  });

  test("is the fee of the chosen member type", () => {
    expect(chosenFee(types, "M3")).toBe(10);
    expect(chosenFee(types, "FREE")).toBe(0);
  });
});

describe("focusAfterFailedAdd", () => {
  test.each<[string, MemberField]>([
    ["members.invalid_first_name", "firstName"],
    ["members.invalid_note", "note"],
    ["members.invalid_address", "addressLine1"],
  ])("an answer naming a field (%s) gives %s the focus", (code, field) => {
    expect(
      focusAfterFailedAdd({
        kind: "problem",
        status: 400,
        title: "Invalid",
        code,
      }),
    ).toEqual({ kind: "field", field });
  });

  test.each<[string, Failure]>([
    [
      "IC already registered",
      {
        kind: "problem",
        status: 409,
        title: "IC already registered",
        detail: "Another member already has this IC.",
        code: "members.ic_already_registered",
      },
    ],
    ["a masked failure", { kind: "internal", status: 503, traceId: "t1" }],
    ["no answer", noAnswer],
    [
      "the invalid request",
      {
        kind: "problem",
        status: 400,
        title: "Invalid request",
        code: "members.invalid_request",
      },
    ],
    ["access denied", { kind: "problem", status: 403, title: "Access denied" }],
  ])(
    "an answer naming no field (%s) gives the panel the focus",
    (_, failure) => {
      expect(focusAfterFailedAdd(failure)).toEqual({ kind: "panel" });
    },
  );
});

describe("failureAfterEmptyFieldStop", () => {
  test.each<[string, Failure]>([
    ["a masked failure", { kind: "internal", status: 503, traceId: "t1" }],
    ["no answer", noAnswer],
    [
      "another server failure as Problem Details",
      { kind: "problem", status: 504, title: "Gateway timeout" },
    ],
  ])(
    "keeps the panel of %s, whose text stays true until the next request",
    (_, failure) => {
      expect(failureAfterEmptyFieldStop(failure)).toBe(failure);
    },
  );

  test.each<[string, Failure]>([
    [
      "an invalid field",
      {
        kind: "problem",
        status: 400,
        title: "Invalid IC",
        code: "members.invalid_ic",
      },
    ],
    [
      "IC already registered",
      {
        kind: "problem",
        status: 409,
        title: "IC already registered",
        code: "members.ic_already_registered",
      },
    ],
  ])("clears the panel of %s", (_, failure) => {
    expect(failureAfterEmptyFieldStop(failure)).toBeUndefined();
  });

  test("leaves no panel when there was none", () => {
    expect(failureAfterEmptyFieldStop(undefined)).toBeUndefined();
  });
});
