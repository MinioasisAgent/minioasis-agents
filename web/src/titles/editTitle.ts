import { isServerFailureOrNoAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { requiredMessage } from "@/patrons/addPatronForm";
import type { Language, MaterialType, TitleRecord } from "./answers";
import {
  bindings,
  copyProblems,
  titleListsState,
  type CopyProblems,
  type TitleFormValues,
} from "./titleForm";

/**
 * The logic of brief 014, part 2: the edit title page (steps 1 to 3), the
 * edit and remove of a copy (steps 4 and 5), and the remove of a title
 * (step 6). The backend decides every rule; this module only chooses what the
 * pages show.
 */

/** One choice of a list on the form: the value sent, and the name staff see. */
export interface Choice {
  id: string;
  name: string;
}

/**
 * The choices of a list, with one extra choice at the end when the title holds
 * a value that is not in the list (step 1, rule 3). The extra choice is
 * selected, so that saving keeps the value (brief 014, rule 2).
 */
export function choicesWithHeldValue(
  list: readonly Choice[],
  held: string | null | undefined,
): Choice[] {
  if (
    held === null ||
    held === undefined ||
    held === "" ||
    list.some((entry) => entry.id === held)
  ) {
    return [...list];
  }
  return [...list, { id: held, name: `${held} (not in the list)` }];
}

/** The three lists of the edit form, each with the title's own values that are not in the list. */
export interface EditTitleChoices {
  materialTypes: Choice[];
  languages: Choice[];
  bindings: Choice[];
}

export function editTitleChoices(
  title: TitleRecord,
  materialTypes: readonly MaterialType[],
  languages: readonly Language[],
): EditTitleChoices {
  return {
    materialTypes: choicesWithHeldValue(materialTypes, title.materialType?.id),
    // Each language of the title that is not in the list (brief 032,
    // part 2, step 3).
    languages: title.languages.reduce<Choice[]>(
      (choices, language) => choicesWithHeldValue(choices, language.id),
      [...languages],
    ),
    bindings: choicesWithHeldValue(bindings, title.binding),
  };
}

/**
 * The form filled in with the title's values (step 1). A title without an
 * ISBN opens with "This book has no ISBN" ticked, and one without an author
 * with "This title has no author" ticked (brief 032, part 2, steps 2 and 9).
 * The edit form has no copy rows.
 */
export function formValuesOfTitle(title: TitleRecord): TitleFormValues {
  const text = (value: string | null | undefined) => value ?? "";
  return {
    title: text(title.title),
    materialTypeId: text(title.materialType?.id),
    isbn: text(title.isbn),
    noIsbn: text(title.isbn).trim() === "",
    issn: text(title.issn),
    classMark: text(title.classMark),
    author: text(title.author),
    noAuthor: text(title.author).trim() === "",
    publisher: title.publisher,
    series: title.series,
    subject: text(title.subject),
    languageIds: title.languages.map((language) => language.id),
    tags: title.tags,
    binding: text(title.binding),
    copies: [],
  };
}

/**
 * What the edit title page shows (step 1). It shows "Loading…" until the
 * title and both lists have arrived, so that staff cannot save an empty form.
 * A title that Koha does not have is shown without "Try again", as on the
 * title's page. Every other failure is shown with it. No material types shows
 * the message of the add title page in place of the form.
 */
export type EditTitlePageState =
  | { kind: "loading" }
  | { kind: "not-found"; failure: Failure }
  | { kind: "failed"; failure: Failure }
  | { kind: "empty" }
  | { kind: "ready"; title: TitleRecord; choices: EditTitleChoices };

export const loadingEditTitlePage: EditTitlePageState = { kind: "loading" };

export function editTitlePageState(
  title: Outcome<TitleRecord>,
  materialTypes: Outcome<MaterialType[]>,
  languages: Outcome<Language[]>,
): EditTitlePageState {
  if (!title.ok) {
    return isTitleNotFound(title.failure)
      ? { kind: "not-found", failure: title.failure }
      : { kind: "failed", failure: title.failure };
  }
  const lists = titleListsState(materialTypes, languages);
  if (lists.kind !== "ready") {
    return lists;
  }
  return {
    kind: "ready",
    title: title.data,
    choices: editTitleChoices(title.data, lists.materialTypes, lists.languages),
  };
}

function isTitleNotFound(failure: Failure): boolean {
  return failure.kind === "problem" && failure.code === "titles.not_found";
}

/** The text that follows a server failure or no usable answer to "Save changes" (step 3). */
export const changesMayNotHaveBeenSavedText =
  "The changes may not have been saved. Choose Save changes again: saving the same values twice is safe.";

/** The message of an empty Barcode when a copy is edited (step 4). */
export const scanOrTypeBarcodeMessage = "Scan or type a barcode.";

/** The problems of a copy that staff edit (step 4): those of brief 013, rule 6, and of the price, with the message of step 4 for an empty Barcode. */
export function copyEditProblems(
  barcode: string,
  shelfMark: string,
  price: string,
): CopyProblems {
  const problems = copyProblems(barcode, shelfMark, price);
  if (problems.barcode === requiredMessage) {
    problems.barcode = scanOrTypeBarcodeMessage;
  }
  return problems;
}

/** The text that follows a server failure or no usable answer to a copy's "Save" (step 4). */
export const copyChangeMayNotHaveBeenSavedText =
  "The change may not have been saved. Choose Save again.";

/**
 * What a copy row shows after the answer to its "Save" (step 4). After a
 * success, the row leaves its edit and the list reloads. Otherwise the row
 * keeps what staff typed and shows the failure under it.
 */
export type CopyEditView =
  | { kind: "none" }
  | { kind: "saved" }
  | { kind: "refused"; failure: Failure }
  | { kind: "unknown"; failure: Failure };

export function copyEditView(outcome: Outcome<undefined>): CopyEditView {
  if (outcome.ok) {
    return { kind: "saved" };
  }
  return isServerFailureOrNoAnswer(outcome.failure)
    ? { kind: "unknown", failure: outcome.failure }
    : { kind: "refused", failure: outcome.failure };
}

/** The question before a copy is removed (step 5). */
export function removeCopyQuestion(barcode: string): string {
  return `Remove the copy with barcode ${barcode}?`;
}

export const copyRemovedText = "Copy removed";

/** The text that follows a server failure or no usable answer to a copy's removal (step 5). */
export const copyMayHaveBeenRemovedText =
  "The copy may have been removed. If it is still in the list, choose Remove again.";

/**
 * What the section "Copies" shows above the list after a removal (step 5).
 * After a removal, and after a server failure or no usable answer, the list
 * reloads, because Koha may no longer hold the copy. A copy that Koha no
 * longer has also reloads the list, so that its row goes.
 */
export type CopyRemovalView =
  | { kind: "none" }
  | { kind: "removed" }
  | { kind: "refused"; failure: Failure; reloads: boolean }
  | { kind: "unknown"; failure: Failure };

export function copyRemovalView(outcome: Outcome<undefined>): CopyRemovalView {
  if (outcome.ok) {
    return { kind: "removed" };
  }
  const { failure } = outcome;
  if (isServerFailureOrNoAnswer(failure)) {
    return { kind: "unknown", failure };
  }
  return {
    kind: "refused",
    failure,
    reloads:
      failure.kind === "problem" && failure.code === "titles.copy_not_found",
  };
}

export function removalReloadsCopies(view: CopyRemovalView): boolean {
  switch (view.kind) {
    case "removed":
    case "unknown":
      return true;
    case "refused":
      return view.reloads;
    case "none":
      return false;
  }
}

/** The question before a title is removed (step 6). */
export const removeTitleQuestion =
  "Remove this title from the catalogue? This cannot be undone.";

/** The text that follows a server failure or no usable answer to a title's removal (step 6). */
export const titleMayHaveBeenRemovedText =
  "The title may have been removed. Reload the page to see.";

export const titleRemovedText = "Title removed";

/**
 * What the title's page passes to the add title page through the router's
 * navigation state, so that the panel "Title removed" shows only after a
 * removal (step 6).
 */
interface TitleRemovedState {
  titleRemoved: true;
}

export const titleRemovedState: TitleRemovedState = { titleRemoved: true };

/** Whether the add title page was reached from a removal. */
export function readTitleRemoved(state: unknown): boolean {
  return (
    typeof state === "object" &&
    state !== null &&
    (state as Partial<Record<string, unknown>>).titleRemoved === true
  );
}
