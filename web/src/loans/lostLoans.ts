import { isServerFailureOrNoAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { formatAmount } from "@/fines/fines";
import type { Loan } from "./answers";
import { shown } from "./loans";

/**
 * What "Lost" in "Books on loan" shows (brief 039, part 2, steps 1 to 6).
 * This is presentation only: the charge, whether the loan may be marked
 * lost, and the three writes to Koha are the backend's (FE-002).
 */

export const noPriceLine =
  "This copy has no price. Add its price on the title's page first.";

/** The status line under the table while the request runs. Brief 031 shows the same line for the same action. */
export const markingLostLine = "Marking the copy as lost…";

/**
 * What `LeaveGuard` asks while "Mark lost" runs. Closing or reloading the tab
 * then can stop the backend's three writes half-way, and navigating inside
 * Minioasis hides the answer, so staff are asked first.
 */
export function leaveWhileMarkingLostQuestion(barcode: string | null): string {
  return `Copy ${shown(barcode)} is still being marked lost. Leave this page?`;
}

/**
 * Sends "Mark lost" with the leave guard up: `guard` receives `question`
 * before the request starts and `undefined` as soon as it settles, whatever
 * the outcome.
 */
export async function sendGuarded(
  question: string,
  send: () => Promise<Outcome<undefined>>,
  guard: (question: string | undefined) => void,
): Promise<Outcome<undefined>> {
  guard(question);
  const outcome = await send();
  guard(undefined);
  return outcome;
}

/** The sentence that follows a server failure or no usable answer (step 6). */
export const mayHaveStoppedHalfWayText =
  "The change may have stopped half-way. Wait one minute. If the book is still in Books on loan, press Lost again. If it is gone, open the title's page and check that the copy shows Lost; if it does not, press Mark lost there.";

/**
 * What a press of "Lost" does: it asks the question of step 2, or, for a
 * copy without a price, shows the line of step 4 and sends nothing.
 */
export type LostPress =
  { kind: "ask"; question: string; charge: number } | { kind: "no-price" };

export function lostPress(loan: Loan): LostPress {
  if (loan.lostCharge === null) {
    return { kind: "no-price" };
  }
  return {
    kind: "ask",
    charge: loan.lostCharge,
    question: `Mark copy ${shown(loan.barcode)} as lost? The patron will owe ${formatAmount(loan.lostCharge)} for it, on top of any late fine.`,
  };
}

/**
 * What "Books on loan" shows after "Lost":
 * - `none`: nothing, before the first press and while a request runs.
 * - `no-price`: the line of step 4, under the table.
 * - `marked`: the line of step 3, above the table.
 * - `refused`: a Problem Details answer, such as the 400, 404, and 409
 *   answers of part 3, with its title and detail, under the table (step 5).
 * - `failed`: a server failure or no usable answer, under the table, with
 *   `mayHaveStoppedHalfWayText` (step 6).
 */
export type LostLoanView =
  | { kind: "none" }
  | { kind: "no-price" }
  | { kind: "marked"; line: string }
  | { kind: "refused"; failure: Failure }
  | { kind: "failed"; failure: Failure };

export const noLostLoanView: LostLoanView = { kind: "none" };

/**
 * The view after the answer to "Mark lost" for a loan with this barcode and
 * this `lostCharge`, the charge that the question showed.
 */
export function lostLoanView(
  barcode: string | null,
  charge: number,
  outcome: Outcome<undefined>,
): LostLoanView {
  if (outcome.ok) {
    return {
      kind: "marked",
      line: `Copy ${shown(barcode)} is marked lost. The patron owes ${formatAmount(charge)} for it.`,
    };
  }
  const { failure } = outcome;
  return isServerFailureOrNoAnswer(failure)
    ? { kind: "failed", failure }
    : { kind: "refused", failure };
}

/**
 * What loads again after the answer: only the table after a refusal (step
 * 5); the table, "Owes", and the patron's status after a success or a
 * failure, which may have charged the patron (steps 3 and 6).
 */
export function reloadsAfterLost(view: LostLoanView): "table" | "all" {
  return view.kind === "refused" ? "table" : "all";
}

/** Whether "Lost" is hidden in the loan's row for one minute (step 6). */
export function holdsLostButton(view: LostLoanView): boolean {
  return view.kind === "failed";
}
