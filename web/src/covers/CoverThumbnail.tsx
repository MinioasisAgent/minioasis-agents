import { StoredThumbnail } from "@/photos/StoredThumbnail";
import {
  coverUnavailableText,
  loadStandardCover,
  loadThumbnail,
  noCoverPhotoText,
  unavailableText,
} from "./coverApi";

/**
 * The cover cell of a list's row (brief 012, part 2, step 7), which keeps the
 * photo's aspect ratio. `titleId` is the row's `bibliographicRecordId`; a row
 * without one shows "No cover photo". A click on the cover enlarges it, under
 * the heading `title`, the title's name (step 8).
 */
export function CoverThumbnail({
  titleId,
  title,
}: {
  titleId: string | null;
  title: string;
}) {
  return (
    <StoredThumbnail
      id={titleId}
      load={loadThumbnail}
      loadStandard={loadStandardCover}
      heading={title}
      alt="Cover photo"
      noPhotoText={noCoverPhotoText}
      unavailableText={unavailableText}
      enlargedUnavailableText={coverUnavailableText}
      imageClassName="size-full object-contain"
    />
  );
}
