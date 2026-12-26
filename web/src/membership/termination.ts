import { isServerFailureOrNoAnswer } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { formatAmount } from "@/fines/fines";
import type { PatronFines } from "@/fines/answers";
import { scaledValue } from "@/patronTypes/patronTypes";
import { sumOfAmounts } from "@/patrons/display";
import type { Termination, TerminationResult } from "./answers";
import type { MembershipAnswerView } from "./membership";

/**
 * What the dialog "Terminate" says (brief 030, part 2, step 8, and part 5).
 * This is presentation only: whether the patron may be terminated, and every
 * check of the amount owed, are the backend's (rules 6 and 7).
 */

export type TerminationReason = Termination["reason"];

/** The three reasons, in the dialog's order. */
export const terminationReasons: { value: TerminationReason; label: string }[] =
  [
    { value: "deposit_withdrawn", label: "Deposit withdrawn" },
    { value: "deposit_donated", label: "Deposit donated" },
    { value: "rules_broken", label: "Rules broken" },
  ];

/** What is left of the deposit after the fines: deposit − owed. */
function depositLeft(deposit: number, owed: number): number {
  return sumOfAmounts(deposit, -owed);
}

/**
 * The reasons that the dialog offers. "Deposit donated" is not offered when
 * the patron owes at least the deposit, because nothing is left to donate.
 */
export function offeredReasons(
  deposit: number,
  owed: number,
): typeof terminationReasons {
  return depositLeft(deposit, owed) > 0
    ? terminationReasons
    : terminationReasons.filter((entry) => entry.value !== "deposit_donated");
}

/**
 * What the dialog reads when it opens and after a refusal: the amounts of
 * brief 022, and whether the patron has a book on loan or a reservation.
 */
export interface TerminationFacts {
  fines: PatronFines;
  loansOrReservations: boolean;
}

/** The line, and the disabled button, while the patron has books on loan or reservations (step 8). */
export const loansOrReservationsLine =
  "Check in the patron's books and cancel the reservations first.";

export const chooseReasonLine = "Choose a reason.";
export const typeTheRuleLine = "Type the rule that was broken.";
export const correctFieldLine = "Correct the field marked in red.";
export const donatedLabel = "Donated";
export const explanationLabel = "What rule was broken?";
export const terminatingLine = "Terminating…";

/**
 * The lines that the dialog shows for the chosen reason, above its field
 * (step 8). For "Deposit withdrawn", the fines are paid from the deposit:
 * staff hand back what is left, or collect what the deposit does not cover.
 * "Deposit donated" is offered only when the deposit covers the fines.
 */
export function terminationLines(
  reason: TerminationReason,
  deposit: number,
  owed: number,
): string[] {
  if (reason === "rules_broken") {
    return ["The library keeps the deposit. The fines stay owed."];
  }
  const left = depositLeft(deposit, owed);
  return [
    `Deposit: ${formatAmount(deposit)}`,
    `Owes: ${formatAmount(owed)}`,
    reason === "deposit_donated"
      ? "The fines are paid from the deposit."
      : left < 0
        ? `Collect ${formatAmount(-left)}. The deposit pays the rest.`
        : `Hand back ${formatAmount(left)}. The fines are paid from the deposit.`,
  ];
}

/** The prefilled text of the field "Donated": deposit − owed. */
export function initialDonated(deposit: number, owed: number): string {
  return formatAmount(depositLeft(deposit, owed));
}

/** What staff typed in the field of the chosen reason. */
export interface TerminationInput {
  donated: string;
  explanation: string;
}

/** The longest explanation, in characters after trimming (rule 6, decision 10). */
const explanationMaxLength = 200;

/**
 * The check of the dialog's field for the chosen reason (step 8, FE-007):
 * - `request`: the body to send, or `undefined` while the field is not valid;
 * - `message`: the message below the field;
 * - `blockedLine`: the line beside the disabled button;
 * - `handBack`: for "Deposit donated", the line below the field.
 * The backend repeats each check (rule 6).
 */
export function checkTermination(
  reason: TerminationReason,
  deposit: number,
  owed: number,
  input: TerminationInput,
): {
  request: Termination | undefined;
  message: string | undefined;
  blockedLine: string | undefined;
  handBack: string | undefined;
} {
  const none = {
    message: undefined,
    blockedLine: undefined,
    handBack: undefined,
  };
  if (reason === "deposit_withdrawn") {
    return { ...none, request: { reason, owed } };
  }
  if (reason === "deposit_donated") {
    const left = depositLeft(deposit, owed);
    const cents = scaledValue(input.donated.trim(), 2);
    if (
      cents === undefined ||
      cents < 1n ||
      cents > BigInt(Math.round(left * 100))
    ) {
      return {
        ...none,
        request: undefined,
        message: `Type an amount from 0.01 to ${formatAmount(left)}.`,
        blockedLine: correctFieldLine,
      };
    }
    const donated = Number(cents) / 100;
    return {
      ...none,
      request: { reason, owed, donated },
      handBack: `Hand back ${formatAmount(sumOfAmounts(left, -donated))}.`,
    };
  }
  const explanation = input.explanation.trim();
  if (explanation === "") {
    return { ...none, request: undefined, blockedLine: typeTheRuleLine };
  }
  if (explanation.length > explanationMaxLength) {
    return {
      ...none,
      request: undefined,
      message: `Type at most ${String(explanationMaxLength)} characters.`,
      blockedLine: correctFieldLine,
    };
  }
  return { ...none, request: { reason, owed, explanation } };
}

/**
 * What the dialog shows after "Terminate" (part 5):
 * - `done`: the patron is terminated, and every payment was recorded.
 * - `refused`: nothing was written. After a 409, such as
 *   `patrons.owed_changed`, the dialog reads the amounts again and shows the
 *   new ones.
 * - `stopped`: after a server failure or no answer, the attribute may have
 *   been written; after `stoppedAt` "payment", or a payment that Koha did not
 *   confirm, the patron is terminated but the fines are not recorded as paid.
 *   The dialog no longer offers "Terminate".
 */
export function terminationAnswerView(
  outcome: Outcome<TerminationResult>,
  owed: number,
): MembershipAnswerView {
  if (!outcome.ok) {
    const { failure } = outcome;
    if (!isServerFailureOrNoAnswer(failure)) {
      return {
        kind: "refused",
        failure,
        reload: failure.kind === "problem" && failure.status === 409,
      };
    }
    return {
      kind: "stopped",
      failure,
      line: "Reload the page and check the status before you try again. If it shows Terminated, use Pay on the Fines tab before you hand back money.",
    };
  }
  const result = outcome.data;
  if (result.stoppedAt === "payment" || result.payment === "not_confirmed") {
    return {
      kind: "stopped",
      failure: undefined,
      line: "The patron is terminated, but the fines could not be recorded as paid. Use Pay on the Fines tab before you hand back any money.",
    };
  }
  return {
    kind: "done",
    line:
      result.payment === "recorded"
        ? `Patron terminated. ${formatAmount(owed)} recorded as paid.`
        : "Patron terminated.",
  };
}
