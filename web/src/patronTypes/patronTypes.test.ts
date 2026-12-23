import { describe, expect, test } from "vitest";
import type { Failure } from "@/api/failure";
import type { PatronType } from "@/patrons/answers";
import {
  addFields,
  changeFieldsOf,
  emptyAddValues,
  fieldOfFailure,
  fineCapNotice,
  limitFields,
  limitsOf,
  limitValuesOf,
  patronTypeProblems,
  newPatronTypeOf,
  scaledValue,
  shownAmount,
  shownCount,
  shownFineCap,
  shownMembership,
} from "./patronTypes";

const threeBook: PatronType = {
  id: "3BOOKMEMBE",
  name: "3-book patron",
  enrolmentFee: 10,
  membershipMonths: 12,
  bookLimit: 3,
  loanDays: 21,
  renewals: 0,
  renewalDays: 14,
  finePerDay: 0.5,
  fineCap: 16.67,
  fineCapToSet: 16.67,
  fineStopsAtPrice: false,
  fineStopsAtPriceToSet: false,
  reservationsAllowed: 5,
  pickupDays: 3,
  newMembershipEnd: "2027-12-11",
  deposit: 50,
};

const notSetType: PatronType = {
  id: "M5",
  name: "5-book patron",
  enrolmentFee: 20,
  membershipMonths: null,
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
  newMembershipEnd: null,
  deposit: null,
};

test.each([
  [0, "0.00"],
  [10, "10.00"],
  [0.5, "0.50"],
  [10.25, "10.25"],
  [9999.99, "9999.99"],
])("the amount %d is shown as %s", (value, shown) => {
  expect(shownAmount(value)).toBe(shown);
});

test("a value that Koha does not hold is shown as Not set", () => {
  expect(shownAmount(null)).toBe("Not set");
  expect(shownCount(null)).toBe("Not set");
});

test.each([
  [1, "1 month"],
  [12, "1 year"],
  [3, "Not usable"],
  [24, "Not usable"],
  [null, "Not usable"],
])(
  "the membership length %s is shown as %s (brief 028, step 2)",
  (months, shown) => {
    expect(shownMembership(months)).toBe(shown);
  },
);

test("a whole number is shown as it is, 0 included", () => {
  expect(shownCount(0)).toBe("0");
  expect(shownCount(21)).toBe("21");
});

test.each([
  [20, "20.00"],
  [16.67, "16.67"],
  [null, "None"],
])("the fine cap %s is shown as %s (brief 051, step 1)", (fineCap, shown) => {
  expect(shownFineCap(fineCap)).toBe(shown);
});

describe("the line of a fine cap that is not up to date (brief 051, step 2)", () => {
  test.each([
    [16.67, 16.67],
    [20, 20.0],
    [null, null],
  ])(
    "Koha's cap %s and the cap to set %s are the same: no line",
    (fineCap, fineCapToSet) => {
      expect(fineCapNotice({ ...threeBook, fineCap, fineCapToSet })).toBe(
        undefined,
      );
    },
  );

  test.each([
    [null, 16.67, "Change and save to set 16.67"],
    [25, 20, "Change and save to set 20.00"],
    [16.66, 16.67, "Change and save to set 16.67"],
    [20, null, "Change and save to remove"],
  ])(
    "Koha's cap %s and the cap to set %s differ: %s",
    (fineCap, fineCapToSet, line) => {
      expect(fineCapNotice({ ...threeBook, fineCap, fineCapToSet })).toBe(line);
    },
  );

  test.each([
    [true, "Change and save to stop fines at the book's price"],
    [false, "Change and save to stop fines at the cap"],
  ])(
    "the cap is up to date but the price limit to set %s differs from Koha's: %s",
    (fineStopsAtPriceToSet, line) => {
      expect(
        fineCapNotice({
          ...threeBook,
          fineStopsAtPrice: !fineStopsAtPriceToSet,
          fineStopsAtPriceToSet,
        }),
      ).toBe(line);
    },
  );

  test.each([true, false])(
    "the cap and the price limit %s are both up to date: no line",
    (stops) => {
      expect(
        fineCapNotice({
          ...threeBook,
          fineStopsAtPrice: stops,
          fineStopsAtPriceToSet: stops,
        }),
      ).toBe(undefined);
    },
  );

  test("a cap that is not up to date shows only its own line, also when the price limit differs", () => {
    expect(
      fineCapNotice({
        ...threeBook,
        fineCap: null,
        fineStopsAtPrice: true,
        fineStopsAtPriceToSet: false,
      }),
    ).toBe("Change and save to set 16.67");
    expect(
      fineCapNotice({
        ...notSetType,
        fineCap: 20,
        fineStopsAtPrice: false,
        fineStopsAtPriceToSet: true,
      }),
    ).toBe("Change and save to remove");
  });
});

