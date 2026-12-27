import { api } from "@/api/api";
import type { ApiClient } from "@/api/client";
import { settle, type Outcome } from "@/api/settle";
import type { PreparedPhoto } from "@/photos/preparePhoto";
import {
  loadStoredImage,
  photoForm,
  type StoredImage,
} from "@/photos/storedPhoto";

/**
 * Loads, stores, and removes the cover photo of a title (brief 012, part 2).
 * A list shows the thumbnail (step 7), and the title's page shows the
 * standard image (step 1). Every call goes through the API client, because
 * the backend refuses every request without `X-Requested-With` (brief 002),
 * which an `<img>` element cannot send (brief 012, decision 5).
 */

export const noCoverPhotoText = "No cover photo";
export const unavailableText = "Unavailable";
/** What the title's page and the enlarged cover show when the standard image cannot be loaded. */
export const coverUnavailableText = "Cover photo unavailable";

/**
 * The thumbnail of the title `titleId`, the title's Koha number. A row whose
 * copy belongs to no title in Koha has `null`, and then nothing is requested.
 */
export function loadThumbnail(
  titleId: string | null,
  signal: AbortSignal,
  client: ApiClient = api,
): Promise<StoredImage> {
  if (titleId === null) {
    return Promise.resolve({ kind: "none" });
  }
  return loadCover(titleId, "thumbnail", signal, client);
}

/** The standard image of the cover of the title `titleId`, which the title's page and the enlarged cover show. */
export function loadStandardCover(
  titleId: string,
  signal: AbortSignal,
  client: ApiClient = api,
): Promise<StoredImage> {
  return loadCover(titleId, "standard", signal, client);
}

/**
 * One image of the cover of the title `titleId`. A 404 `covers.not_found`
 * means that the title has no cover. Any other failure makes the image
 * unavailable.
 */
export function loadCover(
  titleId: string,
  size: "standard" | "thumbnail",
  signal: AbortSignal,
  client: ApiClient = api,
): Promise<StoredImage> {
  const params = { path: { id: titleId } };
  return loadStoredImage(
    () =>
      size === "standard"
        ? client.GET("/api/v1/titles/{id}/cover/standard", {
            params,
            parseAs: "blob",
            signal,
          })
        : client.GET("/api/v1/titles/{id}/cover/thumbnail", {
            params,
            parseAs: "blob",
            signal,
          }),
    "covers.not_found",
  );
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
  return settle(() =>
    client.PUT("/api/v1/titles/{id}/cover", {
      params: { path: { id: titleId } },
      // The contract types the binary parts as strings; the serializer
      // sends the images as the parts of one multipart body, and the
      // browser sets its content type with the boundary.
      body: { standard: "", thumbnail: "" },
      bodySerializer: () => photoForm(photo),
    }),
  );
}

/** Removes the cover of the title `titleId` (brief 012, part 2, step 6). Sending it again is safe. */
export function deleteCover(
  titleId: string,
  client: ApiClient = api,
): Promise<Outcome<undefined>> {
  return settle(() =>
    client.DELETE("/api/v1/titles/{id}/cover", {
      params: { path: { id: titleId } },
    }),
  );
}
