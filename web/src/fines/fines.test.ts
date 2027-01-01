import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import { PaymentIcon, WaiverIcon } from "@/components/ColourIcons";
import { notLoaded } from "@/lib/load";
import { dash } from "@/patrons/display";
import type { Charge, PatronFines } from "./answers";
import {
  chargeRows,
  checkWaiverReason,
  creditRows,
  depositDueLine,
  depositHeldLine,
  finesAnswerView,
  finesSummary,
  finesTabLabel,
  finishOffered,
  notReturnedPart,
  owesNotice,
  paidAfterReturnLine,
  payableAmount,
  payerName,
  paymentQuestion,
  settlementDifference,
  settlementLabel,
  settlementQuestion,
  unappliedCreditWarning,
  unfinishedDepositWarning,
  waiverOffered,
  waiverQuestion,
  type FinesState,
} from "./fines";

const fines: PatronFines = {
  owed: 5,
  payable: 5,
  unappliedCredit: 0,
  deposit: { held: 50, due: 50, unpaid: 0, unfinished: false },
};

const loaded = (data: Partial<PatronFines> = {}): FinesState => ({
  state: "loaded",
  data: { ...fines, ...data },
});

/** The amounts of a patron with this deposit, who owes nothing else. */
const withDeposit = (
  deposit: Partial<PatronFines["deposit"]>,
  data: Partial<PatronFines> = {},
): FinesState => loaded({ ...data, deposit: { ...fines.deposit, ...deposit } });

const failed: FinesState = { state: "failed", failure: noAnswer };

/** The amounts load again after a load that brought `fines`. */
const reloading: FinesState = { state: "loading", data: fines };

const charge: Charge = {
  id: "71",
  date: "2026-12-11T10:15:00+08:00",
  kind: "overdue",
  itemId: "232",
  titleId: "233",
  title: "The Little Prince",
  barcode: "MO-0001",
  amount: 2.5,
  owed: 2.5,
  stillOnLoan: false,
  loan: {
    checkoutDate: "2026-11-20T09:30:00+08:00",
    dueDate: "2026-12-04T23:59:00+08:00",
    checkinDate: "2026-12-11T10:15:00+08:00",
  },
  note: null,
};

const problem = (status: number, code: string): Failure => ({
  kind: "problem",
  status,
  title: "Title",
  detail: "Detail.",
  code,
});

describe("the summary card and the tab label (steps 1 and 2)", () => {
  test("are empty until the amounts arrive", () => {
    expect(finesSummary(notLoaded)).toEqual({
      owes: "",
      owing: false,
    });
    expect(finesTabLabel(notLoaded)).toBe("Fines");
  });

  test("show the amount owed in red", () => {
    expect(finesSummary(loaded())).toEqual({
      owes: "5.00",
      owing: true,
    });
    expect(finesTabLabel(loaded())).toBe("Fines (5.00)");
  });

  test("say Nothing when nothing is owed", () => {
    const clear = loaded({ owed: 0, payable: 0 });

    expect(finesSummary(clear)).toEqual({
      owes: "Nothing",
      owing: false,
    });
    expect(finesTabLabel(clear)).toBe("Fines");
  });

  test("say Not available when the amounts cannot be loaded", () => {
    expect(finesSummary(failed)).toEqual({
      owes: "Not available",
      owing: false,
    });
    expect(finesTabLabel(failed)).toBe("Fines");
  });

  test("keep the last amounts while they load again, so that the card does not flicker", () => {
    expect(finesSummary(reloading).owes).toBe("5.00");
  });
});

