import {
  failureText,
  isServerFailureOrNoAnswer,
  type Failure,
} from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { Preparation, PreparedPhoto } from "@/photos/preparePhoto";
import type {
  Copy,
  NewCopy,
  NewTitle,
  TitleCreated,
  TitleRecord,
} from "./answers";
import { everyCopySaved, firstRefusedRow } from "./copyRows";
import { newCopyRequest, rowsToSend, type CopyRow } from "./titleForm";

/**
 * The save of the add title form (brief 013, part 2, steps 6 and 9, as brief
 * 019, part 2, steps 5 to 9, changes them). The browser sends the title. When
 * Koha has saved it, the browser sends each copy, one after another, and then
 * the cover photo. A copy that fails does not stop the copies after it or the
 * photo. The title is never sent twice: a later save sends only the rows that
 * are not saved. After each save in which a copy received no answer or a 409
 * "barcode in use", the browser reads the title once to learn which of those
 * copies Koha holds.
 */

/** The calls of the save, replaced in tests. */
export interface TitleSaveCalls {
  addTitle: (title: NewTitle) => Promise<Outcome<TitleCreated>>;
  addCopy: (titleId: string, copy: NewCopy) => Promise<Outcome<Copy>>;
  putCover: (
    titleId: string,
    photo: PreparedPhoto,
  ) => Promise<Outcome<undefined>>;
  getTitle: (titleId: string) => Promise<Outcome<TitleRecord>>;
}

/** What one save sends. `photo` is the preparation of the chosen photo, which may still run. */
export interface TitleSaveRequest {
  title: NewTitle;
  rows: readonly CopyRow[];
  photo?: Promise<Preparation> | undefined;
}

/** The status that the save gives each row it sent, by the row's key. */
export type CopyStatuses = ReadonlyMap<number, CopyRow["status"]>;

/** What the save of the copies left: each sent row's status, and whether the read of step 8 failed. */
export interface CopiesSaved {
  statuses: CopyStatuses;
  checkFailed: boolean;
}

export type TitleSaveResult =
  | { kind: "title-not-saved"; failure: Failure }
  | {
      kind: "title-saved";
      titleId: string;
      copies: CopiesSaved;
      /** Whether the photo of this save was not saved. A later save sends no photo. */
      photoNotSaved: boolean;
    };

/** The answer to one copy. `failure` is absent when Koha saved it. */
export interface CopyAnswer {
  key: number;
  /** The barcode as staff typed it. */
  barcode: string;
  failure?: Failure;
}

/** The Status of a row without an answer that the title does not hold (step 8). */
export const noAnswerReason =
  "No answer. The copy was not saved. Choose Save remaining copies to try again.";

/**
 * The reason that a refused row's Status shows: the title and detail of the
 * backend's answer, such as "Barcode already in use. Another copy already
 * has the barcode B2." (step 7).
 */
export function copyReason(failure: Failure): string {
  const { title, detail, traceId } = failureText(failure);
  return [
    title,
    detail,
    traceId === undefined ? undefined : `Trace identifier: ${traceId}`,
  ]
    .filter((part) => part !== undefined)
    .map((part) => (/[.!?]$/.test(part) ? part : `${part}.`))
    .join(" ");
}

function isBarcodeInUse(failure: Failure): boolean {
  return failure.kind === "problem" && failure.code === "titles.barcode_in_use";
}

/**
 * Whether Koha may hold the copy although the answer was not a success: no
 * usable answer or a server failure, or a barcode in use, which an earlier
 * attempt without an answer may have saved under this title (step 8).
 */
function mayBeHeld(failure: Failure): boolean {
  return isServerFailureOrNoAnswer(failure) || isBarcodeInUse(failure);
}

/** Whether the answers need the read of step 8. */
export function needsTitleCheck(answers: readonly CopyAnswer[]): boolean {
  return answers.some(
    (answer) => answer.failure !== undefined && mayBeHeld(answer.failure),
  );
}

/**
 * Turns the answers into the rows' statuses (steps 7 and 8). `title` is the
 * read of step 8, or `undefined` when no answer needed it. A row that Koha
 * may hold, and whose barcode the title now holds, is saved. A row without
 * an answer whose barcode the title does not hold says so. If the read
 * failed, every row keeps the reason of its answer.
 */
