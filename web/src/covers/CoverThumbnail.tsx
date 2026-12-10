import { StoredThumbnail } from "@/photos/StoredThumbnail";
import { loadThumbnail, noCoverPhotoText, unavailableText } from "./coverApi";

/**
 * The cover cell of a list's row (brief 012, part 2, step 7), which keeps the
 * photo's aspect ratio. `titleId` is the row's `bibliographicRecordId`; a row
 * without one shows "No cover photo".
 */
export function CoverThumbnail({ titleId }: { titleId: string | null }) {
  return (
    <StoredThumbnail
      id={titleId}
      load={loadThumbnail}
      alt="Cover photo"
      noPhotoText={noCoverPhotoText}
      unavailableText={unavailableText}
      imageClassName="h-full w-8 object-contain"
    />
  );
}