const required = "This field is required.";
const messages = {
  bookLimit: "The book limit must be a whole number from 0 to 99.",
  enrolmentFee:
    "The enrolment fee must be an amount from 0 to 9999.99, with at most two decimal places.",
  deposit: "The deposit must be a whole amount from 0 to 99999.",
  loanDays: "The loan days must be a whole number from 0 to 365.",
  renewals: "The renewals must be a whole number from 0 to 99.",
  renewalDays: "The renewal days must be a whole number from 0 to 365.",
  finePerDay:
    "The fine per day must be an amount from 0 to 999.99, with at most two decimal places.",
  reservationsAllowed: "The reservations must be a whole number from 0 to 99.",
  pickupDays: "The pickup days must be a whole number from 0 to 99.",
};

const filledAdd = {
  name: "3-book patron",
  bookLimit: "3",
  enrolmentFee: "10",
  deposit: "50",
  membershipMonths: "12",
  loanDays: "21",
  renewals: "0",
  renewalDays: "14",
  finePerDay: "0.5",
  reservationsAllowed: "5",
  pickupDays: "3",
};

describe("patronTypeProblems", () => {
  test("a form filled in with valid values has no problem", () => {
    expect(patronTypeProblems(addFields, filledAdd)).toEqual({});
    expect(patronTypeProblems(limitFields, limitValuesOf(threeBook))).toEqual(
      {},
    );
  });

  test("names every problem at once, in the fields of the form only", () => {
    expect(
      patronTypeProblems(addFields, {
        ...emptyAddValues(),
        name: "   ",
        bookLimit: "100",
        loanDays: "21",
        finePerDay: "1.005",
        pickupDays: "-1",
      }),
    ).toEqual({
      name: required,
      bookLimit: messages.bookLimit,
      enrolmentFee: required,
      deposit: required,
      membershipMonths: required,
      renewals: required,
      renewalDays: required,
      finePerDay: messages.finePerDay,
      reservationsAllowed: required,
      pickupDays: messages.pickupDays,
    });
    expect(
      patronTypeProblems(limitFields, {
        ...limitValuesOf(threeBook),
        loanDays: "-1",
        renewals: "",
        reservationsAllowed: "",
      }),
    ).toEqual({
      loanDays: messages.loanDays,
      renewals: required,
      reservationsAllowed: required,
    });
  });

  test.each(["1", "12"])(
    "Membership, a list, accepts its choice %s (brief 028, step 3)",
    (months) => {
      expect(
        patronTypeProblems(addFields, {
          ...filledAdd,
          membershipMonths: months,
        }),
      ).toEqual({});
    },
  );

  test("a number field that the browser does not read as a number has the value '', so it is required", () => {
    // The browser gives a number input the value "" when its content is not a
    // number, such as "1e" or "abc".
    expect(
      patronTypeProblems(limitFields, {
        ...limitValuesOf(threeBook),
        renewals: "",
      }),
    ).toEqual({ renewals: required });
  });

  // Each range of brief 004, part 3, at its two ends and just beyond them.
  test.each<[keyof typeof messages, string, string, string, string]>([
    ["bookLimit", "0", "99", "-1", "100"],
    ["loanDays", "0", "365", "-1", "366"],
    ["renewals", "0", "99", "-1", "100"],
    ["renewalDays", "0", "365", "-1", "366"],
    ["enrolmentFee", "0", "9999.99", "-0.01", "10000"],
    ["deposit", "0", "99999", "-1", "100000"],
    ["finePerDay", "0", "999.99", "-0.01", "1000"],
    ["reservationsAllowed", "0", "99", "-1", "100"],
    ["pickupDays", "0", "99", "-1", "100"],
  ])(
    "%s accepts %s and %s, and refuses %s and %s",
    (field, lowest, highest, belowRange, aboveRange) => {
      const check = (value: string) =>
        patronTypeProblems(addFields, { ...filledAdd, [field]: value })[field];
      expect(check(lowest)).toBeUndefined();
      expect(check(highest)).toBeUndefined();
      expect(check(belowRange)).toBe(messages[field]);
      expect(check(aboveRange)).toBe(messages[field]);
    },
  );

  test.each([
    ["3", true],
    ["3.0", true],
    ["3e0", true],
    ["30e-1", true],
    ["0.3e1", true],
    ["3.5", false],
    ["0.5", false],
  ])("a whole number is judged by value: %s is whole: %s", (text, whole) => {
    expect(
      patronTypeProblems(limitFields, {
        ...limitValuesOf(threeBook),
        loanDays: text,
      }).loanDays,
    ).toBe(whole ? undefined : messages.loanDays);
  });

  test.each([
    ["1.15", true],
    ["0.07", true],
    ["10.50", true],
    ["10.500", true],
    ["1e2", true],
    ["5e-2", true],
    [".5", true],
    ["1.005", false],
    ["0.001", false],
    ["5e-3", false],
  ])(
    "an amount has at most two decimal places, judged on the text: %s is valid: %s",
    (text, valid) => {
      expect(
        patronTypeProblems(addFields, { ...filledAdd, finePerDay: text })
          .finePerDay,
      ).toBe(valid ? undefined : messages.finePerDay);
    },
  );

  test.each([
    ["1.15", true],
    ["1.005", false],
  ])(
    "an enrolment fee has at most two decimal places: %s is valid: %s",
    (text, valid) => {
      expect(
        patronTypeProblems(addFields, { ...filledAdd, enrolmentFee: text })
          .enrolmentFee,
      ).toBe(valid ? undefined : messages.enrolmentFee);
    },
  );
});

