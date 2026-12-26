import { isServerFailureOrNoAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";

/**
 * "Mark lost" and "Found" of the title's page (brief 031, part 2, steps 2 to
 * 4). The backend decides whether a copy may change; this module only holds
 * the questions and what the section shows after the answer. "Repaired" (brief
 * 044, part 2, step 8), "Withdraw", and "Put back" (brief 055, part 2, steps
 * 2 to 4) show their answers in the same way.
 */

/** The question before a copy is marked lost (step 2). */
export function markLostQuestion(barcode: string): string {
  return `Mark copy ${barcode} as lost?`;
}

/** The question before a lost copy is marked found (step 3). */
export function markFoundQuestion(barcode: string): string {
  return `Mark copy ${barcode} as found?`;
}

/**
 * The text that follows a server failure or no usable answer to a change of a
 * copy's status (step 4). Brief 035, part 1, steps 1 and 3, replaced the
 * wording that names Koha.
 */
export const lostChangeMayNotHaveBeenSavedText =
  "The change may not have been saved. The table now shows the copy's current status.";

/**
 * What the section "Copies" shows under the list after a change of a copy's
 * status (step 4). A success shows nothing: the reloaded list shows the
 * copy's new status. After every answer the list reloads, so that it shows
 * the copy as Koha holds it.
 */
export type LostChangeView =
  | { kind: "none" }
  | { kind: "refused"; failure: Failure }
  | { kind: "unknown"; failure: Failure };

export function lostChangeView(outcome: Outcome<undefined>): LostChangeView {
  if (outcome.ok) {
    return { kind: "none" };
  }
  return isServerFailureOrNoAnswer(outcome.failure)
    ? { kind: "unknown", failure: outcome.failure }
    : { kind: "refused", failure: outcome.failure };
}
