import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { MemberGroup, MemberType } from "./answers";
import {
  chosenFee,
  emptyForm,
  failureAfterCheckStop,
  fieldOfFailure,
  firstProblemField,
  focusAfterFailedAdd,
  formListsState,
  formOrder,
  localDate,
  memberFormProblems,
  newMemberRequest,
  noGroupsMessage,
  noMemberTypesMessage,
  requiredMessage,
  valuesAfterChange,
  type MemberField,
  type MemberFormValues,
} from "./addMemberForm";

// The literal texts of brief 005, part 3, so that a change of wording fails.
const expiryDateMessage =
  "Expiry Date must be a valid date later than Date Enrolled.";
const icMessage = "The IC must have from 1 to 32 letters and digits.";
const emailMessage = "The email must be a valid email address.";
const noteMessage =
  "The note must have at most 1000 characters and must not contain < or >.";
const mobileMessage = "The mobile number must have from 1 to 32 characters.";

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

describe("memberFormProblems", () => {
  test("a form filled in as staff do has no problem", () => {
    expect(memberFormProblems(filled)).toEqual({});
    expect(
      memberFormProblems({
        ...filled,
        ic: " 900101-01-1234 ",
        email: "mei.ling@example.com",
        note: "Paid in cash",
        mobile: "012-345 6789 (home)",
      }),
    ).toEqual({});
  });

  test("names every problem at once, each with its own message", () => {
    expect(
      memberFormProblems({
        ...emptyForm("2026-12-04"),
        firstName: "   ",
        ic: "9001-01!",
        email: "mei@",
        note: "<b>",
      }),
    ).toEqual({
      firstName: requiredMessage,
      lastName: requiredMessage,
      expiryDate: requiredMessage,
      memberTypeId: requiredMessage,
      groupId: requiredMessage,
      gender: requiredMessage,
      ic: icMessage,
      mobile: requiredMessage,
      email: emailMessage,
      note: noteMessage,
    });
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
  ])("the required field %s, when empty, is required", (field) => {
    expect(memberFormProblems({ ...filled, [field]: "" })).toEqual({
      [field]: requiredMessage,
    });
  });

  test.each<MemberField>(["firstName", "lastName", "ic", "mobile"])(
    "the text field %s of white space only is empty, as in the backend",
    (field) => {
      expect(memberFormProblems({ ...filled, [field]: " \t " })).toEqual({
        [field]: requiredMessage,
      });
    },
  );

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
  ])("the optional field %s may be empty", (field) => {
    expect(memberFormProblems({ ...filled, [field]: "" })).toEqual({});
  });

  test("the member type and the group are required while their lists have not arrived (brief 005, step 5)", () => {
    // Until the lists arrive, the two lists hold only their placeholder, "".
    const problems = memberFormProblems({
      ...filled,
      memberTypeId: "",
      groupId: "",
    });
    expect(problems.memberTypeId).toBe(requiredMessage);
    expect(problems.groupId).toBe(requiredMessage);
  });

  test.each([
    ["on the same day as", "2026-12-04", true],
    ["a day before", "2026-12-03", true],
    ["a year before", "2025-12-05", true],
    ["a day after", "2026-12-05", false],
  ])(
    "an Expiry Date %s Date Enrolled is refused: %s",
    (_, expiryDate, refused) => {
      expect(
        memberFormProblems({
          ...filled,
          dateEnrolled: "2026-12-04",
          expiryDate,
        }).expiryDate,
      ).toBe(refused ? expiryDateMessage : undefined);
    },
  );

  test("Expiry Date is not compared while Date Enrolled is empty", () => {
    expect(
      memberFormProblems({
        ...filled,
        dateEnrolled: "",
        expiryDate: "2020-01-01",
      }),
    ).toEqual({ dateEnrolled: requiredMessage });
  });

  test.each([
    ["with hyphens", "900101-01-1234", true],
    ["with a space and a hyphen", "900101 01-1234", true],
    ["in lower case", "a1234567b", true],
    ["of 32 letters and digits", "A".repeat(32), true],
    [
      "of 32 letters and digits with hyphens",
      `${"1".repeat(16)}-${"2".repeat(16)}`,
      true,
    ],
    ["of 33 letters and digits", "A".repeat(33), false],
    ["of hyphens only", "- -", false],
    ["with a dot", "900101.01", false],
    ["with a letter that is not ASCII", "Ä123", false],
    ["with a non-breaking space", "900101\u00a001", false],
  ])("an IC %s is valid: %s", (_, ic, valid) => {
    expect(memberFormProblems({ ...filled, ic }).ic).toBe(
      valid ? undefined : icMessage,
    );
  });

  test("a mobile number of 32 characters is valid, and of 33 is not", () => {
    expect(memberFormProblems({ ...filled, mobile: "1".repeat(32) })).toEqual(
      {},
    );
    expect(
      memberFormProblems({ ...filled, mobile: ` ${"1".repeat(32)} ` }),
    ).toEqual({});
    expect(memberFormProblems({ ...filled, mobile: "1".repeat(33) })).toEqual({
      mobile: mobileMessage,
    });
  });

  test.each([
    ["a plain address", "mei@example.com", true],
    ["white space around it", "  mei@example.com ", true],
    ["no @", "mei.example.com", false],
    ["@ first", "@example.com", false],
    ["@ last", "mei@", false],
    ["two @", "mei@ling@example.com", false],
    ["a space inside", "mei ling@example.com", false],
  ])("an email with %s is valid: %s", (_, email, valid) => {
    expect(memberFormProblems({ ...filled, email }).email).toBe(
      valid ? undefined : emailMessage,
    );
  });

  test.each([
    ["<", "a < b", false],
    [">", "a > b", false],
    ["neither", "Paid 30.00 & owes nothing", true],
  ])("a note with %s is valid: %s", (_, note, valid) => {
    expect(memberFormProblems({ ...filled, note }).note).toBe(
      valid ? undefined : noteMessage,
    );
  });

  test("the first problem in the order of the form takes the focus", () => {
    const problems = memberFormProblems({
      ...filled,
      note: "<",
      ic: "",
      email: "x",
      lastName: "",
    });
    expect(firstProblemField(formOrder, problems)).toBe("lastName");
    expect(
      firstProblemField(
        formOrder,
        memberFormProblems({ ...filled, email: "x", note: "<" }),
      ),
    ).toBe("email");
    expect(firstProblemField(formOrder, {})).toBeUndefined();
  });

  test("the order of the form is every field, in the order of brief 003, part 2, step 1", () => {
    expect(formOrder).toEqual(Object.keys(emptyForm("")));
  });
});

