import { useEffect, useState } from "react";
import type { StoredImage } from "./storedPhoto";
import { thumbnailHeight, thumbnailWidth } from "./thumbnailSize";

/** What the cell shows. A photo is shown from an object URL in memory. */
type View =
  | { kind: "loading" }
  | { kind: "photo"; url: string }
  | { kind: "none" }
  | { kind: "unavailable" };

/**
 * The photo cell of a list's row: a cover (brief 012, part 2, step 7) or a
 * portrait (brief 018, part 2, step 8), in a grey box of 90 × 120 pixels
 * (brief 020, part 2, step 8). The tiles without a photo have the same size.
 * Each cell loads its own thumbnail, so a failure affects only its own cell.
 * `load` must be the same function on every render.
 */
export function StoredThumbnail<Id extends string | null>({
  id,
  load,
  alt,
  noPhotoText,
  unavailableText,
  imageClassName,
}: {
  /** The record whose photo the cell shows. */
  id: Id;
  load: (id: Id, signal: AbortSignal) => Promise<StoredImage>;
  alt: string;
  noPhotoText: string;
  unavailableText: string;
  imageClassName: string;
}) {
  // The view belongs to the record it was loaded for, so that a cell whose
  // record changes never shows the previous record's photo.
  const [loaded, setLoaded] = useState<{ id: Id; view: View } | null>(null);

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

  const view: View = loaded?.id === id ? loaded.view : { kind: "loading" };

  return (
    // A block-level box of a fixed size, so that every state gives the row
    // the same height, which the page size relies on (`thumbnailRowHeight`,
    // FE-008). An inline box would sit on the text's baseline and make the
    // row taller.
    <div
      className="flex items-center justify-center overflow-hidden rounded-sm border border-border bg-muted"
      style={{ width: thumbnailWidth, height: thumbnailHeight }}
    >
      {view.kind === "photo" && (
        <img
          src={view.url}
          alt={alt}
          className={imageClassName}
          // Bytes that the browser cannot show count as a failed load.
          onError={() => {
            setLoaded({ id, view: { kind: "unavailable" } });
          }}
        />
      )}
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