test.each([
  ["50", true],
  ["50.0", true],
  ["50.5", false],
])(
  "a deposit is a whole amount (brief 030, step 1): %s is valid: %s",
  (text, valid) => {
    expect(
      patronTypeProblems(addFields, { ...filledAdd, deposit: text }).deposit,
    ).toBe(valid ? undefined : messages.deposit);
  },
);

test("the answer patron_types.invalid_deposit names the field Deposit", () => {
  expect(
    fieldOfFailure(
      {
        kind: "problem",
        status: 400,
        title: "Invalid deposit",
        code: "patron_types.invalid_deposit",
      },
      addFields,
    ),
  ).toBe("deposit");
});

describe("scaledValue", () => {
  test("reads the exact value, never with floating-point arithmetic", () => {
    // 1.15 × 100 is 114.99999999999999 in floating point.
    expect(scaledValue("1.15", 2)).toBe(115n);
    expect(scaledValue("0.07", 2)).toBe(7n);
    expect(scaledValue("9999.99", 2)).toBe(999999n);
    expect(scaledValue("-0", 0)).toBe(0n);
    expect(scaledValue("0e5", 0)).toBe(0n);
    expect(scaledValue("-12", 0)).toBe(-12n);
  });

  test("a value with more decimal places than asked is not whole", () => {
    expect(scaledValue("1.005", 2)).toBeUndefined();
    expect(scaledValue("0.5", 0)).toBeUndefined();
  });

  test("a value far beyond every range, or text that is not a number, has no value", () => {
    expect(scaledValue("1e13", 0)).toBeUndefined();
    expect(scaledValue("1e99999999999", 0)).toBeUndefined();
    expect(scaledValue("1e-99999999999", 0)).toBeUndefined();
    expect(scaledValue("", 0)).toBeUndefined();
    expect(scaledValue(".", 0)).toBeUndefined();
    expect(scaledValue("abc", 0)).toBeUndefined();
  });
});

const problem = (code: string | undefined, status = 400): Failure => ({
  kind: "problem",
  status,
  title: "A title",
  ...(code === undefined ? {} : { code }),
});

test.each([
  ["patron_types.invalid_name", "name"],
  ["patron_types.invalid_book_limit", "bookLimit"],
  ["patron_types.invalid_enrolment_fee", "enrolmentFee"],
  ["patron_types.invalid_membership_months", "membershipMonths"],
  ["patron_types.invalid_loan_days", "loanDays"],
  ["patron_types.invalid_renewals", "renewals"],
  ["patron_types.invalid_renewal_days", "renewalDays"],
  ["patron_types.invalid_fine_per_day", "finePerDay"],
  ["patron_types.invalid_reservations", "reservationsAllowed"],
  ["patron_types.invalid_pickup_days", "pickupDays"],
])("in the Add form, %s names the field %s", (code, field) => {
  expect(fieldOfFailure(problem(code), addFields)).toBe(field);
});

test("in the Add form, the 409 patron_types.name_taken names the name", () => {
  expect(
    fieldOfFailure(problem("patron_types.name_taken", 409), addFields),
  ).toBe("name");
});