describe("Pay and Waive", () => {
  test("Pay shows the amount that can be paid now (brief 037, step 3)", () => {
    expect(payableAmount(loaded({ owed: 7, payable: 5 }), false)).toBe(5);
  });

  test("Pay is hidden when nothing can be paid now (brief 037, step 3)", () => {
    expect(
      payableAmount(loaded({ owed: 0, payable: 0 }), false),
    ).toBeUndefined();
    expect(
      payableAmount(loaded({ owed: 2, payable: 0 }), false),
    ).toBeUndefined();
  });

  test("when only fines of books not yet returned are owed, a line takes the place of Pay (brief 037, step 3)", () => {
    expect(paidAfterReturnLine(loaded({ owed: 2, payable: 0 }))).toBe(
      "Fines of books not yet checked in are paid after they are checked in.",
    );
    expect(
      paidAfterReturnLine(loaded({ owed: 7, payable: 5 })),
    ).toBeUndefined();
    expect(
      paidAfterReturnLine(loaded({ owed: 0, payable: 0 })),
    ).toBeUndefined();
    expect(paidAfterReturnLine(failed)).toBeUndefined();
  });

  test("Pay is hidden while the amount owed is not known or loads again (step 12)", () => {
    expect(payableAmount(notLoaded, false)).toBeUndefined();
    expect(payableAmount(failed, false)).toBeUndefined();
    expect(payableAmount(reloading, false)).toBeUndefined();
  });

  test("Pay and Waive are hidden for the minute after a failure (step 7)", () => {
    expect(payableAmount(loaded(), true)).toBeUndefined();
    expect(waiverOffered(loaded(), true)).toBe(false);
  });

  test("unapplied credit shows the warning and hides Pay and Waive (step 13)", () => {
    const credit = loaded({ unappliedCredit: 3 });

    expect(unappliedCreditWarning(credit)).toBe(
      "This patron has 3.00 of credit that has not been set against the charges. Tell the maintainer.",
    );
    expect(payableAmount(credit, false)).toBeUndefined();
    expect(waiverOffered(credit, false)).toBe(false);
  });

  test("without unapplied credit there is no warning, and Waive is offered", () => {
    expect(unappliedCreditWarning(loaded())).toBeUndefined();
    expect(waiverOffered(loaded(), false)).toBe(true);
  });
});