export function copyStatuses(
  answers: readonly CopyAnswer[],
  title: Outcome<TitleRecord> | undefined,
): CopiesSaved {
  const held =
    title?.ok === true
      ? new Set(title.data.copies.map((copy) => copy.barcode))
      : undefined;
  const statuses = new Map<number, CopyRow["status"]>();
  for (const { key, barcode, failure } of answers) {
    if (failure === undefined) {
      statuses.set(key, { kind: "saved" });
    } else if (!mayBeHeld(failure) || held === undefined) {
      statuses.set(key, { kind: "refused", reason: copyReason(failure) });
    } else if (held.has(barcode.trim())) {
      // The backend trims the barcode before Koha stores it.
      statuses.set(key, { kind: "saved" });
    } else {
      statuses.set(key, {
        kind: "refused",
        reason: isServerFailureOrNoAnswer(failure)
          ? noAnswerReason
          : copyReason(failure),
      });
    }
  }
  return { statuses, checkFailed: title !== undefined && !title.ok };
}

/** Sends each row that is not saved and not empty, one after another. */
async function sendCopies(
  calls: TitleSaveCalls,
  titleId: string,
  rows: readonly CopyRow[],
): Promise<CopyAnswer[]> {
  const answers: CopyAnswer[] = [];
  for (const row of rowsToSend(rows)) {
    const outcome = await calls.addCopy(
      titleId,
      newCopyRequest(row.barcode, row.shelfMark),
    );
    answers.push(
      outcome.ok
        ? { key: row.key, barcode: row.barcode }
        : { key: row.key, barcode: row.barcode, failure: outcome.failure },
    );
  }
  return answers;
}

/** Reads the title once if an answer needs it (step 8), and gives each sent row its status. */
async function checkCopies(
  calls: TitleSaveCalls,
  titleId: string,
  answers: readonly CopyAnswer[],
): Promise<CopiesSaved> {
  const title = needsTitleCheck(answers)
    ? await calls.getTitle(titleId)
    : undefined;
  return copyStatuses(answers, title);
}

/** The first save: the title, each copy, the photo, and then the read of step 8 if needed. */
export async function saveTitle(
  calls: TitleSaveCalls,
  request: TitleSaveRequest,
): Promise<TitleSaveResult> {
  const added = await calls.addTitle(request.title);
  if (!added.ok) {
    return { kind: "title-not-saved", failure: added.failure };
  }
  const titleId = added.data.id;

  const answers = await sendCopies(calls, titleId, request.rows);

  let photoNotSaved = false;
  if (request.photo !== undefined) {
    // A photo that the browser could not prepare counts as not saved.
    const preparation = await request.photo;
    photoNotSaved =
      !preparation.ok || !(await calls.putCover(titleId, preparation.photo)).ok;
  }

  const copies = await checkCopies(calls, titleId, answers);
  return { kind: "title-saved", titleId, copies, photoNotSaved };
}

/** A later save, "Save remaining copies": only the rows that are not saved (step 7). */
export async function saveRemainingCopies(
  calls: TitleSaveCalls,
  titleId: string,
  rows: readonly CopyRow[],
): Promise<CopiesSaved> {
  return checkCopies(calls, titleId, await sendCopies(calls, titleId, rows));
}

/**
 * The saves of one add title form. While a save runs, a further press sends
 * nothing and `save` returns `undefined` (brief 013, step 5). Once Koha has
 * saved the title, each later save sends only the rows that are not saved,
 * and never the title or the photo again.
 */
export function createTitleSaver(calls: TitleSaveCalls) {
  let running = false;
  let savedTitleId: string | undefined;

  return {
    save(request: TitleSaveRequest): Promise<TitleSaveResult> | undefined {
      if (running) {
        return undefined;
      }
      running = true;
      const titleId = savedTitleId;
      const work: Promise<TitleSaveResult> =
        titleId === undefined
          ? saveTitle(calls, request)
          : saveRemainingCopies(calls, titleId, request.rows).then(
              (copies) => ({
                kind: "title-saved",
                titleId,
                copies,
                photoNotSaved: false,
              }),
            );
      return work
        .then((result) => {
          if (result.kind === "title-saved") {
            savedTitleId = result.titleId;
          }
          return result;
        })
        .finally(() => {
          running = false;
        });
    },
  };
}

