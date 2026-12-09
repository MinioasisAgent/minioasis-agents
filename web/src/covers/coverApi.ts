import { api } from "@/api/api";
import type { ApiClient } from "@/api/client";
import { failureFromAnswer } from "@/api/failure";

/**
 * Loads the thumbnail of a title's cover photo for a list (brief 012, part 2,
 * step 7). It goes through the API client, because the backend refuses every
 * request without `X-Requested-With` (brief 002), which an `<img>` element
 * cannot send (brief 012, decision 5).
 */

/** What a list's cover cell shows. */
export type Thumbnail =
  { kind: "photo"; image: Blob } | { kind: "none" } | { kind: "unavailable" };

export const noCoverPhotoText = "No cover photo";
export const unavailableText = "Unavailable";

/**
 * The thumbnail of the title `titleId`, the title's Koha number. A row whose
 * copy belongs to no title in Koha has `null`, and then nothing is requested.
 * A 404 `covers.not_found` means that the title has no cover. Any other
 * failure, such as a 500, a 503, or no answer, makes the thumbnail
 * unavailable, and the caller ignores the outcome of a load it aborted.
 */
export async function loadThumbnail(
  titleId: string | null,
  signal: AbortSignal,
  client: ApiClient = api,
): Promise<Thumbnail> {
  if (titleId === null) {
    return { kind: "none" };
  }

  let answer;
  try {
    answer = await client.GET("/api/v1/titles/{id}/cover/thumbnail", {
      params: { path: { id: titleId } },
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
