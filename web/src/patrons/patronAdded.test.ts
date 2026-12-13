import { expect, test } from "vitest";
import { isAddedPatron } from "./answers";
import {
  patronAddedState,
  readPatronAdded,
  withPortraitSaved,
} from "./patronAdded";

const added = {
  id: "42",
  deposit: 50,
  cardNumber: "1043",
  firstName: "Mei Ling",
  lastName: "TAN",
  enrolmentFee: 30,
  enrolmentFeePayment: "recorded" as const,
};

test("the state that the add page passes is read back on the patron's page", () => {
  expect(readPatronAdded(patronAddedState(added, false))).toEqual({
    enrolmentFee: 30,
    enrolmentFeePayment: "recorded",
    deposit: 50,
    portraitNotSaved: false,
  });
});

test("the state says when the portrait was not saved (brief 018, part 2, step 5)", () => {
  expect(readPatronAdded(patronAddedState(added, true))).toEqual({
    enrolmentFee: 30,
    enrolmentFeePayment: "recorded",
    deposit: 50,
    portraitNotSaved: true,
  });
});

test("once a portrait is saved on the patron's page, the state no longer says that it was not saved, and keeps the add", () => {
  expect(
    readPatronAdded(withPortraitSaved(patronAddedState(added, true))),
  ).toEqual({
    enrolmentFee: 30,
    enrolmentFeePayment: "recorded",
    deposit: 50,
    portraitNotSaved: false,
  });
});

test.each([
  ["no state", null],
  ["a state of another page", { from: "/" }],
])("saving a portrait leaves %s unchanged", (_, state) => {
  expect(withPortraitSaved(state)).toBe(state);
});

test("the state holds no personal data of the patron", () => {
  expect(JSON.stringify(patronAddedState(added, true))).not.toMatch(
    /Mei|TAN|1043|42/,
  );
});

test.each([
  ["no state", null],
  ["a state of another page", { from: "/" }],
  [
    "a state without the payment",
    { patronAdded: { enrolmentFee: 30, portraitNotSaved: false } },
  ],
  [
    "a state without the portrait's outcome",
    { patronAdded: { enrolmentFee: 30, enrolmentFeePayment: "none" } },
  ],
  [
    "a state with an unknown payment",
    { patronAdded: { enrolmentFee: 30, enrolmentFeePayment: "paid" } },
  ],
  [
    "a state with a fee that is not a number",
    { patronAdded: { enrolmentFee: "30", enrolmentFeePayment: "none" } },
  ],
])("the page was not reached from an add when there is %s", (_, state) => {
  expect(readPatronAdded(state)).toBeUndefined();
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
  expect(isAddedPatron(answer)).toBe(false);
});

test("an answer of an add with every value is usable", () => {
  expect(isAddedPatron(added)).toBe(true);
});