describe("the deposit (brief 060, part 2, step 2)", () => {
  /** The difference that the button settles, for a patron who is not terminated. */
  const offered = (state: FinesState) =>
    settlementDifference(state, false, false);

  test("the line shows the deposit held, which stays while the amounts load again", () => {
    expect(depositHeldLine(withDeposit({ held: 60.5 }))).toBe(
      "Deposit held: 60.50",
    );
    expect(depositHeldLine(reloading)).toBe("Deposit held: 50.00");
    expect(depositHeldLine(notLoaded)).toBe("Deposit held: ");
  });

  test("a deposit held that is the deposit due adds nothing and offers nothing", () => {
    expect(depositDueLine(loaded(), false)).toBeUndefined();
    expect(offered(loaded())).toBeUndefined();
  });

  test("a deposit held below the deposit due names it and offers Collect", () => {
    const state = withDeposit({ held: 50, due: 70 });

    expect(depositDueLine(state, false)).toBe("The deposit due is 70.00.");
    expect(offered(state)).toBe(20);
    expect(settlementLabel(20)).toBe("Collect 20.00");
    expect(settlementQuestion(20, "Mei Ling Tan")).toEqual({
      title: "Collect deposit",
      question: "Record 20.00 of deposit collected from Mei Ling Tan?",
    });
  });

  test("a deposit held above the deposit due names it and offers Hand back", () => {
    const state = withDeposit({ held: 70, due: 50 });

    expect(depositDueLine(state, false)).toBe("The deposit due is 50.00.");
    expect(offered(state)).toBe(-20);
    expect(settlementLabel(-20)).toBe("Hand back 20.00");
    expect(settlementQuestion(-20, "Mei Ling Tan")).toEqual({
      title: "Hand back deposit",
      question: "Record 20.00 of deposit handed back to Mei Ling Tan?",
    });
  });

  test("a patron type without a deposit hands back the whole deposit held", () => {
    const state = withDeposit({ held: 50, due: 0 });

    expect(depositDueLine(state, false)).toBe("The deposit due is 0.00.");
    expect(offered(state)).toBe(-50);
  });

  test("the difference is calculated in cents, without floating-point error", () => {
    expect(offered(withDeposit({ held: 0.1, due: 0.3 }))).toBe(0.2);
    expect(offered(withDeposit({ held: 50.3, due: 50 }))).toBe(-0.3);
    expect(offered(withDeposit({ held: 0.1 + 0.2, due: 0.3 }))).toBeUndefined();
  });

  test.each([
    ["terminated", true],
    ["not yet known to be terminated or not", undefined],
  ])(
    "for a patron who is %s, neither the deposit due nor a button shows",
    (_, terminated) => {
      const state = withDeposit({ held: 50, due: 0 });

      expect(depositDueLine(state, terminated)).toBeUndefined();
      expect(settlementDifference(state, false, terminated)).toBeUndefined();
    },
  );

  test("while a deposit charge is unpaid, Collect and Hand back are hidden, and Pay takes the deposit too", () => {
    const unpaid = { due: 70, unpaid: 20 };
    const owes = { owed: 25, payable: 25 };

    expect(offered(withDeposit({ ...unpaid, held: 50 }, owes))).toBeUndefined();
    expect(offered(withDeposit({ ...unpaid, held: 80 }, owes))).toBeUndefined();
    const state = withDeposit({ ...unpaid, held: 50 }, owes);
    expect(payableAmount(state, false)).toBe(25);
    expect(waiverOffered(state, false)).toBe(true);
  });

  test("an unfinished movement shows the warning and Finish, and hides Collect, Hand back, Pay, and Waive", () => {
    const owes = { owed: 25, payable: 5 };
    const back = withDeposit({ held: 70, unfinished: true }, owes);
    const collect = withDeposit({ held: 30, unfinished: true }, owes);

    expect(unfinishedDepositWarning(back)).toBe(
      "A deposit movement was not finished. Press Finish before you take payment or hand back money.",
    );
    expect(finishOffered(back, false)).toBe(true);
    expect(offered(back)).toBeUndefined();
    expect(offered(collect)).toBeUndefined();
    expect(payableAmount(back, false)).toBeUndefined();
    expect(waiverOffered(back, false)).toBe(false);
  });

  test("without an unfinished movement there is neither the warning nor Finish", () => {
    expect(unfinishedDepositWarning(loaded())).toBeUndefined();
    expect(finishOffered(loaded(), false)).toBe(false);
  });

  test("the entries of an unfinished movement are not named as fines of books still on loan", () => {
    const state = withDeposit(
      { held: 70, unfinished: true },
      { owed: 20, payable: 0 },
    );

    expect(notReturnedPart(state)).toBe("");
    expect(paidAfterReturnLine(state)).toBeUndefined();
  });

  test("unapplied credit hides Finish, Collect, and Hand back", () => {
    const credit = { unappliedCredit: 3 };

    expect(
      finishOffered(withDeposit({ unfinished: true }, credit), false),
    ).toBe(false);
    expect(offered(withDeposit({ due: 70 }, credit))).toBeUndefined();
    expect(offered(withDeposit({ due: 30 }, credit))).toBeUndefined();
  });

  test("Finish, Collect, and Hand back are hidden for the minute after a failure (step 6)", () => {
    expect(finishOffered(withDeposit({ unfinished: true }), true)).toBe(false);
    for (const due of [70, 30]) {
      expect(
        settlementDifference(withDeposit({ due }), true, false),
      ).toBeUndefined();
    }
  });

  test("Finish, Collect, and Hand back are hidden while the amounts are not known or load again", () => {
    const old: FinesState = {
      state: "loading",
      data: { ...fines, deposit: { ...fines.deposit, due: 70 } },
    };
    const oldUnfinished: FinesState = {
      state: "loading",
      data: { ...fines, deposit: { ...fines.deposit, unfinished: true } },
    };

    expect(offered(old)).toBeUndefined();
    expect(finishOffered(oldUnfinished, false)).toBe(false);
    for (const state of [notLoaded, failed]) {
      expect(offered(state)).toBeUndefined();
      expect(finishOffered(state, false)).toBe(false);
    }
  });
});

