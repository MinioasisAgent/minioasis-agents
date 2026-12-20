import { isServerFailureOrNoAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";

/**
 * The buttons "Mark lost" and "Found" of the title's page (brief 031, part 2,
 * steps 2 to 4). The backend decides whether a copy may change; this module
 * only chooses which button a row shows and what the section shows after the
 * answer.
 */

/**
 * The button of a copy, by its statuses: "Mark lost" for a copy that is
 * neither checked out nor lost, "Found" for a lost copy that is not checked
 * out, and none for a copy that is checked out.
 */
export function lostButtonOf(
  status: readonly string[],
): "mark-lost" | "found" | undefined {
  if (status.includes("checked_out")) {
    return undefined;
  }
  return status.includes("lost") ? "found" : "mark-lost";
}

/**
 * Whether a copy has "Repaired": a copy whose statuses include "damaged",
 * whether or not it is on loan or lost (brief 044, part 2, step 8, and rule
 * 6).
 */
export function hasRepairedButton(status: readonly string[]): boolean {
  return status.includes("damaged");
}

/** The question before a copy is marked lost (step 2). */
export function markLostQuestion(barcode: string): string {
  return `Mark copy ${barcode} as lost?`;
}

/**
 * The text that follows a server failure or no usable answer to "Mark lost",
 * "Found" (step 4), or "Repaired" (brief 044, part 2, step 8). Brief 035,
 * part 1, steps 1 and 3, replaced the wording that names Koha.
 */
export const lostChangeMayNotHaveBeenSavedText =
  "The change may not have been saved. The table now shows the copy's current status.";

/**
 * What the section "Copies" shows under the list after "Mark lost",
 * "Found" (steps 2 to 4), or "Repaired" (brief 044, part 2, step 8). A success shows nothing: the reloaded list shows
 * the copy's new status. After every answer the list reloads, so that it
 * shows the copy as Koha holds it.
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
