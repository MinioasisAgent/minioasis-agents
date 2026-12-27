import { useEffect, useState } from "react";
import { EnlargeablePhoto, type EnlargedSource } from "./EnlargeablePhoto";
import type { StoredImage } from "./storedPhoto";
import { thumbnailHeight, thumbnailWidth } from "./thumbnailSize";

/** What the cell shows. A photo is shown from an object URL in memory. */
export type ThumbnailView =
  | { kind: "loading" }
  | { kind: "photo"; url: string }
  | { kind: "none" }
  | { kind: "unavailable" };

/**
 * The photo cell of a list's row: a cover (brief 012, part 2, step 7) or a
 * portrait (brief 018, part 2, step 8), in a grey box of 90 × 120 pixels
 * (brief 020, part 2, step 8). The tiles without a photo have the same size.
 * Each cell loads its own thumbnail, so a failure affects only its own cell.
 * A click on the photo enlarges it: the dialog loads the record's standard
 * image with `loadStandard` (brief 012, part 2, step 8, and brief 018, part 2,
 * step 10). `load` and `loadStandard` must be the same functions on every
 * render.
 */
export function StoredThumbnail<Id extends string | null>({
  id,
  load,
  loadStandard,
  ...box
}: {
  /** The record whose photo the cell shows. */
  id: Id;
  load: (id: Id, signal: AbortSignal) => Promise<StoredImage>;
  loadStandard: (id: string, signal: AbortSignal) => Promise<StoredImage>;
} & Omit<ThumbnailBoxProps, "view" | "onBroken" | "enlargeFrom">) {
  // The view belongs to the record it was loaded for, so that a cell whose
  // record changes never shows the previous record's photo.
  const [loaded, setLoaded] = useState<{ id: Id; view: ThumbnailView } | null>(
    null,
  );

  useEffect(() => {
    // Leaving the list, and a change of record, abort the load and free the
    // photo's memory.
    const controller = new AbortController();
    let url: string | undefined;
    void load(id, controller.signal).then((thumbnail) => {
      if (controller.signal.aborted) {
        return;
      }
      if (thumbnail.kind === "photo") {
        url = URL.createObjectURL(thumbnail.image);
        setLoaded({ id, view: { kind: "photo", url } });
      } else {
        setLoaded({ id, view: thumbnail });
      }
    });
    return () => {
      controller.abort();
      if (url !== undefined) {
        URL.revokeObjectURL(url);
      }
    };
  }, [id, load]);

  const view: ThumbnailView =
    loaded?.id === id ? loaded.view : { kind: "loading" };

  return (
    <ThumbnailBox
      {...box}
      view={view}
      enlargeFrom={
        id === null ? undefined : { kind: "stored", id, load: loadStandard }
      }
      onBroken={() => {
        setLoaded({ id, view: { kind: "unavailable" } });
      }}
    />
  );
}

interface ThumbnailBoxProps {
  view: ThumbnailView;
  /** Where the enlarged photo comes from; `undefined` for a row without a record, which has no photo. */
  enlargeFrom: EnlargedSource | undefined;
  /** Runs when the browser cannot show the thumbnail's bytes. */
  onBroken: () => void;
  /** The dialog's heading: the title's or the patron's name. */
  heading: string;
  alt: string;
  noPhotoText: string;
  unavailableText: string;
  /** What the dialog shows when the standard image cannot be loaded. */
  enlargedUnavailableText: string;
  imageClassName: string;
}

/**
 * The box of a thumbnail in each of its states. Only a photo can be clicked;
 * the tiles without one cannot.
 */
export function ThumbnailBox({
  view,
  enlargeFrom,
  onBroken,
  heading,
  alt,
  noPhotoText,
  unavailableText,
  enlargedUnavailableText,
  imageClassName,
}: ThumbnailBoxProps) {
  const image =
    view.kind === "photo" ? (
      <img
        src={view.url}
        alt={alt}
        className={imageClassName}
        // Bytes that the browser cannot show count as a failed load.
        onError={onBroken}
      />
    ) : null;

  return (
    // A block-level box of a fixed size, so that every state gives the row
    // the same height, which the page size relies on (`thumbnailRowHeight`,
    // FE-008). An inline box would sit on the text's baseline and make the
    // row taller.
    <div
      className="flex items-center justify-center overflow-hidden rounded-sm border border-border bg-muted"
      style={{ width: thumbnailWidth, height: thumbnailHeight }}
    >
      {image !== null &&
        (enlargeFrom === undefined ? (
          image
        ) : (
          <EnlargeablePhoto
            heading={heading}
            source={enlargeFrom}
            alt={alt}
            unavailableText={enlargedUnavailableText}
          >
            {image}
          </EnlargeablePhoto>
        ))}
      {view.kind === "none" && <BoxText>{noPhotoText}</BoxText>}
      {view.kind === "unavailable" && <BoxText>{unavailableText}</BoxText>}
    </div>
  );
}

function BoxText({ children }: { children: string }) {
  return (
    <span className="px-1.5 text-center text-small whitespace-normal text-muted-foreground">
      {children}
    </span>
  );
}
