import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { TerminationResult } from "./answers";
import { terminationAnswerView, terminationLines } from "./termination";

/** The dialog "Terminate" (brief 030, part 2, step 8, and part 5). */

describe("the lines of the dialog (step 8)", () => {
  test("Deposit withdrawn hands back what the fines leave of the deposit", () => {
    expect(terminationLines("deposit_withdrawn", 50, 12.35)).toEqual([
      "Deposit: 50.00",
      "Owes: 12.35",
      "Hand back 37.65. The fines are paid from the deposit.",
    ]);
  });

  test("Deposit withdrawn hands back the whole deposit when nothing is owed", () => {
    expect(terminationLines("deposit_withdrawn", 50, 0)[2]).toBe(
      "Hand back 50.00. The fines are paid from the deposit.",
    );
  });

  test("Deposit withdrawn collects what the deposit does not cover", () => {
    expect(terminationLines("deposit_withdrawn", 50, 62.1)[2]).toBe(
      "Collect 12.10. The deposit pays the rest.",
    );
  });

  test("Rules broken keeps the deposit and the fines", () => {
    expect(terminationLines("rules_broken", 50, 12.35)).toEqual([
      "The library keeps the deposit. The fines stay owed.",
    ]);
  });
});

const result: TerminationResult = { payment: "recorded", stoppedAt: null };
const answer = (data: TerminationResult) =>
  terminationAnswerView({ ok: true, data }, 12.35);

describe("the answer to Terminate (part 5)", () => {
  test("a finished termination with a payment gives the line above the card", () => {
    expect(answer(result)).toEqual({
      kind: "done",
      line: "Patron terminated. 12.35 recorded as paid.",
    });
  });

  test("a finished termination without a payment says only that", () => {
    expect(answer({ payment: "none", stoppedAt: null })).toEqual({
      kind: "done",
      line: "Patron terminated.",
    });
  });

  test.each<TerminationResult>([
    { payment: "not_confirmed", stoppedAt: "payment" },
    { payment: "not_confirmed", stoppedAt: null },
  ])(
    "a stop at the payment tells staff to pay before handing back (%o)",
    (data) => {
      expect(answer(data)).toEqual({
        kind: "stopped",
        failure: undefined,
        line: "The patron is terminated, but the fines could not be recorded as paid. Use Pay on the Fines tab before you hand back any money.",
      });
    },
  );

  test.each<Failure>([
    { kind: "internal", status: 503, traceId: "00-abc-01-00" },
    noAnswer,
  ])(
    "a failure at the attribute tells staff to check the status (%o)",
    (failure) => {
      expect(terminationAnswerView({ ok: false, failure }, 12.35)).toEqual({
        kind: "stopped",
        failure,
        line: "Reload the page and check the status before you try again. If it shows Terminated, use Pay on the Fines tab before you hand back money.",
      });
    },
  );

  test("patrons.owed_changed is a refusal after which the dialog reads the new amounts", () => {
    const failure: Failure = {
      kind: "problem",
      status: 409,
      title: "The amount owed has changed",
      detail: "Check the new amounts.",
      code: "patrons.owed_changed",
    };
    expect(terminationAnswerView({ ok: false, failure }, 12.35)).toEqual({
      kind: "refused",
      failure,
      reload: true,
    });
  });

  test("a 400 is a refusal that reads nothing again", () => {
    const failure: Failure = {
      kind: "problem",
      status: 400,
      title: "Invalid request",
      code: "patrons.invalid_request",
    };
    expect(terminationAnswerView({ ok: false, failure }, 12.35)).toEqual({
      kind: "refused",
      failure,
      reload: false,
    });
  });
});
