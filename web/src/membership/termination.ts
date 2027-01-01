import { isServerFailureOrNoAnswer } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { formatAmount } from "@/fines/fines";
import type { PatronFines } from "@/fines/answers";
import { scaledValue } from "@/patronTypes/patronTypes";
import { depositNotHandedBackWarning, sumOfAmounts } from "@/patrons/display";
import type { Termination, TerminationResult } from "./answers";
import type { MembershipAnswerView } from "./membership";

/**
 * What the dialog "Terminate" says (brief 030, part 2, step 8, and part 5,
 * and brief 060, part 2, step 5). Its deposit is the deposit held, which the
 * patron's account in Koha holds, and never the deposit of the patron type.
 * This is presentation only: whether the patron may be terminated, and every
 * check of the amounts, are the backend's (rules 6 and 7).
 */

export type TerminationReason = Termination["reason"];

/** The three reasons, in the dialog's order. */
export const terminationReasons: { value: TerminationReason; label: string }[] =
  [
    { value: "deposit_withdrawn", label: "Deposit withdrawn" },
    { value: "deposit_donated", label: "Deposit donated" },
    { value: "rules_broken", label: "Rules broken" },
  ];

/** What is left of the deposit held after the fines: held − owed. */
function depositLeft({ deposit, owed }: PatronFines): number {
  return sumOfAmounts(deposit.held, -owed);
}

/**
 * The reasons that the dialog offers. "Deposit donated" is not offered when
 * the patron owes at least the deposit held, because nothing is left to donate.
 */
export function offeredReasons(fines: PatronFines): typeof terminationReasons {
  return depositLeft(fines) > 0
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

/** The line, and the disabled button, while the patron has an unpaid deposit charge (brief 060, part 2, step 5). */
export const depositUnpaidLine =
  "Take payment of the deposit on the Fines tab first.";

/** What staff must do before the patron can be terminated, or undefined when nothing stands in the way. */
export function terminationBlockedLine(
  facts: TerminationFacts,
): string | undefined {
  const lines = [
    ...(facts.loansOrReservations ? [loansOrReservationsLine] : []),
    ...(facts.fines.deposit.unpaid > 0 ? [depositUnpaidLine] : []),
  ];
  return lines.length === 0 ? undefined : lines.join(" ");
}

export const chooseReasonLine = "Choose a reason.";
export const typeTheRuleLine = "Type the rule that was broken.";
export const correctFieldLine = "Correct the field marked in red.";
export const donatedLabel = "Donated";
export const explanationLabel = "What rule was broken?";
export const terminatingLine = "Terminating…";

/**
 * The lines that the dialog shows for the chosen reason, above its field
 * (step 8). For "Deposit withdrawn", the fines are paid from the deposit held:
 * staff hand back what is left, or collect what the deposit does not cover.
 * "Deposit donated" is offered only when the deposit covers the fines. While a
 * deposit charge is unpaid, there are no lines: the amount owed then holds
 * that charge, and a line would tell staff to collect it here and not on the
 * Fines tab (`depositUnpaidLine`).
 */
export function terminationLines(
  reason: TerminationReason,
  fines: PatronFines,
): string[] {
  if (fines.deposit.unpaid > 0) {
    return [];
  }
  const held = formatAmount(fines.deposit.held);
  if (reason === "rules_broken") {
    return [`The library keeps the deposit of ${held}. The fines stay owed.`];
  }
  const left = depositLeft(fines);
  return [
    `Deposit: ${held}`,
    `Owes: ${formatAmount(fines.owed)}`,
    reason === "deposit_donated"
      ? "The fines are paid from the deposit."
      : left < 0
        ? `Collect ${formatAmount(-left)}. The deposit pays the rest.`
        : `Hand back ${formatAmount(left)}. The fines are paid from the deposit.`,
  ];
}

/** The prefilled text of the field "Donated": held − owed. */
export function initialDonated(fines: PatronFines): string {
  return formatAmount(depositLeft(fines));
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
 * - `request`: the body to send, with the amounts that the dialog shows, or
 *   `undefined` while the field is not valid;
 * - `message`: the message below the field;
 * - `blockedLine`: the line beside the disabled button;
 * - `handBack`: for "Deposit donated", the line below the field.
 * The backend repeats each check (rule 6).
 */
export function checkTermination(
  reason: TerminationReason,
  fines: PatronFines,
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
  const amounts = { owed: fines.owed, held: fines.deposit.held };
  if (reason === "deposit_withdrawn") {
    return { ...none, request: { reason, ...amounts } };
  }
  if (reason === "deposit_donated") {
    const left = depositLeft(fines);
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
      request: { reason, ...amounts, donated },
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
  return { ...none, request: { reason, ...amounts, explanation } };
}

/**
 * What the dialog shows after "Terminate" (part 5, and brief 060, part 5):
 * - `done`: the patron is terminated, and every entry was recorded. The line
 *   names the payment of what the patron owed above the deposit held.
 * - `refused`: nothing was written. After a 409, such as
 *   `patrons.owed_changed`, the dialog reads the amounts again and shows the
 *   new ones.
 * - `stopped`: after a server failure or no answer, the attribute may have
 *   been written; after `stoppedAt` "deposit", the patron is terminated but
 *   the deposit is not recorded in full; after `stoppedAt` "payment", or a
 *   payment that Koha did not confirm, the patron is terminated but the fines
 *   are not recorded as paid. The dialog no longer offers "Terminate".
 *
 * `amounts` are the amounts that the request sent.
 */
export function terminationAnswerView(
  outcome: Outcome<TerminationResult>,
  amounts: Pick<Termination, "owed" | "held">,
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
      line: "Reload the page and check the status. If it shows Terminated, open the Fines tab and press Finish before you hand back money.",
    };
  }
  const result = outcome.data;
  if (result.stoppedAt === "deposit") {
    return {
      kind: "stopped",
      failure: undefined,
      line: depositNotHandedBackWarning,
    };
  }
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
        ? `Patron terminated. ${formatAmount(sumOfAmounts(amounts.owed, -amounts.held))} recorded as paid.`
        : "Patron terminated.",
  };
}
