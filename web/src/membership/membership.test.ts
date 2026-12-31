import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { PatronRecord, PatronType } from "@/patrons/answers";
import {
  depositNotCollectedWarning,
  depositNotHandedBackWarning,
} from "@/patrons/display";
import type {
  RenewalOption,
  RenewalResult,
  UpgradeOption,
  UpgradeResult,
} from "./answers";
import {
  answerWasLost,
  firstRenewalChoice,
  nextPatronTypeValue,
  renewalAnswerView,
  renewalLines,
  renewalRequest,
  upgradeAnswerView,
  upgradeCalculationRows,
  upgradeChoiceLabel,
  upgradeCollectLines,
  upgradeRequest,
  upgradeUnavailableLine,
} from "./membership";

/** What the dialogs "Upgrade" and "Renew membership" say (brief 029, part 2, and part 5). */

const type = (id: string, name: string): PatronType => ({
  deposit: null,
  id,
  name,
  enrolmentFee: 100,
  membershipMonths: 12,
  bookLimit: 5,
  loanDays: 14,
  renewals: 2,
  renewalDays: 14,
  finePerDay: 0.2,
  fineCap: null,
  fineCapToSet: null,
  fineStopsAtPrice: true,
  fineStopsAtPriceToSet: true,
  reservationsAllowed: 5,
  pickupDays: 3,
  newMembershipEnd: "2027-12-11",
});

const patronTypes = [type("ADULT", "Adult"), type("GOLD", "Gold")];

const record: PatronRecord = {
  status: {
    state: "active",
    suspendedBecause: null,
    owed: 0,
    deposit: 0,
    terminatedOn: null,
    terminationReason: null,
    terminationExplanation: null,
    donated: null,
  },
  id: "42",
  cardNumber: "123",
  firstName: "Mei Ling",
  lastName: "Tan",
  chineseName: null,
  dateEnrolled: "2026-06-30",
  expiryDate: "2027-06-29",
  patronTypeId: "ADULT",
  gender: "female",
  idNumber: null,
  mobile: null,
  email: null,
  addressLine1: null,
  addressLine2: null,
  city: null,
  state: null,
  postcode: null,
  country: null,
  note: null,
  expired: false,
  nextPatronTypeId: null,
  nextPatronTypeFrom: null,
  lastModified: null,
};

// The two examples of step 3.
const yearlyToYearly: UpgradeOption = {
  depositDifference: 0,
  patronTypeId: "GOLD",
  patronTypeName: "Gold",
  daysLeft: 200,
  currentFee: 100,
  currentDays: 365,
  credit: 54.79,
  newFee: 150,
  newDays: 365,
  newTypeCost: 82.19,
  amount: 27.4,
  expiryDate: "2027-06-29",
  expiryChanges: false,
};

const monthlyToYearly: UpgradeOption = {
  depositDifference: 0,
  patronTypeId: "ADULT",
  patronTypeName: "Adult",
  daysLeft: 12,
  currentFee: 10,
  currentDays: 30,
  credit: 4,
  newFee: 100,
  newDays: 365,
  newTypeCost: 100,
  amount: 96,
  expiryDate: "2027-12-11",
  expiryChanges: true,
};

describe("the summary card (step 1)", () => {
  test("shows no row Next patron type when no type is booked", () => {
    expect(nextPatronTypeValue(record, patronTypes)).toBeUndefined();
  });

  test("shows the booked type by its name, with its date", () => {
    expect(
      nextPatronTypeValue(
        {
          ...record,
          nextPatronTypeId: "GOLD",
          nextPatronTypeFrom: "2027-06-30",
        },
        patronTypes,
      ),
    ).toBe("Gold from 2027-06-30");
  });

  test("shows a booked type that is not in the list by its code", () => {
    expect(
      nextPatronTypeValue(
        {
          ...record,
          nextPatronTypeId: "OLD",
          nextPatronTypeFrom: "2027-06-30",
        },
        patronTypes,
      ),
    ).toBe("OLD from 2027-06-30");
  });
});

