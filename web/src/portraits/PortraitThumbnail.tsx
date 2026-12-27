import { StoredThumbnail } from "@/photos/StoredThumbnail";
import {
  loadPortrait,
  loadPortraitThumbnail,
  noPortraitText,
  portraitUnavailableText,
  thumbnailUnavailableText,
} from "./portraitApi";

/**
 * The portrait cell of a row of the patrons list (brief 018, part 2, step 8):
 * the thumbnail, a grey tile "No portrait" when there is none, and
 * "Unavailable" when it cannot be loaded. A click on the portrait enlarges
 * it, under the heading `name`, the patron's name (step 10).
 */
export function PortraitThumbnail({
  patronId,
  name,
}: {
  patronId: string;
  name: string;
}) {
  return (
    <StoredThumbnail
      id={patronId}
      load={loadPortraitThumbnail}
      loadStandard={loadPortrait}
      heading={name}
      alt="Portrait"
      noPhotoText={noPortraitText}
      unavailableText={thumbnailUnavailableText}
      enlargedUnavailableText={portraitUnavailableText}
      imageClassName="size-full object-cover"
    />
  );
}
