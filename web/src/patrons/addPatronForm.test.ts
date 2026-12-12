import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { PatronGroup, PatronType } from "./answers";
import {
  chosenFee,
  countryChoices,
  emptyForm,
  fieldOfFailure,
  focusAfterFailedAdd,
  formListsState,
  formOrder,
  listChoices,
  localDate,
  patronFormProblems,
  newPatronRequest,
  noGroupsMessage,
  noPatronTypesMessage,
  requiredMessage,
  stateChoices,
  valuesAfterChange,
  type PatronField,
  type PatronFormValues,
} from "./addPatronForm";

// The literal texts of brief 005, part 3, so that a change of wording fails.
// Brief 024, step 4, renamed the dates in the first.
const expiryDateMessage =
  "Expiration date must be a valid date later than Registration date.";
const icMessage = "The IC must have from 1 to 32 letters and digits.";
const emailMessage = "The email must be a valid email address.";
const noteMessage =
  "The note must have at most 1000 characters and must not contain < or >.";
const mobileMessage = "The mobile number must have from 1 to 32 characters.";

const filled: PatronFormValues = {
  firstName: "Mei Ling",
  lastName: "Tan",
  chineseName: "",
  dateEnrolled: "2026-12-04",
  expiryDate: "2027-12-04",
  patronTypeId: "M3",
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

test("an empty form has Registration date filled in with today's date, Country with Malaysia, and nothing else", () => {
  const form = emptyForm("2026-12-04");
  const filledIn = ["dateEnrolled", "country"];

  expect(form.dateEnrolled).toBe("2026-12-04");
  // Brief 024, step 7: State starts with "—", Country with "Malaysia".
  expect(form.state).toBe("");
  expect(form.country).toBe("Malaysia");
  expect(
    Object.entries(form).filter(([field]) => !filledIn.includes(field)),
  ).toEqual(
    Object.keys(form)
      .filter((field) => !filledIn.includes(field))
      .map((field) => [field, ""]),
  );
});

describe("the lists State and Country (brief 024, steps 6 to 8)", () => {
  test("offer exactly the values of rule 1, in its order", () => {
    expect(listChoices(stateChoices, "")).toEqual([
      "Johor",
      "Kedah",
      "Kelantan",
      "Kuala Lumpur",
      "Labuan",
      "Melaka",
      "Negeri Sembilan",
      "Pahang",
      "Perak",
      "Perlis",
      "Pulau Pinang",
      "Putrajaya",
      "Sabah",
      "Sarawak",
      "Selangor",
      "Terengganu",
    ]);
    expect(listChoices(countryChoices, "")).toEqual(["Malaysia"]);
  });

  test("a stored value in the list adds no choice", () => {
    expect(listChoices(stateChoices, "Selangor")).toBe(stateChoices);
    expect(listChoices(countryChoices, "Malaysia")).toBe(countryChoices);
  });

  test("a stored value outside the list comes first, as it is written", () => {
    expect(listChoices(stateChoices, "Selangor Darul Ehsan")).toEqual([
      "Selangor Darul Ehsan",
      ...stateChoices,
    ]);
    expect(listChoices(countryChoices, "Singapore")).toEqual([
      "Singapore",
      "Malaysia",
    ]);
    // The spelling is the stored one: a different case is another value.
    expect(listChoices(countryChoices, "MALAYSIA")[0]).toBe("MALAYSIA");
  });

  test("a new patron is sent with Malaysia and without a state, unless staff choose otherwise", () => {
    const request = newPatronRequest({ ...filled, country: "Malaysia" });
    expect(request.country).toBe("Malaysia");
    expect(request).not.toHaveProperty("state");

    const noCountry = newPatronRequest({
      ...filled,
      state: "Johor",
      country: "",
    });
    expect(noCountry.state).toBe("Johor");
    expect(noCountry).not.toHaveProperty("country");
  });
});

describe("patronFormProblems", () => {
  test("a form filled in as staff do has no problem", () => {
    expect(patronFormProblems(filled)).toEqual({});
    expect(
      patronFormProblems({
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
      patronFormProblems({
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
      patronTypeId: requiredMessage,
      groupId: requiredMessage,
      gender: requiredMessage,
      ic: icMessage,
      mobile: requiredMessage,
      email: emailMessage,
      note: noteMessage,
    });
  });

  test.each<PatronField>([
    "firstName",
    "lastName",
    "dateEnrolled",
    "expiryDate",
    "patronTypeId",
    "groupId",
    "gender",
    "ic",
    "mobile",
  ])("the required field %s, when empty, is required", (field) => {
    expect(patronFormProblems({ ...filled, [field]: "" })).toEqual({
      [field]: requiredMessage,
    });
  });

  test.each<PatronField>(["firstName", "lastName", "ic", "mobile"])(
    "the text field %s of white space only is empty, as in the backend",
    (field) => {
      expect(patronFormProblems({ ...filled, [field]: " \t " })).toEqual({
        [field]: requiredMessage,
      });
    },
  );

  test.each<PatronField>([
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
    expect(patronFormProblems({ ...filled, [field]: "" })).toEqual({});
  });

  test("the patron type and the group are required while their lists have not arrived (brief 005, step 5)", () => {
    // Until the lists arrive, the two lists hold only their placeholder, "".
    const problems = patronFormProblems({
      ...filled,
      patronTypeId: "",
      groupId: "",
    });
    expect(problems.patronTypeId).toBe(requiredMessage);
    expect(problems.groupId).toBe(requiredMessage);
  });

  test.each([
    ["on the same day as", "2026-12-04", true],
    ["a day before", "2026-12-03", true],
    ["a year before", "2025-12-05", true],
    ["a day after", "2026-12-05", false],
  ])(
    "an Expiration date %s Registration date is refused: %s",
    (_, expiryDate, refused) => {
      expect(
        patronFormProblems({
          ...filled,
          dateEnrolled: "2026-12-04",
          expiryDate,
        }).expiryDate,
      ).toBe(refused ? expiryDateMessage : undefined);
    },
  );

  test("Expiration date is not compared while Registration date is empty", () => {
    expect(
      patronFormProblems({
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
    expect(patronFormProblems({ ...filled, ic }).ic).toBe(
      valid ? undefined : icMessage,
    );
  });

  test("a mobile number of 32 characters is valid, and of 33 is not", () => {
    expect(patronFormProblems({ ...filled, mobile: "1".repeat(32) })).toEqual(
      {},
    );
    expect(
      patronFormProblems({ ...filled, mobile: ` ${"1".repeat(32)} ` }),
    ).toEqual({});
    expect(patronFormProblems({ ...filled, mobile: "1".repeat(33) })).toEqual({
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
    expect(patronFormProblems({ ...filled, email }).email).toBe(
      valid ? undefined : emailMessage,
    );
  });

  test.each([
    ["<", "a < b", false],
    [">", "a > b", false],
    ["neither", "Paid 30.00 & owes nothing", true],
  ])("a note with %s is valid: %s", (_, note, valid) => {
    expect(patronFormProblems({ ...filled, note }).note).toBe(
      valid ? undefined : noteMessage,
    );
  });

  test("the order of the form is every field, in the order of brief 003, part 2, step 1", () => {
    expect(formOrder).toEqual(Object.keys(emptyForm("")));
  });
});

describe("valuesAfterChange", () => {
  const twelveMonths: PatronType = {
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

  test("a change that the form makes itself is checked again at once (FE-007)", () => {
    // Staff had typed an Expiry date on the same day as Date enrolled.
    const before = { ...filled, patronTypeId: "", expiryDate: "2026-12-04" };
    expect(patronFormProblems(before).expiryDate).toBe(expiryDateMessage);

    // Choosing the patron type sets Expiry date, and its message goes.
    const after = valuesAfterChange(
      before,
      "patronTypeId",
      "ADULT",
      [twelveMonths],
      { sending: false, patronTypeSetsExpiry: true },
    );
    expect(after.expiryDate).toBe("2027-12-04");
    expect(patronFormProblems(after)).toEqual({});
  });

  test("nothing changes while the form waits for an answer (brief 005, step 6)", () => {
    expect(
      valuesAfterChange(filled, "patronTypeId", "ADULT", [twelveMonths], {
        sending: true,
        patronTypeSetsExpiry: true,
      }),
    ).toBe(filled);
    expect(
      valuesAfterChange(filled, "firstName", "Ali", [], {
        sending: true,
        patronTypeSetsExpiry: true,
      }),
    ).toBe(filled);
  });

  test("a change of a text field changes that field only", () => {
    expect(
      valuesAfterChange(filled, "firstName", "Ali", [], {
        sending: false,
        patronTypeSetsExpiry: true,
      }),
    ).toEqual({
      ...filled,
      firstName: "Ali",
    });
  });
});

describe("newPatronRequest", () => {
  test("sends what staff typed, unchanged, and leaves out an empty optional field", () => {
    expect(newPatronRequest({ ...filled, firstName: "  Mei Ling  " })).toEqual({
      firstName: "  Mei Ling  ",
      lastName: "Tan",
      dateEnrolled: "2026-12-04",
      expiryDate: "2027-12-04",
      patronTypeId: "M3",
      groupId: "FAMILY",
      gender: "female",
      ic: "900101-01-1234",
      mobile: "012-345 6789",
    });
  });

  test("sends every optional field that holds a value", () => {
    const request = newPatronRequest({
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

  test.each<[string, PatronField]>([
    ["patrons.invalid_first_name", "firstName"],
    ["patrons.invalid_last_name", "lastName"],
    ["patrons.invalid_chinese_name", "chineseName"],
    ["patrons.invalid_date_enrolled", "dateEnrolled"],
    ["patrons.invalid_expiry_date", "expiryDate"],
    ["patrons.invalid_patron_type", "patronTypeId"],
    ["patrons.invalid_group", "groupId"],
    ["patrons.invalid_gender", "gender"],
    ["patrons.invalid_ic", "ic"],
    ["patrons.invalid_mobile", "mobile"],
    ["patrons.invalid_email", "email"],
    ["patrons.invalid_address", "addressLine1"],
    ["patrons.invalid_note", "note"],
  ])("%s names %s", (code, field) => {
    expect(fieldOfFailure(invalid(code))).toBe(field);
  });

  test.each<[string, Failure]>([
    ["the invalid request", invalid("patrons.invalid_request")],
    ["an unknown code", invalid("patrons.something_else")],
    ["a code of Object.prototype", invalid("toString")],
    [
      "IC already registered",
      {
        kind: "problem",
        status: 409,
        title: "IC already registered",
        code: "patrons.ic_already_registered",
      },
    ],
    [
      "a field code with another status",
      {
        kind: "problem",
        status: 403,
        title: "x",
        code: "patrons.invalid_ic",
      },
    ],
    ["a masked failure", { kind: "internal", status: 500 }],
    ["no answer", noAnswer],
  ])("%s names no field", (_, failure) => {
    expect(fieldOfFailure(failure)).toBeUndefined();
  });
});

const type = (id: string, enrolmentFee: number): PatronType => ({
  id,
  name: id,
  enrolmentFee,
  membershipMonths: null,
  bookLimit: null,
  loanDays: null,
  renewals: null,
  renewalDays: null,
  finePerDay: null,
  reservationsAllowed: null,
  pickupDays: null,
});
const group: PatronGroup = { id: "FAMILY", name: "Family" };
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
      patronTypes: [type("M3", 10)],
      groups: [group],
    });
  });

  test("a failure of the patron types shows that failure", () => {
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

  test("when both fail, the patron types' failure shows", () => {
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

  test("no patron types shows its message", () => {
    expect(formListsState(ok([]), ok([group]))).toEqual({
      kind: "empty",
      message: "No patron types are set up in Koha. Ask the maintainer.",
    });
  });

  test("no groups shows its message", () => {
    expect(formListsState(ok([type("M3", 0)]), ok([]))).toEqual({
      kind: "empty",
      message: noGroupsMessage,
    });
  });

  test("when both are empty, the patron types' message shows", () => {
    expect(formListsState(ok([]), ok([]))).toEqual({
      kind: "empty",
      message: noPatronTypesMessage,
    });
  });
});

describe("chosenFee", () => {
  const types = [type("M3", 10), type("FREE", 0)];

  test("is undefined while no patron type is chosen", () => {
    expect(chosenFee(types, "")).toBeUndefined();
  });

  test("is the fee of the chosen patron type", () => {
    expect(chosenFee(types, "M3")).toBe(10);
    expect(chosenFee(types, "FREE")).toBe(0);
  });
});

describe("focusAfterFailedAdd", () => {
  test.each<[string, PatronField]>([
    ["patrons.invalid_first_name", "firstName"],
    ["patrons.invalid_note", "note"],
    ["patrons.invalid_address", "addressLine1"],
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
        detail: "Another patron already has this IC.",
        code: "patrons.ic_already_registered",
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
        code: "patrons.invalid_request",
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
