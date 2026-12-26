import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { TerminationResult } from "./answers";
import {
  checkTermination,
  offeredReasons,
  terminationAnswerView,
  terminationLines,
  type TerminationInput,
} from "./termination";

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

  test("Deposit donated shows the amounts and pays the fines from the deposit", () => {
    expect(terminationLines("deposit_donated", 50, 12.35)).toEqual([
      "Deposit: 50.00",
      "Owes: 12.35",
      "The fines are paid from the deposit.",
    ]);
  });

  test("Rules broken keeps the deposit and the fines", () => {
    expect(terminationLines("rules_broken", 50, 12.35)).toEqual([
      "The library keeps the deposit. The fines stay owed.",
    ]);
  });
});

describe("the reasons that the dialog offers (step 8)", () => {
  const values = (deposit: number, owed: number) =>
    offeredReasons(deposit, owed).map((entry) => entry.label);

  test("all three reasons while the patron owes less than the deposit", () => {
    expect(values(50, 49.99)).toEqual([
      "Deposit withdrawn",
      "Deposit donated",
      "Rules broken",
    ]);
  });

  test.each([50, 62.1])(
    "no donation when the patron owes %d of a deposit of 50",
    (owed) => {
      expect(values(50, owed)).toEqual(["Deposit withdrawn", "Rules broken"]);
    },
  );
});

describe("the fields of the dialog (step 8)", () => {
  const input = (values: Partial<TerminationInput> = {}): TerminationInput => ({
    donated: "37.65",
    explanation: "",
    ...values,
  });
  const check = (
    reason: Parameters<typeof checkTermination>[0],
    values: Partial<TerminationInput> = {},
  ) => checkTermination(reason, 50, 12.35, input(values));

  test("Deposit withdrawn sends only the reason and the amount owed", () => {
    expect(check("deposit_withdrawn")).toEqual({
      request: { reason: "deposit_withdrawn", owed: 12.35 },
      message: undefined,
      blockedLine: undefined,
      handBack: undefined,
    });
  });

  test.each([
    ["37.65", 37.65, "Hand back 0.00."],
    ["0.01", 0.01, "Hand back 37.64."],
    ["20", 20, "Hand back 17.65."],
    [" 1.10 ", 1.1, "Hand back 36.55."],
  ])(
    "Deposit donated sends %s and says what to hand back",
    (text, donated, handBack) => {
      expect(check("deposit_donated", { donated: text })).toEqual({
        request: { reason: "deposit_donated", owed: 12.35, donated },
        message: undefined,
        blockedLine: undefined,
        handBack,
      });
    },
  );

  test.each(["", "0", "0.00", "-1", "37.66", "1.005", "abc"])(
    "Deposit donated refuses %o with the range below the field",
    (text) => {
      expect(check("deposit_donated", { donated: text })).toEqual({
        request: undefined,
        message: "Type an amount from 0.01 to 37.65.",
        blockedLine: "Correct the field marked in red.",
        handBack: undefined,
      });
    },
  );

  test("Rules broken waits for the rule that was broken", () => {
    expect(check("rules_broken", { explanation: "  \n " })).toEqual({
      request: undefined,
      message: undefined,
      blockedLine: "Type the rule that was broken.",
      handBack: undefined,
    });
  });

  test("Rules broken sends the trimmed text of up to 200 characters", () => {
    const text = "é".repeat(200);
    expect(check("rules_broken", { explanation: ` ${text}\n` })).toEqual({
      request: { reason: "rules_broken", owed: 12.35, explanation: text },
      message: undefined,
      blockedLine: undefined,
      handBack: undefined,
    });
  });

  test("Rules broken refuses more than 200 characters below the field", () => {
    expect(check("rules_broken", { explanation: "a".repeat(201) })).toEqual({
      request: undefined,
      message: "Type at most 200 characters.",
      blockedLine: "Correct the field marked in red.",
      handBack: undefined,
    });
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
