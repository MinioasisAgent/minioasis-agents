import { StoredThumbnail } from "@/photos/StoredThumbnail";
import {
  loadPortraitThumbnail,
  noPortraitText,
  thumbnailUnavailableText,
} from "./portraitApi";

/**
 * The portrait cell of a row of the patrons list (brief 018, part 2, step 8):
 * the thumbnail, a grey tile "No portrait" when there is none, and
 * "Unavailable" when it cannot be loaded.
 */
export function PortraitThumbnail({ patronId }: { patronId: string }) {
  return (
    <StoredThumbnail
      id={patronId}
      load={loadPortraitThumbnail}
      alt="Portrait"
      noPhotoText={noPortraitText}
      unavailableText={thumbnailUnavailableText}
      imageClassName="h-full w-8 object-cover"
    />
  );
}