describe("the dialogs (steps 3 and 5)", () => {
  test("Take payment names the amount and the patron", () => {
    expect(paymentQuestion(5, payerName("Mei Ling", "Tan"))).toBe(
      "Record a payment of 5.00 from Mei Ling Tan? This pays every charge below that is owed, except the fines of books not yet checked in.",
    );
  });

  test("a patron without a first name is named by the last name", () => {
    expect(payerName(null, "Tan")).toBe("Tan");
  });

  test("Waive charge names the charge and its book", () => {
    const [row] = chargeRows([charge]);

    expect(row && waiverQuestion(row)).toBe(
      "Waive 2.50 for Overdue fine for The Little Prince? The patron will not have to pay it.",
    );
  });

  test("Waive charge names no book when the charge names none", () => {
    const [row] = chargeRows([
      { ...charge, kind: "enrolment", itemId: null, title: null },
    ]);

    expect(row && waiverQuestion(row)).toBe(
      "Waive 2.50 for Enrolment fee? The patron will not have to pay it.",
    );
  });

  test.each(["", "   "])("the reason %j is still to be typed", (text) => {
    expect(checkWaiverReason(text)).toEqual({
      reason: undefined,
      line: "Type the reason.",
      tooLong: false,
    });
  });

  test("a reason of 1 to 200 characters is sent without the spaces around it", () => {
    const longest = "a".repeat(200);

    expect(checkWaiverReason(" x ")).toEqual({ reason: "x", tooLong: false });
    expect(checkWaiverReason(` ${longest} `)).toEqual({
      reason: longest,
      tooLong: false,
    });
  });

  test("a reason above 200 characters is too long", () => {
    expect(checkWaiverReason("a".repeat(201))).toEqual({
      reason: undefined,
      line: "Type at most 200 characters.",
      tooLong: true,
    });
  });
});

describe("the answer to a payment or a waiver (steps 4 to 7)", () => {
  const payment = { kind: "payment", amount: 5 } as const;
  const waiver = { kind: "waiver", amount: 2.5, chargeId: "71" } as const;

  test("a recorded payment and a waived charge show their lines", () => {
    expect(finesAnswerView(payment, { ok: true, data: undefined })).toEqual({
      kind: "done",
      line: "Payment of 5.00 recorded.",
    });
    expect(finesAnswerView(waiver, { ok: true, data: undefined })).toEqual({
      kind: "done",
      line: "Charge of 2.50 waived.",
    });
  });

  test.each([
    problem(400, "fines.invalid_request"),
    problem(404, "fines.charge_not_found"),
    problem(409, "fines.amount_changed"),
    problem(409, "fines.nothing_owed"),
    problem(409, "fines.unapplied_credit"),
    problem(409, "fines.book_not_returned"),
    problem(409, "deposits.unfinished"),
    problem(409, "deposits.cannot_finish"),
  ])("a refusal shows the backend's answer only (step 6): %j", (failure) => {
    expect(finesAnswerView(payment, { ok: false, failure })).toEqual({
      kind: "refused",
      failure,
    });
  });

  test.each<Failure>([
    { kind: "internal", status: 503, traceId: "00-abc-01-00" },
    noAnswer,
  ])(
    "a failure warns that the payment may have been recorded: %j",
    (failure) => {
      expect(finesAnswerView(payment, { ok: false, failure })).toEqual({
        kind: "failed",
        failure,
        line: "The payment may have been recorded. Wait one minute, then check the charges below before you try again.",
      });
    },
  );

  test.each([
    [
      { kind: "settlement", difference: 20.5 },
      "Deposit of 20.50 collected.",
      "The deposit may have been recorded.",
    ],
    [
      { kind: "settlement", difference: -20.5 },
      "Deposit of 20.50 handed back.",
      "The deposit may have been recorded.",
    ],
    [
      { kind: "completion" },
      "Deposit movement finished.",
      "The deposit movement may have been finished.",
    ],
  ] as const)(
    "%j says that it was recorded, and after a failure that it may have been (brief 060, step 6)",
    (action, done, may) => {
      expect(finesAnswerView(action, { ok: true, data: undefined })).toEqual({
        kind: "done",
        line: done,
      });
      expect(finesAnswerView(action, { ok: false, failure: noAnswer })).toEqual(
        {
          kind: "failed",
          failure: noAnswer,
          line: `${may} Wait one minute, then check the charges below before you try again.`,
        },
      );
      const refusal = problem(409, "deposits.changed");
      expect(finesAnswerView(action, { ok: false, failure: refusal })).toEqual({
        kind: "refused",
        failure: refusal,
      });
    },
  );

  test("a failure of a waiver warns that the charge may have been waived", () => {
    expect(
      finesAnswerView(waiver, { ok: false, failure: noAnswer }),
    ).toMatchObject({
      kind: "failed",
      line: "The charge may have been waived. Wait one minute, then check the charges below before you try again.",
    });
  });
});

