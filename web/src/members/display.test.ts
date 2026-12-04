import { describe, expect, test } from "vitest";
import type { MemberRecord } from "./answers";
import {
  dash,
  enrolmentFeeLine,
  formatCardNumber,
  formatFee,
  recordRows,
} from "./display";

describe("formatCardNumber", () => {
  test.each([
    ["1", "0001"],
    ["123", "0123"],
    ["0123", "0123"],
    ["1234", "1234"],
    ["12345", "12345"],
  ])("shows %s as %s", (cardNumber, shown) => {
    expect(formatCardNumber(cardNumber)).toBe(shown);
  });

  test.each(["A12", "12-3", " 12", "１２"])(
    "shows %s, which is not digits only, unchanged",
    (cardNumber) => {
      expect(formatCardNumber(cardNumber)).toBe(cardNumber);
    },
  );
});

describe("the enrolment fee", () => {
  test.each([
    [0, "0.00"],
    [30, "30.00"],
    [10.5, "10.50"],
    [0.25, "0.25"],
  ])("shows %s as %s", (fee, shown) => {
    expect(formatFee(fee)).toBe(shown);
  });

  test("a payment that was recorded ends the line with recorded as paid", () => {
    expect(enrolmentFeeLine(30, "recorded")).toBe(
      "Enrolment fee: 30.00, recorded as paid",
    );
  });

  test("a member type without a fee shows the fee alone", () => {
    expect(enrolmentFeeLine(0, "none")).toBe("Enrolment fee: 0.00");
  });

  test("a payment that was not confirmed shows the fee alone", () => {
    expect(enrolmentFeeLine(30, "not_confirmed")).toBe("Enrolment fee: 30.00");
  });
});

const fullRecord: MemberRecord = {
  id: "42",
  cardNumber: "123",
  firstName: "Mei Ling",
  lastName: "Tan",
  chineseName: "陈美玲",
  dateEnrolled: "2026-12-04",
  expiryDate: "2027-12-04",
  memberTypeId: "M3",
  groupId: "FAMILY",
  gender: "female",
  ic: "900101011234",
  mobile: "012-345 6789",
  email: "meiling@example.com",
  addressLine1: "12 Jalan Example",
  addressLine2: "Taman Example",
  city: "Kuala Lumpur",
  state: "Wilayah Persekutuan",
  postcode: "50000",
  country: "Malaysia",
  note: "Prefers a phone call.\nSecond line.",
};

const emptyRecord: MemberRecord = {
  id: "43",
  cardNumber: null,
  firstName: null,
  lastName: null,
  chineseName: null,
  dateEnrolled: null,
  expiryDate: null,
  memberTypeId: null,
  groupId: null,
  gender: null,
  ic: null,
  mobile: null,
  email: null,
  addressLine1: null,
  addressLine2: null,
  city: null,
  state: null,
  postcode: null,
  country: null,
  note: null,
};

const memberTypes = [{ id: "M3", name: "3-book member", enrolmentFee: 10 }].map(
  (type) => ({
    ...type,
    membershipMonths: null,
    bookLimit: null,
    loanDays: null,
    renewals: null,
    renewalDays: null,
    finePerDay: null,
  }),
);
const groups = [{ id: "FAMILY", name: "Family" }];

describe("recordRows", () => {
  test("shows every row in the order of the brief, with the names from the lists", () => {
    expect(recordRows(fullRecord, { memberTypes, groups })).toEqual([
      { label: "Card Number", lines: ["0123"] },
      { label: "First name", lines: ["Mei Ling"] },
      { label: "Last name", lines: ["Tan"] },
      { label: "Chinese name", lines: ["陈美玲"] },
      { label: "Date Enrolled", lines: ["2026-12-04"] },
      { label: "Expiry Date", lines: ["2027-12-04"] },
      { label: "Member type", lines: ["3-book member"] },
      { label: "Group", lines: ["Family"] },
      { label: "Gender", lines: ["Female"] },
      { label: "IC", lines: ["900101011234"] },
      { label: "Mobile", lines: ["012-345 6789"] },
      { label: "Email", lines: ["meiling@example.com"] },
      {
        label: "Address",
        lines: [
          "12 Jalan Example",
          "Taman Example",
          "Kuala Lumpur",
          "Wilayah Persekutuan",
          "50000",
          "Malaysia",
        ],
      },
      { label: "Note", lines: ["Prefers a phone call.\nSecond line."] },
    ]);
  });

  test("shows a dash for every value that Koha does not hold, and one dash for the address", () => {
    const rows = recordRows(emptyRecord, { memberTypes, groups });

    expect(rows.map((row) => row.lines)).toEqual(
      Array.from({ length: 14 }, () => [dash]),
    );
  });

  test("the address holds only the parts that Koha holds, in the order of the form", () => {
    const rows = recordRows(
      { ...emptyRecord, addressLine2: "Taman Example", postcode: "50000" },
      {},
    );

    expect(rows.find((row) => row.label === "Address")?.lines).toEqual([
      "Taman Example",
      "50000",
    ]);
  });

  test("shows Male for male", () => {
    const rows = recordRows({ ...fullRecord, gender: "male" }, {});

    expect(rows.find((row) => row.label === "Gender")?.lines).toEqual(["Male"]);
  });

  test("shows a code that is in neither list as it is", () => {
    const rows = recordRows(
      { ...fullRecord, memberTypeId: "OLD", groupId: "GONE" },
      { memberTypes, groups },
    );

    expect(rows.find((row) => row.label === "Member type")?.lines).toEqual([
      "OLD",
    ]);
    expect(rows.find((row) => row.label === "Group")?.lines).toEqual(["GONE"]);
  });

  test("shows the codes when the lists could not be loaded", () => {
    const rows = recordRows(fullRecord, {});

    expect(rows.find((row) => row.label === "Member type")?.lines).toEqual([
      "M3",
    ]);
    expect(rows.find((row) => row.label === "Group")?.lines).toEqual([
      "FAMILY",
    ]);
  });

  test("compares a code exactly, with its letter case", () => {
    const rows = recordRows({ ...fullRecord, groupId: "family" }, { groups });

    expect(rows.find((row) => row.label === "Group")?.lines).toEqual([
      "family",
    ]);
  });

  test("shows a card number that is not digits only unchanged", () => {
    const rows = recordRows({ ...fullRecord, cardNumber: "MO-7" }, {});

    expect(rows[0]).toEqual({ label: "Card Number", lines: ["MO-7"] });
  });
});