describe("the dialog Upgrade (steps 2 and 3)", () => {
  test.each([
    [
      "no type counts as an upgrade",
      { unavailableBecause: null, options: [] },
      "No upgrade is possible for this patron type.",
    ],
    [
      "the membership has expired",
      { unavailableBecause: "expired", options: [] },
      "The membership has expired. Use Renew membership.",
    ],
    [
      "another type is booked",
      {
        unavailableBecause: "type_booked",
        bookedPatronTypeId: "GOLD",
        bookedFrom: "2027-06-30",
        options: [],
      },
      "Gold is booked from 2027-06-30. Upgrade after that date.",
    ],
    [
      "the patron is terminated (brief 030, step 9)",
      { unavailableBecause: "terminated", options: [] },
      "This patron has been terminated. Use Renew membership to rejoin.",
    ],
  ] as const)("says why when %s", (_, options, line) => {
    expect(
      upgradeUnavailableLine({ ...options, options: [] }, patronTypes),
    ).toBe(line);
  });

  test("says nothing of the kind when it offers a type", () => {
    expect(
      upgradeUnavailableLine(
        { unavailableBecause: null, options: [yearlyToYearly] },
        patronTypes,
      ),
    ).toBeUndefined();
  });

  test("lists each type with the amount to pay", () => {
    expect(upgradeChoiceLabel(yearlyToYearly)).toBe("Gold: 27.40 to pay");
  });

  test("shows the calculation for the same length as the brief's table", () => {
    expect(upgradeCalculationRows(yearlyToYearly)).toEqual([
      ["Days left, today included", "200"],
      ["Credit for the days left", "100.00 × 200 ÷ 365 = 54.79"],
      ["The new type for the same days", "150.00 × 200 ÷ 365 = 82.19"],
      ["To pay", "82.19 − 54.79 = 27.40"],
      ["Expiration date", "unchanged, 2027-06-29"],
    ]);
  });

  test("shows the calculation from 1 month to 1 year with a new year from today", () => {
    expect(upgradeCalculationRows(monthlyToYearly)).toEqual([
      ["Days left, today included", "12"],
      ["Credit for the days left", "10.00 × 12 ÷ 30 = 4.00"],
      ["The new type", "100.00 for one year from today"],
      ["To pay", "100.00 − 4.00 = 96.00"],
      ["Expiration date", "new, 2027-12-11"],
    ]);
  });

  test("says what to collect, and says nothing when there is nothing to collect", () => {
    expect(upgradeCollectLines(yearlyToYearly)).toEqual([
      "Collect 27.40 from the patron. Upgrade records it as paid.",
    ]);
    expect(upgradeCollectLines({ ...yearlyToYearly, amount: 0 })).toEqual([]);
  });

  test("collects the extra deposit with the amount when the new type has a higher deposit (brief 030, step 3)", () => {
    expect(
      upgradeCollectLines({ ...yearlyToYearly, depositDifference: 20 }),
    ).toEqual(["Extra deposit: 20.00", "Collect 47.40 from the patron."]);
  });

  test("hands back the difference of a lower deposit (brief 060, step 1)", () => {
    const lower = { ...yearlyToYearly, depositDifference: -20 };

    expect(upgradeCollectLines(lower)).toEqual([
      "Collect 27.40 from the patron. Upgrade records it as paid.",
      "Hand back 20.00 of the deposit.",
    ]);
    expect(upgradeCollectLines({ ...lower, amount: 0 })).toEqual([
      "Hand back 20.00 of the deposit.",
    ]);
  });

  test("sends the amount and the deposit difference that it showed (brief 060, part 3)", () => {
    expect(
      upgradeRequest({ ...yearlyToYearly, depositDifference: -20.5 }, record),
    ).toEqual({
      patronTypeId: "GOLD",
      amount: 27.4,
      depositDifference: -20.5,
      expiryDate: "2027-06-29",
    });
  });
});