describe("the tables (steps 8 and 9)", () => {
  test("a charge shows its date and time in Koha's offset, its kind, its book, and what is owed (brief 034, step 6)", () => {
    expect(chargeRows([charge])).toEqual([
      {
        id: "71",
        date: "2026-12-11 10:15",
        charge: "Overdue fine",
        book: { link: "/titles/233", text: "The Little Prince (MO-0001)" },
        title: "The Little Prince",
        note: dash,
        checkedOut: "2026-11-20",
        due: "2026-12-04",
        checkedIn: "2026-12-11",
        amount: "2.50",
        owed: "2.50",
        owedAmount: 2.5,
        waivable: true,
      },
    ]);
  });

  test("a charge of a returned loan shows the loan's three dates in the library's time (step 8)", () => {
    const [row] = chargeRows([
      {
        ...charge,
        loan: {
          checkoutDate: "2026-11-30T23:45:00+08:00",
          dueDate: "2026-12-14T23:59:59+08:00",
          checkinDate: "2026-12-20T00:05:00+08:00",
        },
      },
    ]);

    expect(row).toMatchObject({
      checkedOut: "2026-11-30",
      due: "2026-12-14",
      checkedIn: "2026-12-20",
    });
  });

  test("a charge of a loan still out shows no check-in date (step 8)", () => {
    const [row] = chargeRows([
      {
        ...charge,
        stillOnLoan: true,
        loan: {
          checkoutDate: "2026-11-20T09:30:00+08:00",
          dueDate: "2026-12-04T23:59:00+08:00",
          checkinDate: null,
        },
      },
    ]);

    expect(row).toMatchObject({
      checkedOut: "2026-11-20",
      due: "2026-12-04",
      checkedIn: "",
    });
  });

  test("a charge that comes from no loan shows none of the three dates (step 8)", () => {
    const [row] = chargeRows([
      {
        ...charge,
        kind: "enrolment",
        itemId: null,
        titleId: null,
        title: null,
        barcode: null,
        loan: null,
      },
    ]);

    expect(row).toMatchObject({ checkedOut: "", due: "", checkedIn: "" });
  });

  test("the fine of a book not yet returned has its own kind and no Waive (brief 037, steps 2 and 4)", () => {
    const [row] = chargeRows([{ ...charge, stillOnLoan: true }]);

    expect(row?.charge).toBe("Overdue fine (book not checked in)");
    expect(row?.waivable).toBe(false);
  });

  test("a settled charge says Settled and has no Waive", () => {
    const [row] = chargeRows([{ ...charge, owed: 0 }]);

    expect(row?.owed).toBe("Settled");
    expect(row?.waivable).toBe(false);
  });

  test("a charge without a book, or whose book was deleted, shows a dash that is no link (brief 052, rule 2)", () => {
    const rows = chargeRows([
      { ...charge, itemId: null, titleId: null, title: null, barcode: null },
      { ...charge, titleId: null, title: null, barcode: null },
    ]);

    expect(rows.map((row) => row.book)).toEqual([
      { link: undefined, text: dash },
      { link: undefined, text: dash },
    ]);
  });

  test("the column Book is one link to the title's page, and plain text without a title id (brief 052, step 6, and rule 2)", () => {
    expect(chargeRows([charge])[0]?.book).toEqual({
      link: "/titles/233",
      text: "The Little Prince (MO-0001)",
    });
    expect(chargeRows([{ ...charge, titleId: null }])[0]?.book).toEqual({
      link: undefined,
      text: "The Little Prince (MO-0001)",
    });
  });

  test.each([
    ["overdue", "Overdue fine"],
    ["lost", "Lost book"],
    ["enrolment", "Enrolment fee"],
    ["membership_renewal", "Membership renewal fee"],
    ["membership_upgrade", "Membership upgrade fee"],
    ["processing", "Processing fee"],
    ["rental", "Rental fee"],
    ["deposit_collected", "Deposit collected"],
    ["deposit_handed_back", "Deposit handed back"],
    ["donation", "Donation"],
    ["deposit_kept", "Deposit kept"],
    ["other", "Other charge"],
  ] as const)("the kind %s is shown as %s", (kind, label) => {
    expect(chargeRows([{ ...charge, kind }])[0]?.charge).toBe(label);
  });

  test.each([
    "deposit_collected",
    "deposit_handed_back",
    "donation",
    "deposit_kept",
  ] as const)(
    "an owed charge of the kind %s has no Waive (brief 060, step 3)",
    (kind) => {
      expect(chargeRows([{ ...charge, kind }])[0]?.waivable).toBe(false);
    },
  );

  test("Note shows the note of a charge, and a dash without one (brief 060, step 3)", () => {
    const calculation = "185 days left: 76.03 − 50.68";
    const notes = chargeRows([
      { ...charge, kind: "membership_upgrade", note: calculation },
      { ...charge, kind: "deposit_kept", note: "Books were torn." },
      charge,
    ]).map((row) => row.note);

    expect(notes).toEqual([calculation, "Books were torn.", dash]);
  });

  test("the credits of the deposit have their own kinds (brief 060, step 4)", () => {
    const kinds = (["from_deposit", "opening_deposit"] as const).map(
      (kind) =>
        creditRows([
          {
            id: "90",
            date: "2026-12-31T10:20:00+08:00",
            kind,
            amount: 50,
            reason: null,
          },
        ])[0]?.kind,
    );

    expect(kinds).toEqual([
      "Taken from the deposit",
      "Deposit held at opening",
    ]);
  });

  test("credits show their date and time, kind with its icon, amount, and reason, or a dash without one (brief 034, step 6, and brief 015, step 8)", () => {
    expect(
      creditRows([
        {
          id: "80",
          date: "2026-12-11T10:20:00+08:00",
          kind: "payment",
          amount: 5,
          reason: null,
        },
        {
          id: "81",
          date: "2026-12-10T09:00:00+08:00",
          kind: "waiver",
          amount: 1,
          reason: "Checked in on time.",
        },
        {
          id: "83",
          date: "2026-12-10T08:00:00+08:00",
          kind: "waiver",
          amount: 3,
          reason: null,
        },
        {
          id: "82",
          date: "2026-12-09T09:00:00+08:00",
          kind: "other",
          amount: 2,
          reason: null,
        },
      ]),
    ).toEqual([
      {
        id: "80",
        date: "2026-12-11 10:20",
        kind: "Payment",
        icon: PaymentIcon,
        amount: "5.00",
        reason: dash,
      },
      {
        id: "81",
        date: "2026-12-10 09:00",
        kind: "Waiver",
        icon: WaiverIcon,
        amount: "1.00",
        reason: "Checked in on time.",
      },
      {
        id: "83",
        date: "2026-12-10 08:00",
        kind: "Waiver",
        icon: WaiverIcon,
        amount: "3.00",
        reason: dash,
      },
      {
        id: "82",
        date: "2026-12-09 09:00",
        kind: "Other credit",
        icon: undefined,
        amount: "2.00",
        reason: dash,
      },
    ]);
  });
});

