import { expect, test } from "vitest";
import { isMemberType, isNoContent } from "./memberTypeApi";

test("the answer of an add is usable when it is one member type", () => {
  expect(
    isMemberType({
      id: "3BOOKMEMBE",
      name: "3-book member",
      enrolmentFee: 10,
      membershipMonths: 12,
      bookLimit: 3,
      loanDays: 21,
      renewals: 2,
      renewalDays: 14,
      finePerDay: 0.5,
    }),
  ).toBe(true);
});

test.each([
  ["no body", undefined],
  ["a list", []],
  ["an entry without a name", { id: "GOLD", enrolmentFee: 0 }],
  ["an entry without a fee", { id: "GOLD", name: "Gold" }],
])("the answer of an add with %s is no usable answer", (_, data) => {
  expect(isMemberType(data)).toBe(false);
});

test("the answer of a change is usable only without a body", () => {
  expect(isNoContent(undefined)).toBe(true);
  expect(isNoContent({})).toBe(false);
});
