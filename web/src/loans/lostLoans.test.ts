import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import { dash } from "@/patrons/display";
import type { Outcome } from "@/api/settle";
import type { Loan } from "./answers";
import {
  holdsLostButton,
  leaveWhileMarkingLostQuestion,
  lostLoanView,
  lostPress,
  reloadsAfterLost,
  sendGuarded,
} from "./lostLoans";

const loan: Loan = {
  itemId: "232",
  bibliographicRecordId: "233",
  barcode: "MO-0001",
  title: "The Little Prince",
  checkoutDate: "2026-12-09T10:15:00+08:00",
  dueDate: "2026-12-23",
  overdue: false,
  renewals: 1,
  lost: false,
  lostCharge: 50,
};

const problem = (status: number, code: string): Failure => ({
  kind: "problem",
  status,
  title: "Title",
  detail: "Detail.",
  code,
});

describe("a press of Lost (brief 039, part 2, steps 2 and 4)", () => {
  test.each([
    [50, "50.00"],
    [12.5, "12.50"],
    [7.25, "7.25"],
  ])(
    "a charge of %d asks the question with %s, two decimals",
    (charge, text) => {
      expect(lostPress({ ...loan, lostCharge: charge })).toEqual({
        kind: "ask",
        charge,
        question: `Mark copy MO-0001 as lost? The patron will owe ${text} for it, on top of any late fine.`,
      });
    },
  );

  test("a barcode that Koha does not hold is a dash", () => {
    const press = lostPress({ ...loan, barcode: null });

    expect(press.kind === "ask" && press.question).toMatch(
      new RegExp(`^Mark copy ${dash} as lost\\?`),
    );
  });

  test("a copy without a price asks nothing and shows the no-price line", () => {
    expect(lostPress({ ...loan, lostCharge: null })).toEqual({
      kind: "no-price",
    });
  });
});

describe("the answer to Mark lost", () => {
  test("a success shows the line of step 3 above the table, and reloads the table, Owes, and the status", () => {
    const view = lostLoanView("MO-0001", 37.5, { ok: true, data: undefined });

    expect(view).toEqual({
      kind: "marked",
      line: "Copy MO-0001 is marked lost. The patron owes 37.50 for it.",
    });
    expect(reloadsAfterLost(view)).toBe("all");
    expect(holdsLostButton(view)).toBe(false);
  });

  test.each([
    [400, "patrons.invalid_identifier"],
    [400, "lost.invalid_identifier"],
    [404, "patrons.not_found"],
    [404, "lost.not_on_loan"],
    [409, "lost.no_price"],
    [409, "lost.reserved"],
  ])(
    "a %i %s is shown as it is under the table, and reloads only the table (step 5)",
    (status, code) => {
      const failure = problem(status, code);
      const view = lostLoanView("MO-0001", 50, { ok: false, failure });

      expect(view).toEqual({ kind: "refused", failure });
      expect(reloadsAfterLost(view)).toBe("table");
      expect(holdsLostButton(view)).toBe(false);
    },
  );

  test.each<[string, Failure]>([
    [
      "a masked server failure",
      { kind: "internal", status: 500, traceId: "t" },
    ],
    ["no usable answer", noAnswer],
    ["another server failure", problem(504, "other")],
  ])(
    "%s may have stopped half-way: Lost is hidden for a minute, and everything reloads (step 6)",
    (_, failure) => {
      const view = lostLoanView("MO-0001", 50, { ok: false, failure });

      expect(view).toEqual({ kind: "failed", failure });
      expect(reloadsAfterLost(view)).toBe("all");
      expect(holdsLostButton(view)).toBe(true);
    },
  );
});

describe("the leave guard while Mark lost runs", () => {
  test("asks about the copy by its barcode", () => {
    expect(leaveWhileMarkingLostQuestion("MO-0001")).toBe(
      "Copy MO-0001 is still being marked lost. Leave this page?",
    );
  });

  test("shows a dash for a barcode that Koha does not hold", () => {
    expect(leaveWhileMarkingLostQuestion(null)).toBe(
      `Copy ${dash} is still being marked lost. Leave this page?`,
    );
  });

  test.each<[string, Outcome<undefined>]>([
    ["a success", { ok: true, data: undefined }],
    ["a refusal", { ok: false, failure: problem(409, "lost.reserved") }],
    ["a server failure", { ok: false, failure: noAnswer }],
  ])(
    "is shown while the request runs, and gone after %s",
    async (_, outcome) => {
      let answer: (outcome: Outcome<undefined>) => void = () => undefined;
      const sent = new Promise<Outcome<undefined>>((resolve) => {
        answer = resolve;
      });
      const guards: (string | undefined)[] = [];

      const settled = sendGuarded(
        "Leave?",
        () => sent,
        (question) => {
          guards.push(question);
        },
      );
      await Promise.resolve();

      expect(guards).toEqual(["Leave?"]);

      answer(outcome);

      await expect(settled).resolves.toBe(outcome);
      expect(guards).toEqual(["Leave?", undefined]);
    },
  );
});