describe("the dialog Renew membership (step 4)", () => {
  const sameType: RenewalOption = {
    depositDifference: 0,
    patronTypeId: "ADULT",
    patronTypeName: "Adult",
    start: "2027-06-30",
    end: "2028-06-28",
    fee: 100,
    typeChangesOn: null,
  };
  const otherType: RenewalOption = {
    ...sameType,
    patronTypeId: "GOLD",
    patronTypeName: "Gold",
    fee: 150,
    typeChangesOn: "2027-06-30",
  };

  test("sends the fee and the deposit difference that it showed (brief 060, part 3)", () => {
    expect(
      renewalRequest({ ...otherType, depositDifference: 25.5 }, record),
    ).toEqual({
      patronTypeId: "GOLD",
      amount: 150,
      depositDifference: 25.5,
      expiryDate: "2027-06-29",
    });
  });

  test("starts with the type of the last booked term", () => {
    expect(
      firstRenewalChoice({
        lastTermPatronTypeId: "GOLD",
        options: [sameType, otherType],
      }),
    ).toBe("GOLD");
  });

  test("starts with no type when the list does not hold that type", () => {
    expect(
      firstRenewalChoice({ lastTermPatronTypeId: "OLD", options: [sameType] }),
    ).toBe("");
  });

  test("shows the term, the fee, and what to collect for the same type", () => {
    expect(renewalLines(sameType, record, patronTypes)).toEqual({
      term: "2027-06-30 to 2028-06-28",
      fee: "100.00",
      stays: undefined,
      collect: ["Collect 100.00 from the patron. Renew records it as paid."],
    });
  });

  test("collects a higher deposit with the fee (brief 030, step 3)", () => {
    expect(
      renewalLines({ ...otherType, depositDifference: 25 }, record, patronTypes)
        .collect,
    ).toEqual(["Extra deposit: 25.00", "Collect 175.00 from the patron."]);
  });

  test("hands back the difference of a lower deposit (brief 030, step 3)", () => {
    expect(
      renewalLines(
        { ...otherType, depositDifference: -15 },
        record,
        patronTypes,
      ).collect,
    ).toEqual([
      "Collect 150.00 from the patron. Renew records it as paid.",
      "Hand back 15.00 of the deposit.",
    ]);
  });

  test("a terminated patron who rejoins pays the fee and the deposit, and the type changes at once (brief 030, step 9)", () => {
    const terminated: PatronRecord = {
      ...record,
      status: {
        ...record.status,
        state: "terminated",
        terminatedOn: "2026-12-01",
        terminationReason: "rules_broken",
      },
    };
    const lines = renewalLines(
      {
        ...otherType,
        start: "2026-12-12",
        end: "2027-12-11",
        typeChangesOn: "2026-12-12",
        depositDifference: 50,
      },
      terminated,
      patronTypes,
    );
    expect(lines.collect).toEqual(["Collect 200.00: the fee and the deposit."]);
    expect(lines.stays).toBeUndefined();
  });

  test("says until when the current type stays when an unexpired membership changes type", () => {
    expect(renewalLines(otherType, record, patronTypes).stays).toBe(
      "The patron stays Adult until 2027-06-29. Gold starts on 2027-06-30.",
    );
  });

  test("says nothing of the kind for an expired membership, whose type changes at once", () => {
    expect(
      renewalLines(
        {
          ...otherType,
          start: "2026-12-12",
          end: "2027-12-11",
          typeChangesOn: "2026-12-12",
        },
        { ...record, expiryDate: "2026-11-30", expired: true },
        patronTypes,
      ).stays,
    ).toBeUndefined();
  });

  test("says nothing of the kind while a type is booked, whose term the summary card shows", () => {
    expect(
      renewalLines(
        { ...otherType, start: "2028-06-30", end: "2029-06-28" },
        {
          ...record,
          expiryDate: "2028-06-29",
          nextPatronTypeId: "GOLD",
          nextPatronTypeFrom: "2027-06-30",
        },
        patronTypes,
      ).stays,
    ).toBeUndefined();
  });

  test("says nothing about collecting a fee of 0", () => {
    expect(
      renewalLines({ ...sameType, fee: 0 }, record, patronTypes).collect,
    ).toEqual([]);
  });
});

const changed: Failure = {
  kind: "problem",
  status: 409,
  title: "The membership has changed",
  detail: "The membership has changed. Check the new calculation.",
  code: "membership.changed",
};
const invalid: Failure = {
  kind: "problem",
  status: 400,
  title: "Invalid request",
  detail:
    "The request must hold a patron type, an amount, and an expiration date.",
  code: "membership.invalid_request",
};
const internal: Failure = {
  kind: "internal",
  status: 503,
  traceId: "00-abc-01-00",
};