describe("fines of books not yet returned (brief 037, part 2)", () => {
  test("Owes adds the part for books not yet returned only when there is one (step 1)", () => {
    expect(notReturnedPart(loaded({ owed: 7.2, payable: 5 }))).toBe(
      ", of which for books not yet checked in: 2.20",
    );
    expect(notReturnedPart(loaded())).toBe("");
    expect(notReturnedPart(failed)).toBe("");
  });

  test("the Check out notice shows payable, every charge that can be paid now (step 3, and brief 030, part 2, step 7)", () => {
    expect(owesNotice(loaded({ owed: 7, payable: 2.7 }))).toBe(
      "This patron owes 2.70. Take payment on the Fines tab.",
    );
  });

  test("while the amounts load again, the notice keeps the last amount", () => {
    expect(owesNotice(reloading)).toBe(
      "This patron owes 5.00. Take payment on the Fines tab.",
    );
  });

  test("there is no Check out notice when nothing can be paid now, or the amounts are not known", () => {
    expect(owesNotice(loaded({ owed: 2, payable: 0 }))).toBeUndefined();
    expect(owesNotice(loaded({ owed: 0, payable: 0 }))).toBeUndefined();
    expect(owesNotice(notLoaded)).toBeUndefined();
    expect(owesNotice(failed)).toBeUndefined();
  });
});
