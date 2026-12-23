import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { PatronType } from "./answers";
import {
  chosenFeeLines,
  chosenMembership,
  countryChoices,
  detailsOrder,
  emptyForm,
  fieldOfFailure,
  focusAfterFailedAdd,
  formListsState,
  formOrder,
  listChoices,
  patronFormProblems,
  newPatronRequest,
  noPatronTypesMessage,
  patronUpdateRequest,
  requiredMessage,
  stateChoices,
  type PatronField,
  type PatronFormValues,
} from "./addPatronForm";

// The literal texts of brief 005, part 3, and brief 028, part 2, step 5, so
// that a change of wording fails.
const unusableMessage =
  "This patron type has no usable membership length. Tell the maintainer.";
const idNumberMessage = "The ID must have from 1 to 32 letters and digits.";
const emailMessage = "The email must be a valid email address.";
const noteMessage =
  "The note must have at most 1000 characters and must not contain < or >.";
const mobileMessage = "The mobile number must have from 1 to 32 characters.";

const filled: PatronFormValues = {
  firstName: "Mei Ling",
  lastName: "Tan",
  chineseName: "",
  patronTypeId: "M3",
  gender: "female",
  idNumber: "900101-01-1234",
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

const type = (
  id: string,
  enrolmentFee: number,
  membership: Pick<PatronType, "membershipMonths" | "newMembershipEnd"> = {
    membershipMonths: null,
    newMembershipEnd: null,
  },
): PatronType => ({
  deposit: null,
  id,
  name: id,
  enrolmentFee,
  bookLimit: null,
  loanDays: null,
  renewals: null,
  renewalDays: null,
  finePerDay: null,
  fineCap: null,
  fineCapToSet: null,
  fineStopsAtPrice: true,
  fineStopsAtPriceToSet: true,
  reservationsAllowed: null,
  pickupDays: null,
  ...membership,
});
const yearly = { membershipMonths: 12, newMembershipEnd: "2027-12-11" };
const monthly = { membershipMonths: 1, newMembershipEnd: "2027-01-10" };
/** The patron types that the form offers: M3 is the type of `filled`. */
const types = [
  type("M3", 10, yearly),
  type("MONTH", 2, monthly),
  type("ODD", 5, { membershipMonths: 3, newMembershipEnd: null }),
];

test("an empty form has Country filled in with Malaysia, and nothing else", () => {
  const form = emptyForm();
  const filledIn = ["country"];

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
    expect(patronFormProblems(filled, types)).toEqual({});
    expect(
      patronFormProblems(
        {
          ...filled,
          idNumber: " 900101-01-1234 ",
          email: "mei.ling@example.com",
          note: "Paid in cash",
          mobile: "012-345 6789 (home)",
        },
        types,
      ),
    ).toEqual({});
  });

  test("names every problem at once, each with its own message", () => {
    expect(
      patronFormProblems(
        {
          ...emptyForm(),
          firstName: "   ",
          idNumber: "9001-01!",
          email: "mei@",
          note: "<b>",
        },
        types,
      ),
    ).toEqual({
      firstName: requiredMessage,
      lastName: requiredMessage,
      patronTypeId: requiredMessage,
      gender: requiredMessage,
      idNumber: idNumberMessage,
      mobile: requiredMessage,
      email: emailMessage,
      note: noteMessage,
    });
  });

  test.each<PatronField>([
    "firstName",
    "lastName",
    "patronTypeId",
    "gender",
    "idNumber",
    "mobile",
  ])("the required field %s, when empty, is required", (field) => {
    expect(patronFormProblems({ ...filled, [field]: "" }, types)).toEqual({
      [field]: requiredMessage,
    });
  });

  test.each<PatronField>(["firstName", "lastName", "idNumber", "mobile"])(
    "the text field %s of white space only is empty, as in the backend",
    (field) => {
      expect(patronFormProblems({ ...filled, [field]: " \t " }, types)).toEqual(
        {
          [field]: requiredMessage,
        },
      );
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
    expect(patronFormProblems({ ...filled, [field]: "" }, types)).toEqual({});
  });

  test("the patron type is required while its list has not arrived (brief 005, step 5)", () => {
    // Until the list arrives, it holds only its placeholder, "".
    expect(patronFormProblems({ ...filled, patronTypeId: "" }, [])).toEqual({
      patronTypeId: requiredMessage,
    });
  });

  test("a patron type of 1 month or 1 year has no problem (brief 028, step 5)", () => {
    expect(
      patronFormProblems({ ...filled, patronTypeId: "MONTH" }, types),
    ).toEqual({});
  });

  test("a patron type without a usable membership length keeps Add patron disabled, with its line (brief 028, step 5)", () => {
    expect(
      patronFormProblems({ ...filled, patronTypeId: "ODD" }, types),
    ).toEqual({ patronTypeId: unusableMessage });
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
  ])("an ID %s is valid: %s", (_, idNumber, valid) => {
    expect(patronFormProblems({ ...filled, idNumber }, types).idNumber).toBe(
      valid ? undefined : idNumberMessage,
    );
  });

  test("a mobile number of 32 characters is valid, and of 33 is not", () => {
    expect(
      patronFormProblems({ ...filled, mobile: "1".repeat(32) }, types),
    ).toEqual({});
    expect(
      patronFormProblems({ ...filled, mobile: ` ${"1".repeat(32)} ` }, types),
    ).toEqual({});
    expect(
      patronFormProblems({ ...filled, mobile: "1".repeat(33) }, types),
    ).toEqual({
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
    expect(patronFormProblems({ ...filled, email }, types).email).toBe(
      valid ? undefined : emailMessage,
    );
  });

  test.each([
    ["<", "a < b", false],
    [">", "a > b", false],
    ["neither", "Paid 30.00 & owes nothing", true],
  ])("a note with %s is valid: %s", (_, note, valid) => {
    expect(patronFormProblems({ ...filled, note }, types).note).toBe(
      valid ? undefined : noteMessage,
    );
  });

  test("the order of the form is every field, in the order of brief 003, part 2, step 1", () => {
    expect(formOrder).toEqual(Object.keys(emptyForm()));
  });

  test("the Edit dialog has every field but the patron type (brief 028, step 6)", () => {
    expect(detailsOrder).toEqual(
      formOrder.filter((field) => field !== "patronTypeId"),
    );
  });
});

describe("newPatronRequest", () => {
  test("sends what staff typed, unchanged, and leaves out an empty optional field", () => {
    expect(newPatronRequest({ ...filled, firstName: "  Mei Ling  " })).toEqual({
      firstName: "  Mei Ling  ",
      lastName: "Tan",
      patronTypeId: "M3",
      gender: "female",
      idNumber: "900101-01-1234",
      mobile: "012-345 6789",
    });
  });

  test("the edit request is the same without the patron type (brief 028, part 3)", () => {
    const { patronTypeId, ...details } = { ...filled, note: "Paid" };
    expect(patronTypeId).toBe("M3");
    expect(patronUpdateRequest(details)).toEqual({
      firstName: "Mei Ling",
      lastName: "Tan",
      gender: "female",
      idNumber: "900101-01-1234",
      mobile: "012-345 6789",
      note: "Paid",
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
    ["patrons.invalid_patron_type", "patronTypeId"],
    ["patrons.unusable_membership_length", "patronTypeId"],
    ["patrons.invalid_gender", "gender"],
    ["patrons.invalid_id_number", "idNumber"],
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
      "ID already registered",
      {
        kind: "problem",
        status: 409,
        title: "ID already registered",
        code: "patrons.id_number_already_registered",
      },
    ],
    [
      "a field code with another status",
      {
        kind: "problem",
        status: 403,
        title: "x",
        code: "patrons.invalid_id_number",
      },
    ],
    ["a masked failure", { kind: "internal", status: 500 }],
    ["no answer", noAnswer],
  ])("%s names no field", (_, failure) => {
    expect(fieldOfFailure(failure)).toBeUndefined();
  });
});

const masked: Failure = { kind: "internal", status: 503, traceId: "t1" };
const forbidden: Failure = {
  kind: "problem",
  status: 403,
  title: "Access denied",
};
const ok = <T>(data: T): Outcome<T> => ({ ok: true, data });
const failed = <T>(failure: Failure): Outcome<T> => ({ ok: false, failure });

describe("formListsState", () => {
  test("a list with entries shows the form", () => {
    expect(formListsState(ok([type("M3", 10)]))).toEqual({
      kind: "ready",
      patronTypes: [type("M3", 10)],
    });
  });

  test("a failure of the list shows that failure", () => {
    expect(formListsState(failed(masked))).toEqual({
      kind: "failed",
      failure: masked,
    });
    expect(formListsState(failed(forbidden))).toEqual({
      kind: "failed",
      failure: forbidden,
    });
  });

  test("no patron types shows its message", () => {
    expect(formListsState(ok([]))).toEqual({
      kind: "empty",
      message: noPatronTypesMessage,
    });
    expect(noPatronTypesMessage).toBe(
      "No patron types are set up. Add one under Patron types.",
    );
  });
});

describe("chosenMembership (brief 028, part 2, step 5)", () => {
  test("is undefined while no patron type is chosen", () => {
    expect(chosenMembership(types, "")).toBeUndefined();
  });

  test("shows the backend's expiration date, as it gives it, and the length", () => {
    expect(chosenMembership(types, "M3")).toEqual({
      kind: "usable",
      line: "Membership: from today to 2027-12-11 (1 year)",
    });
    expect(chosenMembership(types, "MONTH")).toEqual({
      kind: "usable",
      line: "Membership: from today to 2027-01-10 (1 month)",
    });
  });

  test("a type without an expiration date from the backend is not usable", () => {
    expect(chosenMembership(types, "ODD")).toEqual({ kind: "unusable" });
    expect(
      chosenMembership(
        [type("M3", 0, { membershipMonths: 12, newMembershipEnd: null })],
        "M3",
      ),
    ).toEqual({ kind: "unusable" });
  });
});

describe("chosenFeeLines (brief 030, part 2, step 2)", () => {
  const types = [
    { ...type("M3", 10), deposit: 50 },
    { ...type("FREE", 0), deposit: null },
    { ...type("PAID", 10.1), deposit: 0 },
    { ...type("DEPOSIT", 0), deposit: 20 },
  ];

  test("is undefined while no patron type is chosen", () => {
    expect(chosenFeeLines(types, "")).toBeUndefined();
  });

  test("collects the fee and the deposit together when the type has a deposit", () => {
    expect(chosenFeeLines(types, "M3")).toEqual({
      fee: "Enrolment fee: 10.00",
      deposit: "Deposit: 50.00",
      collect: "Collect 60.00 from the patron.",
    });
    expect(chosenFeeLines(types, "DEPOSIT")?.collect).toBe(
      "Collect 20.00 from the patron.",
    );
  });

  test("keeps the line of brief 003 for a type without a deposit, which counts as 0", () => {
    expect(chosenFeeLines(types, "PAID")).toEqual({
      fee: "Enrolment fee: 10.10",
      deposit: "Deposit: 0.00",
      collect:
        "Collect this fee from the patron. Add patron records it as paid.",
    });
    expect(chosenFeeLines(types, "FREE")).toEqual({
      fee: "Enrolment fee: 0.00",
      deposit: "Deposit: 0.00",
      collect: undefined,
    });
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
      "ID already registered",
      {
        kind: "problem",
        status: 409,
        title: "ID already registered",
        detail: "Another patron already has this ID.",
        code: "patrons.id_number_already_registered",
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