describe("the answer to Upgrade and record payment (steps 5 to 7, part 5)", () => {
  const result: UpgradeResult = {
    patronTypeId: "GOLD",
    expiryDate: "2027-06-29",
    amount: 27.4,
    payment: "recorded",
    stoppedAt: null,
  };
  const answer = (data: UpgradeResult, depositDifference = 0) =>
    upgradeAnswerView(
      { ok: true, data },
      { ...yearlyToYearly, depositDifference },
    );

  test("a finished upgrade gives the line above the card", () => {
    expect(answer(result)).toEqual({
      kind: "done",
      line: "Upgraded to Gold. 27.40 recorded as paid.",
    });
  });

  test("a finished upgrade with nothing to pay records no payment", () => {
    expect(answer({ ...result, amount: 0, payment: "none" })).toEqual({
      kind: "done",
      line: "Upgraded to Gold.",
    });
  });

  test("the payment covers the fee and the extra deposit, as the dialog said to collect (brief 060, rule 2)", () => {
    expect(answer({ ...result, amount: 10.1 }, 20.2)).toEqual({
      kind: "done",
      line: "Upgraded to Gold. 30.30 recorded as paid.",
    });
    expect(answer({ ...result, amount: 0 }, 20)).toEqual({
      kind: "done",
      line: "Upgraded to Gold. 20.00 recorded as paid.",
    });
  });

  test("a deposit that was handed back is not part of the payment", () => {
    expect(answer(result, -20)).toEqual({
      kind: "done",
      line: "Upgraded to Gold. 27.40 recorded as paid.",
    });
  });

  test("a stop at the deposit to collect, before the payment, tells staff to use Pay and then Collect (brief 060, part 5)", () => {
    expect(
      answer({ ...result, payment: "not_confirmed", stoppedAt: "deposit" }, 20),
    ).toEqual({
      kind: "stopped",
      failure: undefined,
      line: depositNotCollectedWarning,
    });
  });

  test.each(["recorded", "none"] as const)(
    "a stop at the deposit to hand back, with the payment %s, tells staff to use Finish or Hand back (brief 060, part 5)",
    (payment) => {
      expect(answer({ ...result, payment, stoppedAt: "deposit" }, -20)).toEqual(
        {
          kind: "stopped",
          failure: undefined,
          line: depositNotHandedBackWarning,
        },
      );
    },
  );

  test("a refusal shows in the dialog, and a 409 reads the calculation again", () => {
    expect(
      upgradeAnswerView({ ok: false, failure: changed }, yearlyToYearly),
    ).toEqual({
      kind: "refused",
      failure: changed,
      reload: true,
    });
    expect(
      upgradeAnswerView({ ok: false, failure: invalid }, yearlyToYearly),
    ).toEqual({
      kind: "refused",
      failure: invalid,
      reload: false,
    });
  });

  test.each([internal, noAnswer])(
    "a failure of the first write, or no answer, tells staff to check the Fines tab",
    (failure) => {
      expect(upgradeAnswerView({ ok: false, failure }, yearlyToYearly)).toEqual(
        {
          kind: "stopped",
          failure,
          line: 'Reload the page and look at the Fines tab before you try again. If the charge "Membership upgrade fee" is there, it was recorded: waive it first.',
        },
      );
    },
  );

  test("a stop at the type tells staff to waive the charge", () => {
    expect(
      answer({ ...result, payment: "not_confirmed", stoppedAt: "patron_type" }),
    ).toEqual({
      kind: "stopped",
      failure: undefined,
      line: 'The fee was charged, but the upgrade was not saved. Waive the charge "Membership upgrade fee" on the Fines tab, then try again.',
    });
  });

  test("a stop at the payment tells staff to use Pay", () => {
    expect(
      answer({ ...result, payment: "not_confirmed", stoppedAt: "payment" }),
    ).toEqual({
      kind: "stopped",
      failure: undefined,
      line: "The upgrade was saved, but the payment could not be recorded. Use Pay on the Fines tab.",
    });
  });
});

