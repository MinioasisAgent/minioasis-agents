import { isServerFailureOrNoAnswer } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { formatAmount } from "@/fines/fines";
import type { PatronFines } from "@/fines/answers";
import { sumOfAmounts } from "@/patrons/display";
import type { Termination, TerminationResult } from "./answers";
import type { MembershipAnswerView } from "./membership";

/**
 * What the dialog "Terminate" says (brief 030, part 2, step 8, and part 5).
 * This is presentation only: whether the patron may be terminated, and every
 * check of the amount owed, are the backend's (rules 6 and 7).
 */

export type TerminationReason = Termination["reason"];

/** The two reasons, in the dialog's order. */
export const terminationReasons: { value: TerminationReason; label: string }[] =
  [
    { value: "deposit_withdrawn", label: "Deposit withdrawn" },
    { value: "rules_broken", label: "Rules broken" },
  ];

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
export const terminatingLine = "Terminating…";

/**
 * The lines that the dialog shows for the chosen reason (step 8). For
 * "Deposit withdrawn", the fines are paid from the deposit: staff hand back
 * what is left, or collect what the deposit does not cover.
 */
export function terminationLines(
  reason: TerminationReason,
  deposit: number,
  owed: number,
): string[] {
  if (reason === "rules_broken") {
    return ["The library keeps the deposit. The fines stay owed."];
  }
  const left = sumOfAmounts(deposit, -owed);
  return [
    `Deposit: ${formatAmount(deposit)}`,
    `Owes: ${formatAmount(owed)}`,
    left < 0
      ? `Collect ${formatAmount(-left)}. The deposit pays the rest.`
      : `Hand back ${formatAmount(left)}. The fines are paid from the deposit.`,
  ];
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
