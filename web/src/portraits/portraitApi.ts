import { api } from "@/api/api";
import type { ApiClient } from "@/api/client";
import { settle, type Outcome } from "@/api/settle";
import { isNoContent } from "@/patronTypes/patronTypeApi";
import type { PreparedPhoto } from "@/photos/preparePhoto";
import {
  loadStoredImage,
  photoForm,
  type StoredImage,
} from "@/photos/storedPhoto";

/**
 * Loads, stores, and removes the portrait of a patron (brief 018). `patronId`
 * is the patron's Koha patron number, never the IC. Every call goes through
 * the API client, because the backend refuses every request without
 * `X-Requested-With` (brief 002), which an `<img>` element cannot send
 * (brief 012, decision 5).
 */

export const noPortraitText = "No portrait";
export const portraitUnavailableText = "Portrait unavailable";
/** What a list's portrait cell shows when the thumbnail cannot be loaded (step 8). */
export const thumbnailUnavailableText = "Unavailable";

/**
 * The standard image of the portrait of the patron `patronId`, which the
 * patron's page shows (step 6). A 404 `portraits.not_found` means that the
 * patron has no portrait. Any other failure makes the portrait unavailable
 * (step 7).
 */
export function loadPortrait(
  patronId: string,
  signal: AbortSignal,
  client: ApiClient = api,
): Promise<StoredImage> {
  return loadStoredImage(
    () =>
      client.GET("/api/v1/patrons/{id}/portrait/standard", {
        params: { path: { id: patronId } },
        parseAs: "blob",
        signal,
      }),
    "portraits.not_found",
  );
}

/**
 * Stores the two images as the portrait of the patron `patronId` (steps 4
 * and 6). The answer, a 204, has no body. Sending it again is safe, because
 * each upload replaces what an earlier one stored (step 7). Like every write,
 * it takes no abort signal.
 */
export function putPortrait(
  patronId: string,
  photo: PreparedPhoto,
  client: ApiClient = api,
): Promise<Outcome<undefined>> {
  return settle(
    () =>
      client.PUT("/api/v1/patrons/{id}/portrait", {
        params: { path: { id: patronId } },
        // The contract types the binary parts as strings; the serializer
        // sends the images as the parts of one multipart body, and the
        // browser sets its content type with the boundary.
        body: { standard: "", thumbnail: "" },
        bodySerializer: () => photoForm(photo),
      }),
    isNoContent,
  );
}

/** Removes the portrait of the patron `patronId` (step 6). Sending it again is safe. */
export function deletePortrait(
  patronId: string,
  client: ApiClient = api,
): Promise<Outcome<undefined>> {
  return settle(
    () =>
      client.DELETE("/api/v1/patrons/{id}/portrait", {
        params: { path: { id: patronId } },
      }),
    isNoContent,
  );
}

/**
 * The thumbnail of the portrait of the patron `patronId`, which the patrons
 * list shows in its column "Portrait" (step 8). A 404 `portraits.not_found`
 * means that the patron has no portrait. Any other failure makes the
 * thumbnail unavailable.
 */
export function loadPortraitThumbnail(
  patronId: string,
  signal: AbortSignal,
  client: ApiClient = api,
): Promise<StoredImage> {
  return loadStoredImage(
    () =>
      client.GET("/api/v1/patrons/{id}/portrait/thumbnail", {
        params: { path: { id: patronId } },
        parseAs: "blob",
        signal,
      }),
    "portraits.not_found",
  );
}
