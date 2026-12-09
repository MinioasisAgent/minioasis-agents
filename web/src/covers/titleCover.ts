import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { CoverImage, PreparedPhoto } from "./coverApi";

/**
 * The cover of the title's page (brief 012, part 2, steps 1 to 6): the image
 * in the box, and the work that staff started on it. A failed save keeps the
 * two images, so that "Try again" sends the same images again (step 5).
 */
export interface TitleCoverState {
  image: CoverImage | { kind: "loading" };
  work: CoverWork;
}

export type CoverWork =
  | { kind: "idle" }
  | { kind: "saving" }
  | { kind: "removing" }
  | { kind: "prepare-failed"; message: string }
  | { kind: "save-failed"; photo: PreparedPhoto; failure: Failure }
  | { kind: "remove-failed"; failure: Failure };

export type TitleCoverEvent =
  | { kind: "loaded"; image: CoverImage }
  | { kind: "save-started" }
  | { kind: "prepare-failed"; message: string }
  | { kind: "save-ended"; photo: PreparedPhoto; outcome: Outcome<undefined> }
  | { kind: "remove-started" }
  | { kind: "remove-ended"; outcome: Outcome<undefined> };

export const loadingCover: TitleCoverState = {
  image: { kind: "loading" },
  work: { kind: "idle" },
};

export function nextTitleCover(
  state: TitleCoverState,
  event: TitleCoverEvent,
): TitleCoverState {
  switch (event.kind) {
    case "loaded":
      return { ...state, image: event.image };
    case "save-started":
      return { ...state, work: { kind: "saving" } };
    case "prepare-failed":
      return {
        ...state,
        work: { kind: "prepare-failed", message: event.message },
      };
    case "save-ended":
      // On success, the new cover appears at once, from the images just sent (step 4).
      return event.outcome.ok
        ? {
            image: { kind: "photo", image: event.photo.standard },
            work: { kind: "idle" },
          }
        : {
            ...state,
            work: {
              kind: "save-failed",
              photo: event.photo,
              failure: event.outcome.failure,
            },
          };
    case "remove-started":
      return { ...state, work: { kind: "removing" } };
    case "remove-ended":
      return event.outcome.ok
        ? { image: { kind: "none" }, work: { kind: "idle" } }
        : {
            ...state,
            work: { kind: "remove-failed", failure: event.outcome.failure },
          };
  }
}

/** Whether a press of a cover button is ignored, because a save or a removal runs (step 4). */
export function coverIsBusy(state: TitleCoverState): boolean {
  return state.work.kind === "saving" || state.work.kind === "removing";
}

/**
 * The buttons below the box. A title without a cover has "Add cover photo",
 * and a title with one has "Replace photo" and "Remove photo" (steps 2 and
 * 6). When the storage is unavailable, the page cannot know whether a cover
 * exists, so it offers "Replace photo" and "Remove photo", which are both safe
 * either way. While the image loads, no button shows.
 */
export function coverButtons(
  image: TitleCoverState["image"],
): "none" | "add" | "replace-remove" {
  switch (image.kind) {
    case "loading":
      return "none";
    case "none":
      return "add";
    case "photo":
    case "unavailable":
      return "replace-remove";
  }
}

export const coverUnavailableText = "Cover photo unavailable";
export const savingPhotoText = "Saving photo…";
export const removingPhotoText = "Removing photo…";
export const removeQuestion = "Remove the cover photo of this title?";
