import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import { dash } from "@/patrons/display";
import {
  isChargePage,
  isCreditPage,
  isPatronFines,
  type Charge,
  type PatronFines,
} from "./answers";
import {
  chargeRows,
  deferredPart,
  owesNotice,
  creditRows,
  finesAnswerView,
  finesSummary,
  finesTabLabel,
  loadingFines,
  nextFines,
  noticeAmountOfCharges,
  noticeAmountOfFines,
  notReturnedPart,
  paidAfterReturnLine,
  payableAmount,
  payerName,
  paymentQuestion,
  unappliedCreditWarning,
  waiverOffered,
  waiverQuestion,
  type FinesState,
} from "./fines";

const fines: PatronFines = {
  deferredOwed: 0,
  owed: 5,
  payable: 5,
  unappliedCredit: 0,
};

const loaded = (data: Partial<PatronFines> = {}): FinesState => ({
  state: "loaded",
  fines: { ...fines, ...data },
});

const failed: FinesState = { state: "failed", failure: noAnswer };

const charge: Charge = {
  deferred: false,
  id: "71",
  date: "2026-12-11T10:15:00+08:00",
  kind: "overdue",
  itemId: "232",
  title: "The Little Prince",
  barcode: "MO-0001",
  amount: 2.5,
  owed: 2.5,
  stillOnLoan: false,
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
    expect(finesSummary(loadingFines)).toEqual({
      owes: "",
      owing: false,
    });
    expect(finesTabLabel(loadingFines)).toBe("Fines");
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
    const loading = nextFines(loaded(), { kind: "load-started" });

    expect(finesSummary(loading).owes).toBe("5.00");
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
      "Fines of books not yet returned are paid after the return.",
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
    expect(payableAmount(loadingFines, false)).toBeUndefined();
    expect(payableAmount(failed, false)).toBeUndefined();
    expect(
      payableAmount(nextFines(loaded(), { kind: "load-started" }), false),
    ).toBeUndefined();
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

describe("the dialogs (steps 3 and 5)", () => {
  test("Take payment names the amount and the patron", () => {
    expect(paymentQuestion(5, payerName("Mei Ling", "Tan"))).toBe(
      "Record a payment of 5.00 from Mei Ling Tan? This pays every charge below that is owed, except the fines of books not yet returned.",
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
        book: "The Little Prince (MO-0001)",
        title: "The Little Prince",
        amount: "2.50",
        owed: "2.50",
        owedAmount: 2.5,
        owing: true,
        stillOnLoan: false,
        deferred: false,
      },
    ]);
  });

  test("the fine of a book not yet returned has its own kind and no Waive (brief 037, steps 2 and 4)", () => {
    const [row] = chargeRows([{ ...charge, stillOnLoan: true }]);

    expect(row?.charge).toBe("Overdue fine (book not returned)");
    expect(row?.stillOnLoan).toBe(true);
  });

  test("a settled charge says Settled and has no Waive", () => {
    const [row] = chargeRows([{ ...charge, owed: 0 }]);

    expect(row?.owed).toBe("Settled");
    expect(row?.owing).toBe(false);
  });

  test("a charge without a book, or whose book was deleted, shows a dash", () => {
    const rows = chargeRows([
      { ...charge, itemId: null, title: null, barcode: null },
      { ...charge, title: null, barcode: null },
    ]);

    expect(rows.map((row) => row.book)).toEqual([dash, dash]);
  });

  test.each([
    ["overdue", "Overdue fine"],
    ["lost", "Lost book"],
    ["enrolment", "Enrolment fee"],
    ["membership_renewal", "Membership renewal fee"],
    ["membership_upgrade", "Membership upgrade fee"],
    ["processing", "Processing fee"],
    ["rental", "Rental fee"],
    ["other", "Other charge"],
  ] as const)("the kind %s is shown as %s", (kind, label) => {
    expect(chargeRows([{ ...charge, kind }])[0]?.charge).toBe(label);
  });

  test("credits show their date and time, kind, and amount (brief 034, step 6)", () => {
    expect(
      creditRows([
        {
          id: "80",
          date: "2026-12-11T10:20:00+08:00",
          kind: "payment",
          amount: 5,
        },
        {
          id: "81",
          date: "2026-12-10T09:00:00+08:00",
          kind: "waiver",
          amount: 1,
        },
        {
          id: "82",
          date: "2026-12-09T09:00:00+08:00",
          kind: "other",
          amount: 2,
        },
      ]),
    ).toEqual([
      { id: "80", date: "2026-12-11 10:20", kind: "Payment", amount: "5.00" },
      { id: "81", date: "2026-12-10 09:00", kind: "Waiver", amount: "1.00" },
      {
        id: "82",
        date: "2026-12-09 09:00",
        kind: "Other credit",
        amount: "2.00",
      },
    ]);
  });
});