test.each([
  ["patron_types.invalid_book_limit", "bookLimit"],
  ["patron_types.invalid_loan_days", "loanDays"],
  ["patron_types.invalid_renewals", "renewals"],
  ["patron_types.invalid_renewal_days", "renewalDays"],
  ["patron_types.invalid_fine_per_day", "finePerDay"],
  ["patron_types.invalid_reservations", "reservationsAllowed"],
  ["patron_types.invalid_pickup_days", "pickupDays"],
])("in the Change form, %s names the field %s", (code, field) => {
  expect(fieldOfFailure(problem(code), limitFields)).toBe(field);
});

test("the 409 patron_types.fine_fixed names Fine per day only while the form has it (brief 028, step 4)", () => {
  const fineFixed = problem("patron_types.fine_fixed", 409);
  expect(fieldOfFailure(fineFixed, changeFieldsOf(notSetType))).toBe(
    "finePerDay",
  );
  expect(fieldOfFailure(fineFixed, changeFieldsOf(threeBook))).toBe(undefined);
});

test.each([
  ["patron_types.invalid_request", addFields],
  ["patron_types.not_found", limitFields],
  ["toString", addFields],
  ["patron_types.invalid_name", limitFields],
  ["patron_types.invalid_enrolment_fee", limitFields],
  [undefined, addFields],
])("%s names no field of the form", (code, fields) => {
  expect(fieldOfFailure(problem(code), fields)).toBe(undefined);
});

test("a server failure and no answer name no field", () => {
  expect(fieldOfFailure({ kind: "internal", status: 503 }, addFields)).toBe(
    undefined,
  );
  expect(fieldOfFailure({ kind: "no-answer" }, limitFields)).toBe(undefined);
});

test("the Change form opens with the type's present limits", () => {
  expect(limitValuesOf(threeBook)).toEqual({
    bookLimit: "3",
    loanDays: "21",
    renewals: "0",
    renewalDays: "14",
    finePerDay: "0.5",
    reservationsAllowed: "5",
    pickupDays: "3",
  });
});

describe("Fine per day in the Change form (brief 028, step 4)", () => {
  test("a fine that is set is not a field", () => {
    expect(changeFieldsOf(threeBook)).toEqual([
      "bookLimit",
      "loanDays",
      "renewals",
      "renewalDays",
      "reservationsAllowed",
      "pickupDays",
    ]);
  });

  test("a fine that is Not set is a field, empty and required", () => {
    const fields = changeFieldsOf(notSetType);
    expect(fields).toEqual(limitFields);
    expect(
      patronTypeProblems(fields, {
        ...limitValuesOf(notSetType),
        bookLimit: "3",
        loanDays: "21",
        renewals: "0",
        renewalDays: "14",
        reservationsAllowed: "5",
        pickupDays: "3",
      }),
    ).toEqual({ finePerDay: required });
  });

  test("a fine that is set is sent as the type has it", () => {
    expect(
      limitsOf({ ...limitValuesOf(threeBook), bookLimit: "4" }),
    ).toMatchObject({ bookLimit: 4, finePerDay: 0.5 });
  });
});

test("a limit that is Not set is empty in the Change form", () => {
  expect(limitValuesOf(notSetType)).toEqual({
    bookLimit: "",
    loanDays: "",
    renewals: "",
    renewalDays: "",
    finePerDay: "",
    reservationsAllowed: "",
    pickupDays: "",
  });
});

test("the Add form sends the name as typed and each number as a JSON number", () => {
  const body = newPatronTypeOf({
    name: "  3-book patron  ",
    bookLimit: "3",
    enrolmentFee: "10.50",
    deposit: "50",
    membershipMonths: "12",
    loanDays: "21",
    renewals: "0",
    renewalDays: "14",
    finePerDay: "1e-1",
    reservationsAllowed: "0",
    pickupDays: "3",
  });
  expect(JSON.stringify(body)).toBe(
    '{"name":"  3-book patron  ","bookLimit":3,"enrolmentFee":10.5,"membershipMonths":12,"loanDays":21,"renewals":0,"renewalDays":14,"finePerDay":0.1,"reservationsAllowed":0,"pickupDays":3,"deposit":50}',
  );
});

test.each([
  ["1", 1],
  ["12", 12],
])(
  "the Add form sends the Membership choice %s as %d (brief 028, rule 7)",
  (choice, months) => {
    expect(
      newPatronTypeOf({ ...filledAdd, membershipMonths: choice })
        .membershipMonths,
    ).toBe(months);
  },
);

