import { expect, test } from "vitest";
import {
  depositNotCollectedWarning,
  paymentNotConfirmedWarning,
} from "./display";
import {
  patronAddedState,
  patronAddedWarning,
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
  stoppedAt: null,
};

test("the state that the add page passes is read back on the patron's page", () => {
  expect(readPatronAdded(patronAddedState(added, false))).toEqual({
    enrolmentFee: 30,
    enrolmentFeePayment: "recorded",
    deposit: 50,
    stoppedAt: null,
    portraitNotSaved: false,
  });
});

test("the state says when the portrait was not saved (brief 018, part 2, step 5)", () => {
  expect(readPatronAdded(patronAddedState(added, true))).toEqual({
    enrolmentFee: 30,
    enrolmentFeePayment: "recorded",
    deposit: 50,
    stoppedAt: null,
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
    stoppedAt: null,
    portraitNotSaved: false,
  });
});

test.each([
  ["no state", null],
  ["a state of another page", { from: "/" }],
])("saving a portrait leaves %s unchanged", (_, state) => {
  expect(withPortraitSaved(state)).toBe(state);
});

test.each([
  ["everything was recorded", "recorded", null, undefined],
  ["there was nothing to pay", "none", null, undefined],
  [
    "the payment was not confirmed",
    "not_confirmed",
    "payment",
    paymentNotConfirmedWarning,
  ],
  [
    "the deposit could not be recorded, so that no payment was sent",
    "not_confirmed",
    "deposit",
    depositNotCollectedWarning,
  ],
] as const)(
  "the panel's warning when %s (brief 003, part 2, step 4, and brief 060, part 5)",
  (_, enrolmentFeePayment, stoppedAt, warning) => {
    const state = readPatronAdded(
      patronAddedState({ ...added, enrolmentFeePayment, stoppedAt }, false),
    );

    expect(state && patronAddedWarning(state)).toBe(warning);
  },
);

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
    "a state that does not say where the recording stopped",
    {
      patronAdded: {
        enrolmentFee: 30,
        enrolmentFeePayment: "recorded",
        deposit: 50,
        portraitNotSaved: false,
      },
    },
  ],
  [
    "a state with a fee that is not a number",
    { patronAdded: { enrolmentFee: "30", enrolmentFeePayment: "none" } },
  ],
])("the page was not reached from an add when there is %s", (_, state) => {
  expect(readPatronAdded(state)).toBeUndefined();
});
