import { api } from "@/api/api";
import type { ApiClient } from "@/api/client";
import { failureFromAnswer } from "@/api/failure";
import { settle, type Outcome } from "@/api/settle";
import { isNoContent } from "@/patronTypes/patronTypeApi";

/**
 * Loads, stores, and removes the cover photo of a title (brief 012, part 2).
 * A list shows the thumbnail (step 7), and the title's page shows the
 * standard image (step 1). Every call goes through the API client, because
 * the backend refuses every request without `X-Requested-With` (brief 002),
 * which an `<img>` element cannot send (brief 012, decision 5).
 */

/** What a cover box shows: the image, no cover, or that the image is unavailable. */
export type CoverImage =
  { kind: "photo"; image: Blob } | { kind: "none" } | { kind: "unavailable" };

export const noCoverPhotoText = "No cover photo";
export const unavailableText = "Unavailable";

/**
 * The thumbnail of the title `titleId`, the title's Koha number. A row whose
 * copy belongs to no title in Koha has `null`, and then nothing is requested.
 */
export function loadThumbnail(
  titleId: string | null,
  signal: AbortSignal,
  client: ApiClient = api,
): Promise<CoverImage> {
  if (titleId === null) {
    return Promise.resolve({ kind: "none" });
  }
  return loadCover(titleId, "thumbnail", signal, client);
}

/**
 * One image of the cover of the title `titleId`. A 404 `covers.not_found`
 * means that the title has no cover. Any other failure, such as a 500, a 503,
 * or no answer, makes the image unavailable, and the caller ignores the
 * outcome of a load it aborted.
 */
export async function loadCover(
  titleId: string,
  size: "standard" | "thumbnail",
  signal: AbortSignal,
  client: ApiClient = api,
): Promise<CoverImage> {
  const params = { path: { id: titleId } };
  let answer;
  try {
    answer =
      size === "standard"
        ? await client.GET("/api/v1/titles/{id}/cover/standard", {
            params,
            parseAs: "blob",
            signal,
          })
        : await client.GET("/api/v1/titles/{id}/cover/thumbnail", {
            params,
            parseAs: "blob",
            signal,
          });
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
    failure.code === "covers.not_found"
    ? { kind: "none" }
    : { kind: "unavailable" };
}

/** The two images that the browser prepared from one photo (brief 012, part 2, step 3). */
export interface PreparedPhoto {
  standard: Blob;
  thumbnail: Blob;
}

/**
 * Stores the two images as the cover of the title `titleId` (brief 012,
 * part 2, step 4). The answer, a 204, has no body. Sending it again is safe,
 * because each upload replaces what an earlier one stored (step 5). Like every
 * write, it takes no abort signal.
 */
export function putCover(
  titleId: string,
  photo: PreparedPhoto,
  client: ApiClient = api,
): Promise<Outcome<undefined>> {
  return settle(
    () =>
      client.PUT("/api/v1/titles/{id}/cover", {
        params: { path: { id: titleId } },
        // The contract types the binary parts as strings; the serializer
        // sends the images as the parts of one multipart body, and the
        // browser sets its content type with the boundary.
        body: { standard: "", thumbnail: "" },
        bodySerializer: () => {
          const form = new FormData();
          form.append("standard", photo.standard, "standard.webp");
          form.append("thumbnail", photo.thumbnail, "thumbnail.webp");
          return form;
        },
      }),
    isNoContent,
  );
}

/** Removes the cover of the title `titleId` (brief 012, part 2, step 6). Sending it again is safe. */
export function deleteCover(
  titleId: string,
  client: ApiClient = api,
): Promise<Outcome<undefined>> {
  return settle(
    () =>
      client.DELETE("/api/v1/titles/{id}/cover", {
        params: { path: { id: titleId } },
      }),
    isNoContent,
  );
}