describe("the answer to Renew and record payment (steps 5 to 7, part 5)", () => {
  const result: RenewalResult = {
    expiryDate: "2028-06-28",
    nextPatronTypeId: null,
    nextPatronTypeFrom: null,
    fee: 100,
    payment: "recorded",
    stoppedAt: null,
  };
  const answer = (data: RenewalResult, depositDifference = 0) =>
    renewalAnswerView({ ok: true, data }, { depositDifference });

  test("a finished renewal gives the line above the card", () => {
    expect(answer(result)).toEqual({
      kind: "done",
      line: "Membership renewed to 2028-06-28. 100.00 recorded as paid.",
    });
  });

  test("a failure of the first write tells staff to check the Fines tab", () => {
    expect(
      renewalAnswerView(
        { ok: false, failure: internal },
        { depositDifference: 0 },
      ),
    ).toEqual({
      kind: "stopped",
      failure: internal,
      line: 'Reload the page and look at the Fines tab before you try again. If the charge "Membership renewal fee" is there, it was recorded: waive it first.',
    });
  });

  test.each(["next_type", "membership"] as const)(
    "a stop at %s tells staff to waive the charge",
    (stoppedAt) => {
      expect(
        answer({ ...result, payment: "not_confirmed", stoppedAt }),
      ).toEqual({
        kind: "stopped",
        failure: undefined,
        line: 'The fee was charged, but the renewal was not saved. Waive the charge "Membership renewal fee" on the Fines tab, then try again.',
      });
    },
  );

  test("a stop at the payment tells staff to use Pay", () => {
    expect(
      answer({ ...result, payment: "not_confirmed", stoppedAt: "payment" }),
    ).toEqual({
      kind: "stopped",
      failure: undefined,
      line: "The renewal was saved, but the payment could not be recorded. Use Pay on the Fines tab.",
    });
  });

  test("the payment covers the fee and the deposit, also of a patron who rejoins (brief 060, rule 2)", () => {
    expect(answer(result, 50)).toEqual({
      kind: "done",
      line: "Membership renewed to 2028-06-28. 150.00 recorded as paid.",
    });
  });

  test.each([
    [50, "not_confirmed", depositNotCollectedWarning],
    [-15, "recorded", depositNotHandedBackWarning],
  ] as const)(
    "a stop at the deposit with a difference of %d (brief 060, part 5)",
    (difference, payment, line) => {
      expect(
        answer({ ...result, payment, stoppedAt: "deposit" }, difference),
      ).toEqual({ kind: "stopped", failure: undefined, line });
    },
  );

  test("a rejoin that could not delete TERMINATED tells staff to tell the maintainer (brief 030, part 5)", () => {
    expect(answer({ ...result, stoppedAt: "termination" })).toEqual({
      kind: "stopped",
      failure: undefined,
      line: "The membership was renewed, but the patron is still terminated. Tell the maintainer.",
    });
  });

  test("such a rejoin also tells staff to use Pay when the fee was not recorded as paid", () => {
    expect(
      answer({ ...result, payment: "not_confirmed", stoppedAt: "termination" }),
    ).toEqual({
      kind: "stopped",
      failure: undefined,
      line: "The membership was renewed, but the patron is still terminated. Tell the maintainer. The renewal was saved, but the payment could not be recorded. Use Pay on the Fines tab.",
    });
  });
});

describe("a lost answer, after which the Fines tab hides its buttons for one minute (brief 060, part 5)", () => {
  const view = (failure: Failure) =>
    upgradeAnswerView({ ok: false, failure }, yearlyToYearly);

  test("a server failure and no answer are lost answers", () => {
    expect(answerWasLost(view(internal))).toBe(true);
    expect(answerWasLost(view(noAnswer))).toBe(true);
  });

  test("a refusal and an answer that names the step are not", () => {
    expect(answerWasLost(view(changed))).toBe(false);
    expect(
      answerWasLost(
        renewalAnswerView(
          {
            ok: true,
            data: {
              expiryDate: "2028-06-28",
              nextPatronTypeId: null,
              nextPatronTypeFrom: null,
              fee: 100,
              payment: "not_confirmed",
              stoppedAt: "payment",
            },
          },
          { depositDifference: 0 },
        ),
      ),
    ).toBe(false);
  });
});