describe("valuesAfterChange", () => {
  const twelveMonths: MemberType = {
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

  test("a change that the form makes itself is checked again at once (brief 005, step 4)", () => {
    // After the first press, Expiry Date was the same day as Date Enrolled.
    const before = { ...filled, memberTypeId: "", expiryDate: "2026-12-04" };
    expect(memberFormProblems(before).expiryDate).toBe(expiryDateMessage);

    // Choosing the member type sets Expiry Date, and its message goes.
    const after = valuesAfterChange(
      before,
      "memberTypeId",
      "ADULT",
      [twelveMonths],
      { sending: false, memberTypeSetsExpiry: true },
    );
    expect(after.expiryDate).toBe("2027-12-04");
    expect(memberFormProblems(after)).toEqual({});
  });

  test("nothing changes while the form waits for an answer (brief 005, step 6)", () => {
    expect(
      valuesAfterChange(filled, "memberTypeId", "ADULT", [twelveMonths], {
        sending: true,
        memberTypeSetsExpiry: true,
      }),
    ).toBe(filled);
    expect(
      valuesAfterChange(filled, "firstName", "Ali", [], {
        sending: true,
        memberTypeSetsExpiry: true,
      }),
    ).toBe(filled);
  });

  test("a change of a text field changes that field only", () => {
    expect(
      valuesAfterChange(filled, "firstName", "Ali", [], {
        sending: false,
        memberTypeSetsExpiry: true,
      }),
    ).toEqual({
      ...filled,
      firstName: "Ali",
    });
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

describe("failureAfterCheckStop", () => {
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
      expect(failureAfterCheckStop(failure)).toBe(failure);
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
    expect(failureAfterCheckStop(failure)).toBeUndefined();
  });

  test("leaves no panel when there was none", () => {
    expect(failureAfterCheckStop(undefined)).toBeUndefined();
  });
});
