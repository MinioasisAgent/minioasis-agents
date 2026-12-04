import { expect, test } from "vitest";
import {
  isMemberType,
  isMemberTypeListWithValues,
  isNoContent,
} from "./memberTypeApi";

const threeBook = {
  id: "3BOOKMEMBE",
  name: "3-book member",
  enrolmentFee: 10,
  membershipMonths: 12,
  bookLimit: 3,
  loanDays: 21,
  renewals: 2,
  renewalDays: 14,
  finePerDay: 0.5,
};

const notSet = {
  id: "M5",
  name: "5-book member",
  enrolmentFee: 20,
  membershipMonths: null,
  bookLimit: null,
  loanDays: null,
  renewals: null,
  renewalDays: null,
  finePerDay: null,
};

test("a list whose six values are numbers or null is usable, an empty one too", () => {
  expect(isMemberTypeListWithValues([threeBook, notSet])).toBe(true);
  expect(isMemberTypeListWithValues([])).toBe(true);
});

test.each([
  "membershipMonths",
  "bookLimit",
  "loanDays",
  "renewals",
  "renewalDays",
  "finePerDay",
] as const)(
  "a list in which %s is a string, a boolean, an object, or missing is no usable answer",
  (key) => {
    for (const value of ["0.5", true, {}]) {
      expect(
        isMemberTypeListWithValues([threeBook, { ...notSet, [key]: value }]),
      ).toBe(false);
    }
    const missing = Object.fromEntries(
      Object.entries(threeBook).filter(([name]) => name !== key),
    );
    expect(isMemberTypeListWithValues([missing])).toBe(false);
  },
);

test.each([
  ["no body", undefined],
  ["an object", threeBook],
  ["an entry without a name", [{ ...threeBook, name: undefined }]],
  ["an entry without a fee", [{ ...threeBook, enrolmentFee: null }]],
])("%s is no usable list", (_, data) => {
  expect(isMemberTypeListWithValues(data)).toBe(false);
});

test("the answer of an add is usable when it is one member type", () => {
  expect(isMemberType(threeBook)).toBe(true);
  expect(isMemberType(notSet)).toBe(true);
});

test.each([
  ["no body", undefined],
  ["a list", [threeBook]],
  ["an entry without a name", { id: "GOLD", enrolmentFee: 0 }],
  ["an entry without a fee", { id: "GOLD", name: "Gold" }],
  ["a fine per day as a string", { ...threeBook, finePerDay: "0.5" }],
])("the answer of an add with %s is no usable answer", (_, data) => {
  expect(isMemberType(data)).toBe(false);
});

test("the answer of a change is usable only without a body", () => {
  expect(isNoContent(undefined)).toBe(true);
  expect(isNoContent({})).toBe(false);
});