describe("the answers are usable", () => {
  test("the amounts, a page of charges, and a page of credits", () => {
    expect(isPatronFines(fines)).toBe(true);
    expect(isChargePage({ total: 1, charges: [charge] })).toBe(true);
    expect(
      isCreditPage({
        total: 1,
        credits: [
          {
            id: "80",
            date: "2026-12-11T10:20:00+08:00",
            kind: "payment",
            amount: 5,
          },
        ],
      }),
    ).toBe(true);
  });

  test("an answer without the amount owed is no usable answer", () => {
    expect(isPatronFines({ ...fines, owed: undefined })).toBe(false);
  });
});

describe("deferred charges (brief 030, part 2, step 7)", () => {
  test("a row says whether its charge is deferred", () => {
    expect(chargeRows([{ ...charge, deferred: true }])[0]?.deferred).toBe(true);
  });

  test("Owes adds the deferred part only when some of it is deferred", () => {
    expect(deferredPart(loaded({ deferredOwed: 2.5 }))).toBe(
      ", of which deferred: 2.50",
    );
    expect(deferredPart(loaded())).toBe("");
    expect(deferredPart(failed)).toBe("");
  });

  test("the Check out notice shows its amount, and there is none when it is 0 or not known", () => {
    expect(owesNotice(2.7)).toBe(
      "This patron owes 2.70. Take payment on the Fines tab, or defer the charges.",
    );
    expect(owesNotice(0)).toBeUndefined();
    expect(owesNotice(undefined)).toBeUndefined();
  });

  test("an answer without deferredOwed, or a charge without deferred, is no usable answer", () => {
    const withoutDeferredOwed: Partial<PatronFines> = { ...fines };
    delete withoutDeferredOwed.deferredOwed;
    expect(isPatronFines(withoutDeferredOwed)).toBe(false);
    const withoutDeferred: Partial<Charge> = { ...charge };
    delete withoutDeferred.deferred;
    expect(isChargePage({ total: 1, charges: [withoutDeferred] })).toBe(false);
  });
});

describe("fines of books not yet returned (brief 037, part 2)", () => {
  test("Owes adds the part for books not yet returned only when there is one (step 1)", () => {
    expect(notReturnedPart(loaded({ owed: 7.2, payable: 5 }))).toBe(
      ", of which for books not yet returned: 2.20",
    );
    expect(notReturnedPart(loaded())).toBe("");
    expect(notReturnedPart(failed)).toBe("");
  });

  test("while nothing is deferred, the Check out notice counts what can be paid now (step 3)", () => {
    expect(noticeAmountOfFines({ ...fines, owed: 7, payable: 5 })).toBe(5);
  });

  test("while something is deferred, the amounts alone do not give the Check out notice (step 3)", () => {
    expect(
      noticeAmountOfFines({ ...fines, owed: 7, payable: 5, deferredOwed: 1 }),
    ).toBeUndefined();
  });

  test("from the owed charges, the notice counts those that can be paid now and are not deferred (step 3)", () => {
    expect(
      noticeAmountOfCharges([
        { ...charge, owed: 1.1 },
        { ...charge, owed: 2.2 },
        { ...charge, owed: 4, deferred: true },
        { ...charge, owed: 8, stillOnLoan: true },
        { ...charge, owed: 16, stillOnLoan: true, deferred: true },
      ]),
    ).toBe(3.3);
  });

  test("an answer without payable, or a charge without stillOnLoan, is no usable answer", () => {
    const withoutPayable: Partial<PatronFines> = { ...fines };
    delete withoutPayable.payable;
    expect(isPatronFines(withoutPayable)).toBe(false);
    const withoutStillOnLoan: Partial<Charge> = { ...charge };
    delete withoutStillOnLoan.stillOnLoan;
    expect(isChargePage({ total: 1, charges: [withoutStillOnLoan] })).toBe(
      false,
    );
  });
});