/** What the form keeps once Koha holds the title (step 7). */
export interface SavedTitle {
  titleId: string;
  /** Whether the photo of the first save was not saved (step 9). */
  photoNotSaved: boolean;
  /** Whether the read of step 8 failed in the last save. */
  checkFailed: boolean;
}

/** What the add title form does after the answer to a save. */
export type AfterSave =
  | {
      kind: "show-failure";
      failure: Failure;
      /** After a server failure or no usable answer, Koha may hold the title (brief 013, step 9). */
      reloadRecentTitles: boolean;
    }
  | { kind: "open-title"; path: string; state: TitleAddedState }
  | {
      kind: "show-rows";
      rows: CopyRow[];
      saved: SavedTitle;
      /** The row whose Barcode takes the focus: the first refused row. */
      focusKey: number | undefined;
    };

export function titlePath(titleId: string): string {
  return `/titles/${encodeURIComponent(titleId)}`;
}

/**
 * Where the form goes once Koha holds the title and the rows are as `rows`
 * says: to the title's page when every copy is saved (steps 6 and 7), and
 * otherwise nowhere.
 */
export function openTitleIfDone(
  rows: readonly CopyRow[],
  saved: SavedTitle,
): Extract<AfterSave, { kind: "open-title" }> | undefined {
  return everyCopySaved(rows)
    ? {
        kind: "open-title",
        path: titlePath(saved.titleId),
        state: titleAddedState(saved.photoNotSaved),
      }
    : undefined;
}

/**
 * Acts on the answer to a save (brief 019, part 2, steps 6 to 9). `before`
 * is what the form kept from an earlier save, if Koha holds the title.
 */
export function afterSave(
  rows: readonly CopyRow[],
  before: SavedTitle | undefined,
  result: TitleSaveResult,
): AfterSave {
  if (result.kind === "title-not-saved") {
    return {
      kind: "show-failure",
      failure: result.failure,
      reloadRecentTitles: isServerFailureOrNoAnswer(result.failure),
    };
  }

  const { statuses, checkFailed } = result.copies;
  const nextRows = rows.map((row) => {
    const status = statuses.get(row.key);
    return status === undefined ? row : { ...row, status };
  });
  const saved: SavedTitle = {
    titleId: result.titleId,
    photoNotSaved: (before?.photoNotSaved ?? false) || result.photoNotSaved,
    checkFailed,
  };
  return (
    openTitleIfDone(nextRows, saved) ?? {
      kind: "show-rows",
      rows: nextRows,
      saved,
      focusKey: firstRefusedRow(nextRows)?.key,
    }
  );
}

/**
 * What the add page passes to the title's page through the router's
 * navigation state, so that the panel "Title added" shows only after an add
 * (step 6), with the line of step 9 when the photo was not saved.
 */
export interface TitleAdded {
  photoNotSaved: boolean;
}

export interface TitleAddedState {
  titleAdded: TitleAdded;
}

export function titleAddedState(photoNotSaved: boolean): TitleAddedState {
  return { titleAdded: { photoNotSaved } };
}

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

/** The add that led to the title's page, or `undefined` when the page was reached another way. */
export function readTitleAdded(state: unknown): TitleAdded | undefined {
  if (
    !isObject(state) ||
    !isObject(state.titleAdded) ||
    typeof state.titleAdded.photoNotSaved !== "boolean"
  ) {
    return undefined;
  }
  return { photoNotSaved: state.titleAdded.photoNotSaved };
}

/** The texts of the panels of steps 6, 7, 8, and 9. */
export const titleAddedTitle = "Title added";
export const partlySavedTitle = "The title was saved, but not every copy.";
export function copiesSavedText(saved: number, total: number): string {
  return `${String(saved)} of ${String(total)} copies were saved. The rows marked in red say why. Change them and choose Save remaining copies.`;
}
export const checkCopiesText =
  "Check the copies on the title's page before you save again.";
export const photoNotSavedText =
  "The photo was not saved. Add it again on the title's page.";
export const leaveWithUnsavedCopiesQuestion =
  "Some copies are not saved. Leave this page?";

/** The text that follows a server failure or no usable answer to the title (brief 013, step 9). */
export const titleMayHaveBeenAddedText =
  "The title may have been added. Look for it in Recently added titles. If it is not there, choose Add title again.";
