import { describe, expect, test } from "vitest";
import type { PatronStatus } from "./answers";
import { stateLabel, statusText } from "./status";

/** The status of brief 030, part 2, steps 5 and 6. */

const active: PatronStatus = {
  state: "active",
  suspendedBecause: null,
  owed: 0,
  deposit: 50,
  terminatedOn: null,
  terminationReason: null,
  terminationExplanation: null,
  donated: null,
};

describe("the row Status of the patron's page (step 5)", () => {
  test.each<[string, PatronStatus, string]>([
    ["an active patron", active, "Active"],
    [
      "a patron whose membership has expired",
      { ...active, state: "suspended", suspendedBecause: "expired" },
      "Suspended: membership expired",
    ],
    [
      "a patron who owes at least the deposit",
      { ...active, state: "suspended", suspendedBecause: "owes", owed: 62.5 },
      "Suspended: owes 62.50, deposit 50.00",
    ],
    [
      "a patron who withdrew the deposit",
      {
        ...active,
        state: "terminated",
        terminatedOn: "2027-02-01",
        terminationReason: "deposit_withdrawn",
      },
      "Terminated on 2027-02-01: deposit withdrawn",
    ],
    [
      "a patron who donated part of the deposit",
      {
        ...active,
        state: "terminated",
        terminatedOn: "2027-02-01",
        terminationReason: "deposit_donated",
        donated: 20.5,
      },
      "Terminated on 2027-02-01: deposit donated, 20.50",
    ],
    [
      "a patron who broke the rules",
      {
        ...active,
        state: "terminated",
        terminatedOn: "2027-02-01",
        terminationReason: "rules_broken",
        terminationExplanation: "Damaged three books on purpose.",
      },
      "Terminated on 2027-02-01: rules broken. Damaged three books on purpose.",
    ],
    [
      "a patron who broke the rules before explanations existed",
      {
        ...active,
        state: "terminated",
        terminatedOn: "2027-02-01",
        terminationReason: "rules_broken",
      },
      "Terminated on 2027-02-01: rules broken.",
    ],
  ])("says what it is for %s", (_, status, text) => {
    expect(statusText(status)).toBe(text);
  });
});

test.each([
  ["active", "Active"],
  ["suspended", "Suspended"],
  ["terminated", "Terminated"],
] as const)("the Patrons list shows %s as %s (step 6)", (state, label) => {
  expect(stateLabel(state)).toBe(label);
});
