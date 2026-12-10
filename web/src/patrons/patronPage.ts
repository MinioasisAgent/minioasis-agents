import {
  failureText,
  isServerFailureOrNoAnswer,
  type Failure,
} from "@/api/failure";
import type { Outcome } from "@/api/settle";
import {
  fieldOfFailure,
  focusAfterFailedAdd,
  type FocusAfterFailedAdd,
  type PatronField,
  type PatronFormValues,
} from "./addPatronForm";
import type { PatronRecord } from "./answers";
import { dash, formatCardNumber } from "./display";

/**
 * What the top of the patron's page and the line beside its buttons say
 * (brief 017, part 2, steps 1 and 4 to 7). This is presentation only: whether
 * the patron has expired is Koha's own value, and every check of a save is
 * the backend's.
 */

function held(value: string | null): value is string {
  return value !== null && value !== "";
}

/** The page title: last name, first name, and Chinese name, as in the patrons list (brief 016). */
export function patronTitle(record: PatronRecord | undefined): string {
  if (record === undefined) {
    return "Patron";
  }
  const lastAndFirst = [record.lastName, record.firstName]
    .filter(held)
    .join(", ");
  const name = [lastAndFirst, record.chineseName].filter(held).join(" ");
  return name === "" ? "Patron" : name;
}

/** "Card 0123": the card number with at least four digits, or a dash when Koha holds none. */
export function cardLine(record: PatronRecord): string {
  return `Card ${held(record.cardNumber) ? formatCardNumber(record.cardNumber) : dash}`;
}

/** "Membership {date enrolled} to {expiry date}". */
export function membershipLine(record: PatronRecord): string {
  const shown = (value: string | null) => (held(value) ? value : dash);
  return `Membership ${shown(record.dateEnrolled)} to ${shown(record.expiryDate)}`;
}

export const savingLine = "Saving…";
export const changesSavedLine = "Changes saved.";
export const noChangesLine = "No changes to save.";
export const correctFieldsLine = "Correct the fields marked in red to save.";
export const leaveWithUnsavedChangesQuestion =
  "You have unsaved changes. Leave this page?";

/** The line after a server failure, or no usable answer, to a save (brief 009, part 2, step 8). */
export const mayNotHaveBeenSavedLine =
  "The changes may not have been saved. Choose Save changes again: saving the same values twice is safe.";

/**
 * What the page knows when it draws the line beside "Discard changes" and
 * "Save changes":
 * - `hasRecord`: the record and both lists have arrived, so the fields hold it.
 * - `saving`: a save, or the read of the patron after it, is running.
 * - `saved`: the last save succeeded, and no field has changed since.
 * - `changed`: how many fields differ from the record.
 * - `valid`: whether every field passes its check.
 */
export interface SaveState {
  hasRecord: boolean;
  saving: boolean;
  saved: boolean;
  changed: number;
  valid: boolean;
}

/** Whether "Save changes" is enabled: at least one field has changed, and every field is valid (FE-007). */
export function canSave(state: SaveState): boolean {
  return state.hasRecord && state.changed > 0 && state.valid;
}

/** Whether "Discard changes" is enabled: a field has changed (step 4). */
export function canDiscard(state: SaveState): boolean {
  return state.hasRecord && state.changed > 0;
}

/**
 * The line below the two buttons (steps 4 to 6), or `undefined` while there
 * is no record to change and nothing was saved.
 */
export function saveLine(state: SaveState): string | undefined {
  if (state.saving) {
    return savingLine;
  }
  if (!state.hasRecord || state.changed === 0) {
    if (state.saved) {
      return changesSavedLine;
    }
    return state.hasRecord ? noChangesLine : undefined;
  }
  if (!state.valid) {
    return correctFieldsLine;
  }
  return state.changed === 1
    ? "1 change is ready to save."
    : `${String(state.changed)} changes are ready to save.`;
}

/**
 * The field that a refused save names, with the backend's text, which the
 * page shows below that field (step 7): an invalid field (brief 003, part 2,
 * step 5), or the IC that another patron has (step 6). Any other failure
 * names no field.
 */
export function fieldMessageOfFailure(
  failure: Failure,
): { field: PatronField; message: string } | undefined {
  const field =
    failure.kind === "problem" &&
    failure.status === 409 &&
    failure.code === "patrons.ic_already_registered"
      ? "ic"
      : fieldOfFailure(failure);
  if (field === undefined) {
    return undefined;
  }
  const { title, detail } = failureText(failure);
  return { field, message: detail ?? title };
}

/**
 * What the page does with the answer to a save (steps 6 and 7):
 * - `saved`: the page reads the patron again, the fields take the values
 *   that Koha now holds, and the line says "Changes saved.".
 * - `refused`: the backend refused the save, for an invalid field, an IC
 *   that another patron has, or a patron that no longer exists. The panel
 *   shows the failure, and a field that it names shows the backend's text.
 * - `failed`: a server failure or no answer. The save may have been done, so
 *   the panel adds the line of brief 009, step 8.
 *
 * After a refusal or a failure, `saved` is false, so the line does not say
 * "Changes saved.", and the fields keep what staff typed.
 */
export type SaveAnswerView =
  | { kind: "saved"; saved: true }
  | {
      kind: "refused" | "failed";
      saved: false;
      values: PatronFormValues;
      failure: Failure;
      afterFailure: string | undefined;
      fieldMessage: { field: PatronField; message: string } | undefined;
      focus: FocusAfterFailedAdd;
    };

export function saveAnswerView(
  answer: Outcome<undefined>,
  typed: PatronFormValues,
): SaveAnswerView {
  if (answer.ok) {
    return { kind: "saved", saved: true };
  }
  const { failure } = answer;
  const failed = isServerFailureOrNoAnswer(failure);
  return {
    kind: failed ? "failed" : "refused",
    saved: false,
    values: typed,
    failure,
    afterFailure: failed ? mayNotHaveBeenSavedLine : undefined,
    fieldMessage: fieldMessageOfFailure(failure),
    focus: focusAfterFailedAdd(failure),
  };
}
