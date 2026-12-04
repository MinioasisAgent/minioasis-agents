import { expect, test } from "vitest";
import { isAddedMember } from "./answers";
import { memberAddedState, readMemberAdded } from "./memberAdded";

const added = {
  id: "42",
  cardNumber: "1043",
  firstName: "Mei Ling",
  lastName: "TAN",
  enrolmentFee: 30,
  enrolmentFeePayment: "recorded" as const,
};

test("the state that the add page passes is read back on the member's page", () => {
  expect(readMemberAdded(memberAddedState(added))).toEqual({
    enrolmentFee: 30,
    enrolmentFeePayment: "recorded",
  });
});

test("the state holds no personal data of the member", () => {
  expect(JSON.stringify(memberAddedState(added))).not.toMatch(
    /Mei|TAN|1043|42/,
  );
});

test.each([
  ["no state", null],
  ["a state of another page", { from: "/" }],
  ["a state without the payment", { memberAdded: { enrolmentFee: 30 } }],
  [
    "a state with an unknown payment",
    { memberAdded: { enrolmentFee: 30, enrolmentFeePayment: "paid" } },
  ],
  [
    "a state with a fee that is not a number",
    { memberAdded: { enrolmentFee: "30", enrolmentFeePayment: "none" } },
  ],
])("the page was not reached from an add when there is %s", (_, state) => {
  expect(readMemberAdded(state)).toBeUndefined();
});

test.each([
  ["an answer without an id", { ...added, id: undefined }],
  ["an answer with an empty id", { ...added, id: "" }],
  ["an answer without a fee", { ...added, enrolmentFee: null }],
  [
    "an answer with an unknown payment",
    { ...added, enrolmentFeePayment: "paid" },
  ],
  ["an answer that is not an object", "Created"],
])("%s is no usable answer of an add", (_, answer) => {
  expect(isAddedMember(answer)).toBe(false);
});

test("an answer of an add with every value is usable", () => {
  expect(isAddedMember(added)).toBe(true);
});
