import { failureFromAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { PreparedPhoto } from "./preparePhoto";

/**
 * A photo that Minioasis stores and that a page shows with add, replace, and
 * remove: a title's cover (brief 012, part 2, steps 1 to 6) or a patron's
 * portrait (brief 018, part 2, steps 6 and 7). The state holds the image in
 * the box and the work that staff started on it. A failed save keeps the two
 * images, so that "Try again" sends the same images again.
 */

/** What a photo box shows: the image, no photo, or that the image is unavailable. */
export type StoredImage =
  { kind: "photo"; image: Blob } | { kind: "none" } | { kind: "unavailable" };

export interface StoredPhotoState {
  image: StoredImage | { kind: "loading" };
  work: PhotoWork;
}

export type PhotoWork =
  | { kind: "idle" }
  | { kind: "saving" }
  | { kind: "removing" }
  | { kind: "prepare-failed"; message: string }
  | { kind: "save-failed"; photo: PreparedPhoto; failure: Failure }
  | { kind: "remove-failed"; failure: Failure };

export type StoredPhotoEvent =
  | { kind: "loaded"; image: StoredImage }
  | { kind: "save-started" }
  | { kind: "prepare-failed"; message: string }
  | { kind: "save-ended"; photo: PreparedPhoto; outcome: Outcome<undefined> }
  | { kind: "remove-started" }
  | { kind: "remove-ended"; outcome: Outcome<undefined> };

export const loadingPhoto: StoredPhotoState = {
  image: { kind: "loading" },
  work: { kind: "idle" },
};

export function nextStoredPhoto(
  state: StoredPhotoState,
  event: StoredPhotoEvent,
): StoredPhotoState {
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
      // On success, the new photo appears at once, from the images just sent.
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

/** Whether a press of a photo button is ignored, because a save or a removal runs. */
export function photoIsBusy(state: StoredPhotoState): boolean {
  return state.work.kind === "saving" || state.work.kind === "removing";
}

/**
 * The buttons below the box. Without a photo, there is one button to add
 * one; with a photo, there are buttons to replace and remove it. When the
 * storage is unavailable, the page cannot know whether a photo exists, so it
 * offers replace and remove, which are both safe either way. While the image
 * loads, no button shows.
 */
export function photoButtons(
  image: StoredPhotoState["image"],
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

/** The shape of an openapi-fetch result of a GET that reads an image as a blob. */
interface ImageAnswer {
  data?: unknown;
  error?: unknown;
  response: Response;
}

/**
 * Reads one stored image. A 404 with `notFoundCode` means that there is no
 * photo. Any other failure, such as a 500, a 503, or no answer, makes the
 * image unavailable, and the caller ignores the outcome of a load it aborted.
 */
export async function loadStoredImage(
  call: () => Promise<ImageAnswer>,
  notFoundCode: string,
): Promise<StoredImage> {
  let answer;
  try {
    answer = await call();
  } catch {
    return { kind: "unavailable" };
  }

  if (answer.response.ok) {
    return answer.data instanceof Blob
      ? { kind: "photo", image: answer.data }
      : { kind: "unavailable" };
  }

  const failure = failureFromAnswer(answer.error, answer.response);
  return failure.kind === "problem" &&
    failure.status === 404 &&
    failure.code === notFoundCode
    ? { kind: "none" }
    : { kind: "unavailable" };
}

/** The body of a PUT of a photo: the two images as the parts of one multipart body. */
export function photoForm(photo: PreparedPhoto): FormData {
  const form = new FormData();
  form.append("standard", photo.standard, "standard.webp");
  form.append("thumbnail", photo.thumbnail, "thumbnail.webp");
  return form;
}
