import {
  failureText,
  isServerFailureOrNoAnswer,
  type Failure,
} from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { PreparedPhoto } from "@/covers/coverApi";
import type { Preparation } from "@/covers/preparePhoto";
import type { Copy, NewCopy, NewTitle, TitleCreated } from "./answers";

/**
 * The save of the add title form (brief 013, part 2, steps 6 to 9). The
 * browser sends the title. When Koha has saved it, the browser sends each
 * copy, one after another, and then the cover photo. A copy that fails does
 * not stop the copies after it or the photo. The title is never sent twice.
 */

/** The three writes of the save, replaced in tests. */
export interface TitleSaveCalls {
  addTitle: (title: NewTitle) => Promise<Outcome<TitleCreated>>;
  addCopy: (titleId: string, copy: NewCopy) => Promise<Outcome<Copy>>;
  putCover: (
    titleId: string,
    photo: PreparedPhoto,
  ) => Promise<Outcome<undefined>>;
}

/** What one save sends. `photo` is the preparation of the chosen photo, which may still run. */
export interface TitleSaveRequest {
  title: NewTitle;
  copies: NewCopy[];
  photo?: Promise<Preparation> | undefined;
}

/** A copy that was not saved: its barcode as staff typed it, and the reason (step 8). */
export interface CopyNotSaved {
  barcode: string;
  reason: string;
}

export type TitleSaveResult =
  | { kind: "title-not-saved"; failure: Failure }
  | {
      kind: "title-saved";
      titleId: string;
      copiesNotSaved: CopyNotSaved[];
      photoNotSaved: boolean;
    };

/** The reason that the panel shows for a copy, such as "Barcode already in use". */
function reasonOf(failure: Failure): string {
  return failureText(failure).title;
}

export async function saveTitle(
  calls: TitleSaveCalls,
  request: TitleSaveRequest,
): Promise<TitleSaveResult> {
  const added = await calls.addTitle(request.title);
  if (!added.ok) {
    return { kind: "title-not-saved", failure: added.failure };
  }
  const titleId = added.data.id;

  const copiesNotSaved: CopyNotSaved[] = [];
  for (const copy of request.copies) {
    const outcome = await calls.addCopy(titleId, copy);
    if (!outcome.ok) {
      copiesNotSaved.push({
        barcode: copy.barcode.trim(),
        reason: reasonOf(outcome.failure),
      });
    }
  }

  let photoNotSaved = false;
  if (request.photo !== undefined) {
    // A photo that the browser could not prepare counts as not saved.
    const preparation = await request.photo;
    photoNotSaved =
      !preparation.ok || !(await calls.putCover(titleId, preparation.photo)).ok;
  }

  return { kind: "title-saved", titleId, copiesNotSaved, photoNotSaved };
}

/**
 * The saves of one add title form. While a save runs, and for good once Koha
 * has saved the title, a further press sends nothing and `save` returns
 * `undefined` (step 5). After a title that was not saved, staff may save
 * again (step 9).
 */
export function createTitleSaver(calls: TitleSaveCalls) {
  let running = false;
  let titleSaved = false;

  return {
    save(request: TitleSaveRequest): Promise<TitleSaveResult> | undefined {
      if (running || titleSaved) {
        return undefined;
      }
      running = true;
      return saveTitle(calls, request).then((result) => {
        running = false;
        titleSaved = result.kind === "title-saved";
        return result;
      });
    },
  };
}

/**
 * What the add page passes to the title's page through the router's
 * navigation state, so that the panel of step 7 or 8 shows only after an add.
 */
export type TitleAdded =
  | { kind: "all-saved" }
  | {
      kind: "partly-saved";
      copiesNotSaved: CopyNotSaved[];
      photoNotSaved: boolean;
    };

export interface TitleAddedState {
  titleAdded: TitleAdded;
}

export function titleAddedState(result: {
  copiesNotSaved: CopyNotSaved[];
  photoNotSaved: boolean;
}): TitleAddedState {
  const { copiesNotSaved, photoNotSaved } = result;
  return {
    titleAdded:
      copiesNotSaved.length === 0 && !photoNotSaved
        ? { kind: "all-saved" }
        : { kind: "partly-saved", copiesNotSaved, photoNotSaved },
  };
}

/** What the add title form does after the answer to its save. */
export interface TitleSaveFollowUp {
  /** Opens the title's page, with the panel of step 7 or 8. */
  openTitle: (path: string, state: TitleAddedState) => void;
  /** Shows the failure above the form, which keeps what staff typed (step 9). */
  showFailure: (failure: Failure) => void;
  /** Loads "Recently added titles" again. */
  reloadRecentTitles: () => void;
}

/**
 * Acts on the answer to a save (steps 7 to 9). After a server failure or no
 * usable answer to the title, Koha may hold the title, so the list of recent
 * titles reloads. After a refusal, Koha holds nothing, and the list stays.
 */
export function followTitleSave(
  result: TitleSaveResult,
  form: TitleSaveFollowUp,
): void {
  if (result.kind === "title-saved") {
    form.openTitle(
      `/titles/${encodeURIComponent(result.titleId)}`,
      titleAddedState(result),
    );
    return;
  }
  form.showFailure(result.failure);
  if (isServerFailureOrNoAnswer(result.failure)) {
    form.reloadRecentTitles();
  }
}

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

function isCopyNotSaved(value: unknown): value is CopyNotSaved {
  return (
    isObject(value) &&
    typeof value.barcode === "string" &&
    typeof value.reason === "string"
  );
}

/** The add that led to the title's page, or `undefined` when the page was reached another way. */
export function readTitleAdded(state: unknown): TitleAdded | undefined {
  if (!isObject(state) || !isObject(state.titleAdded)) {
    return undefined;
  }
  const added = state.titleAdded;
  if (added.kind === "all-saved") {
    return { kind: "all-saved" };
  }
  if (
    added.kind === "partly-saved" &&
    Array.isArray(added.copiesNotSaved) &&
    added.copiesNotSaved.every(isCopyNotSaved) &&
    typeof added.photoNotSaved === "boolean"
  ) {
    return {
      kind: "partly-saved",
      copiesNotSaved: added.copiesNotSaved,
      photoNotSaved: added.photoNotSaved,
    };
  }
  return undefined;
}

/** The texts of the panels of steps 7 and 8. */
export const titleAddedTitle = "Title added";
export const partlySavedTitle = "The title was saved, but some parts were not.";
export const addThemAgainText = "Add them again below.";
export const photoNotSavedText = "The photo was not saved. Add it again here.";

/** The text that follows a server failure or no usable answer to the title (step 9). */
export const titleMayHaveBeenAddedText =
  "The title may have been added. Look for it in Recently added titles. If it is not there, choose Add title again.";
