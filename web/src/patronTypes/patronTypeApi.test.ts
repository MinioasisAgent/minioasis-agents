import { expect, test } from "vitest";
import {
  isPatronType,
  isPatronTypeListWithValues,
  isNoContent,
} from "./patronTypeApi";

const threeBook = {
  id: "3BOOKMEMBE",
  name: "3-book patron",
  enrolmentFee: 10,
  membershipMonths: 12,
  bookLimit: 3,
  loanDays: 21,
  renewals: 2,
  renewalDays: 14,
  finePerDay: 0.5,
  reservationsAllowed: 5,
  pickupDays: 3,
  newMembershipEnd: "2027-12-11",
  deposit: 50,
};

const notSet = {
  id: "M5",
  name: "5-book patron",
  enrolmentFee: 20,
  membershipMonths: null,
  bookLimit: null,
  loanDays: null,
  renewals: null,
  renewalDays: null,
  finePerDay: null,
  reservationsAllowed: null,
  pickupDays: null,
  newMembershipEnd: null,
  deposit: null,
};

test("a list whose eight values are numbers or null is usable, an empty one too", () => {
  expect(isPatronTypeListWithValues([threeBook, notSet])).toBe(true);
  expect(isPatronTypeListWithValues([])).toBe(true);
});

test.each([
  "membershipMonths",
  "bookLimit",
  "loanDays",
  "renewals",
  "renewalDays",
  "finePerDay",
  "reservationsAllowed",
  "pickupDays",
] as const)(
  "a list in which %s is a string, a boolean, an object, or missing is no usable answer",
  (key) => {
    for (const value of ["0.5", true, {}]) {
      expect(
        isPatronTypeListWithValues([threeBook, { ...notSet, [key]: value }]),
      ).toBe(false);
    }
    const missing = Object.fromEntries(
      Object.entries(threeBook).filter(([name]) => name !== key),
    );
    expect(isPatronTypeListWithValues([missing])).toBe(false);
  },
);

test.each([
  ["no body", undefined],
  ["an object", threeBook],
  ["an entry without a name", [{ ...threeBook, name: undefined }]],
  ["an entry without a fee", [{ ...threeBook, enrolmentFee: null }]],
  [
    "an entry without newMembershipEnd (brief 028)",
    [{ ...threeBook, newMembershipEnd: undefined }],
  ],
])("%s is no usable list", (_, data) => {
  expect(isPatronTypeListWithValues(data)).toBe(false);
});

test("the answer of an add is usable when it is one patron type", () => {
  expect(isPatronType(threeBook)).toBe(true);
  expect(isPatronType(notSet)).toBe(true);
});

test.each([
  ["no body", undefined],
  ["a list", [threeBook]],
  ["an entry without a name", { id: "GOLD", enrolmentFee: 0 }],
  ["an entry without a fee", { id: "GOLD", name: "Gold" }],
  ["a fine per day as a string", { ...threeBook, finePerDay: "0.5" }],
  ["a deposit as a string", { ...threeBook, deposit: "50" }],
  ["no deposit", { ...notSet, deposit: undefined }],
])("the answer of an add with %s is no usable answer", (_, data) => {
  expect(isPatronType(data)).toBe(false);
});

test("the answer of a change is usable only without a body", () => {
  expect(isNoContent(undefined)).toBe(true);
  expect(isNoContent({})).toBe(false);
});
