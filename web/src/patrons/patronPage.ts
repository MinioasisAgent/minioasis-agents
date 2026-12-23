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
  type PatronDetailsValues,
  type PatronField,
} from "./addPatronForm";
import { dateTimeText } from "@/lib/dateTime";
import type { PatronRecord, PatronType } from "./answers";
import { dash, formatCardNumber } from "./display";

/**
 * What the summary card of the patron's page and the edit dialog say (brief
 * 020, part 2, steps 1 to 4, which keep brief 017, part 2, steps 3 to 7).
 * This is presentation only: whether the patron has expired is Koha's own
 * value, and every check of a save is the backend's.
 */

function held(value: string | null | undefined): value is string {
  return value !== null && value !== undefined && value !== "";
}

/** Last name, first name, and Chinese name, as in the patrons list (brief 016), or "" when Koha holds none. */
function patronName(record: PatronRecord): string {
  const lastAndFirst = [record.lastName, record.firstName]
    .filter(held)
    .join(", ");
  return [lastAndFirst, record.chineseName].filter(held).join(" ");
}

/** The page title: the patron's name, or "Patron" before the record arrives and for a record without a name. */
export function patronTitle(record: PatronRecord | undefined): string {
  const name = record === undefined ? "" : patronName(record);
  return name === "" ? "Patron" : name;
}

/**
 * The values of the summary card (step 1), each as staff see it, with a dash
 * for a value that Koha does not hold. A patron type is shown by its name;
 * one that is not in its list is shown by its code.
 */
export interface PatronSummary {
  /** The card number with at least four digits: `123` is `0123`. */
  card: string;
  name: string;
  /** The date enrolled in Koha, shown as "Registration date" (brief 024, step 1). */
  registrationDate: string;
  /** The expiry date in Koha, shown as "Expiration date" (brief 024, step 1). */
  expirationDate: string;
  /** Koha's last change of the patron, `YYYY-MM-DD HH:mm` (brief 034, part 2, step 6). */
  lastModified: string;
  patronType: string;
  /** The whole note, or a dash when there is none. */
  note: string;
}

export function patronSummary(
  record: PatronRecord,
  patronTypes: readonly PatronType[],
): PatronSummary {
  const shown = (value: string | null | undefined) =>
    held(value) ? value : dash;
  const name = patronName(record);
  return {
    card: held(record.cardNumber) ? formatCardNumber(record.cardNumber) : dash,
    name: name === "" ? dash : name,
    registrationDate: shown(record.dateEnrolled),
    expirationDate: shown(record.expiryDate),
    lastModified: dateTimeText(record.lastModified),
    patronType:
      patronTypes.find((entry) => entry.id === record.patronTypeId)?.name ??
      shown(record.patronTypeId),
    note: shown(record.note),
  };
}

export const savingLine = "Saving…";
export const changesSavedLine = "Changes saved.";
export const noChangesLine = "No changes to save.";
export const correctFieldsLine = "Correct the fields marked in red to save.";
export const discardChangesQuestion = "Discard your changes?";
export const leaveWithUnsavedChangesQuestion =
  "You have unsaved changes. Leave this page?";

/** The line after a server failure, or no usable answer, to a save (brief 009, part 2, step 8). */
export const mayNotHaveBeenSavedLine =
  "The changes may not have been saved. Choose Save changes again: saving the same values twice is safe.";

/**
 * What the edit dialog knows when it draws the line beside "Save changes"
 * and "Cancel":
 * - `saving`: a save, or the read of the patron after it, is running.
 * - `changed`: how many fields differ from the record.
 * - `valid`: whether every field passes its check.
 */
export interface SaveState {
  saving: boolean;
  changed: number;
  valid: boolean;
}

/** Whether "Save changes" is enabled: at least one field has changed, and every field is valid (FE-007). */
export function canSave(state: SaveState): boolean {
  return state.changed > 0 && state.valid;
}

/** The line beside "Save changes" and "Cancel" (brief 017, part 2, steps 4 and 5). */
export function saveLine(state: SaveState): string {
  if (state.saving) {
    return savingLine;
  }
  if (state.changed === 0) {
    return noChangesLine;
  }
  if (!state.valid) {
    return correctFieldsLine;
  }
  return state.changed === 1
    ? "1 change is ready to save."
    : `${String(state.changed)} changes are ready to save.`;
}

/**
 * What the edit dialog does when staff choose "Cancel", press Escape, or
 * choose its close button (brief 020, part 2, step 4):
 * - `stay`: a save runs, so the dialog cannot be closed.
 * - `ask`: a field has changed, so the dialog first asks "Discard your
 *   changes?".
 * - `close`: nothing has changed, so the dialog closes.
 *
 * A click outside the dialog never reaches this: it does nothing.
 */
export function closeEditAnswer(
  state: Pick<SaveState, "saving" | "changed">,
): "stay" | "ask" | "close" {
  if (state.saving) {
    return "stay";
  }
  return state.changed > 0 ? "ask" : "close";
}

/**
 * The field that a refused save names, with the backend's text, which the
 * page shows below that field (step 7): an invalid field (brief 003, part 2,
 * step 5), or the ID that another patron has (step 6). Any other failure
 * names no field.
 */
export function fieldMessageOfFailure(
  failure: Failure,
): { field: PatronField; message: string } | undefined {
  const field =
    failure.kind === "problem" &&
    failure.status === 409 &&
    failure.code === "patrons.id_number_already_registered"
      ? "idNumber"
      : fieldOfFailure(failure);
  if (field === undefined) {
    return undefined;
  }
  const { title, detail } = failureText(failure);
  return { field, message: detail ?? title };
}

/**
 * What the page does with the answer to a save (steps 6 and 7):
 * - `saved`: the page reads the patron again, the dialog closes, the
 *   summary card shows the values that Koha now holds, and the line under
 *   "Edit" says "Changes saved." (brief 020, part 2, step 3).
 * - `refused`: the backend refused the save, for an invalid field, an ID
 *   that another patron has, or a patron that no longer exists. The panel
 *   shows the failure, and a field that it names shows the backend's text.
 * - `failed`: a server failure or no answer. The save may have been done, so
 *   the panel adds the line of brief 009, step 8.
 *
 * After a refusal or a failure, the dialog stays open, and the fields keep
 * what staff typed.
 */
export type SaveAnswerView =
  | { kind: "saved" }
  | {
      kind: "refused" | "failed";
      values: PatronDetailsValues;
      failure: Failure;
      afterFailure: string | undefined;
      fieldMessage: { field: PatronField; message: string } | undefined;
      focus: FocusAfterFailedAdd;
    };

export function saveAnswerView(
  answer: Outcome<undefined>,
  typed: PatronDetailsValues,
): SaveAnswerView {
  if (answer.ok) {
    return { kind: "saved" };
  }
  const { failure } = answer;
  const failed = isServerFailureOrNoAnswer(failure);
  return {
    kind: failed ? "failed" : "refused",
    values: typed,
    failure,
    afterFailure: failed ? mayNotHaveBeenSavedLine : undefined,
    fieldMessage: fieldMessageOfFailure(failure),
    focus: focusAfterFailedAdd(failure),
  };
}