describe("a book limit of 0 (brief 004, decision of 2026-12-22)", () => {
  const zeroBook: PatronType = {
    ...threeBook,
    bookLimit: 0,
    fineCap: null,
    fineCapToSet: null,
    fineStopsAtPrice: true,
    fineStopsAtPriceToSet: true,
  };

  test("the Add form accepts 0 and sends it as 0", () => {
    const values = { ...filledAdd, bookLimit: "0" };
    expect(patronTypeProblems(addFields, values)).toEqual({});
    expect(newPatronTypeOf(values).bookLimit).toBe(0);
  });

  test("the Change form opens with 0, not empty, accepts it, and sends it as 0", () => {
    const values = limitValuesOf(zeroBook);
    expect(values.bookLimit).toBe("0");
    expect(patronTypeProblems(changeFieldsOf(zeroBook), values)).toEqual({});
    expect(limitsOf(values).bookLimit).toBe(0);
  });

  test.each(["-1", "100", "1.5"])(
    "both forms refuse %s with the message of the backend",
    (text) => {
      expect(
        patronTypeProblems(addFields, { ...filledAdd, bookLimit: text })
          .bookLimit,
      ).toBe("The book limit must be a whole number from 0 to 99.");
      expect(
        patronTypeProblems(limitFields, {
          ...limitValuesOf(threeBook),
          bookLimit: text,
        }).bookLimit,
      ).toBe("The book limit must be a whole number from 0 to 99.");
    },
  );

  test("the table shows 0, and the fine cap column shows None without a yellow line", () => {
    expect(shownCount(zeroBook.bookLimit)).toBe("0");
    expect(shownFineCap(zeroBook.fineCap)).toBe("None");
    expect(fineCapNotice(zeroBook)).toBeUndefined();
  });
});

describe("0 loan days, renewal days, and pickup days (briefs 004 and 023, decision of 2026-12-23)", () => {
  const zeroDays: PatronType = {
    ...threeBook,
    loanDays: 0,
    renewalDays: 0,
    pickupDays: 0,
  };

  test("the Add form accepts 0 and sends it as 0", () => {
    const values = {
      ...filledAdd,
      loanDays: "0",
      renewalDays: "0",
      pickupDays: "0",
    };
    expect(patronTypeProblems(addFields, values)).toEqual({});
    expect(newPatronTypeOf(values)).toMatchObject({
      loanDays: 0,
      renewalDays: 0,
      pickupDays: 0,
    });
  });

  test("the Change form opens with 0, not empty, accepts it, and sends it as 0", () => {
    const values = limitValuesOf(zeroDays);
    expect(values).toMatchObject({
      loanDays: "0",
      renewalDays: "0",
      pickupDays: "0",
    });
    expect(patronTypeProblems(changeFieldsOf(zeroDays), values)).toEqual({});
    expect(limitsOf(values)).toMatchObject({
      loanDays: 0,
      renewalDays: 0,
      pickupDays: 0,
    });
  });

  test("the Change form refuses -1 with the messages of the backend", () => {
    expect(
      patronTypeProblems(limitFields, {
        ...limitValuesOf(threeBook),
        loanDays: "-1",
        renewalDays: "-1",
        pickupDays: "-1",
      }),
    ).toEqual({
      loanDays: "The loan days must be a whole number from 0 to 365.",
      renewalDays: "The renewal days must be a whole number from 0 to 365.",
      pickupDays: "The pickup days must be a whole number from 0 to 99.",
    });
  });

  test("the table shows 0, not Not set", () => {
    expect(shownCount(zeroDays.loanDays)).toBe("0");
    expect(shownCount(zeroDays.renewalDays)).toBe("0");
    expect(shownCount(zeroDays.pickupDays)).toBe("0");
  });
});

test("the Add form sends a value out of range as it is: the backend judges it", () => {
  const body = newPatronTypeOf({
    ...emptyAddValues(),
    name: "x",
    bookLimit: "100",
    enrolmentFee: "-0.01",
    loanDays: "400",
    renewals: "-1",
    renewalDays: "-1",
    finePerDay: "1.005",
  });
  expect(body).toMatchObject({
    bookLimit: 100,
    enrolmentFee: -0.01,
    loanDays: 400,
    renewals: -1,
    renewalDays: -1,
    finePerDay: 1.005,
  });
});

test("the Change form sends exactly the seven limits", () => {
  expect(
    JSON.stringify(
      limitsOf({
        bookLimit: "5",
        loanDays: "7",
        renewals: "2",
        renewalDays: "7",
        finePerDay: "0.25",
        reservationsAllowed: "5",
        pickupDays: "3",
      }),
    ),
  ).toBe(
    '{"bookLimit":5,"loanDays":7,"renewals":2,"renewalDays":7,"finePerDay":0.25,"reservationsAllowed":5,"pickupDays":3}',
  );
});
