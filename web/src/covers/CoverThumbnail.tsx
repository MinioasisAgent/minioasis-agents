import { useEffect, useState } from "react";
import { loadThumbnail, noCoverPhotoText, unavailableText } from "./coverApi";

/** What the cell shows. A photo is shown from an object URL in memory. */
type View =
  | { kind: "loading" }
  | { kind: "photo"; url: string }
  | { kind: "none" }
  | { kind: "unavailable" };

/**
 * The cover cell of a list's row (brief 012, part 2, step 7): the title's
 * thumbnail in a small box at most 40px high (brief 015, part 2, step 2),
 * which keeps the photo's aspect ratio. Without a photo, the box widens to
 * fit its line of text. `titleId` is the row's `bibliographicRecordId`. Each cell loads its
 * own thumbnail, so a failure affects only its own cell.
 */
export function CoverThumbnail({ titleId }: { titleId: string | null }) {
  // The view belongs to the title it was loaded for, so that a cell whose
  // title changes never shows the previous title's photo.
  const [loaded, setLoaded] = useState<{
    titleId: string | null;
    view: View;
  } | null>(null);

  useEffect(() => {
    // Leaving the list, and a change of title, abort the load and free the
    // photo's memory.
    const controller = new AbortController();
    let url: string | undefined;
    void loadThumbnail(titleId, controller.signal).then((thumbnail) => {
      if (controller.signal.aborted) {
        return;
      }
      if (thumbnail.kind === "photo") {
        url = URL.createObjectURL(thumbnail.image);
        setLoaded({ titleId, view: { kind: "photo", url } });
      } else {
        setLoaded({ titleId, view: thumbnail });
      }
    });
    return () => {
      controller.abort();
      if (url !== undefined) {
        URL.revokeObjectURL(url);
      }
    };
  }, [titleId]);

  const view: View =
    loaded?.titleId === titleId ? loaded.view : { kind: "loading" };

  return (
    <div className="inline-flex h-10 min-w-8 items-center justify-center overflow-hidden rounded-sm border border-border bg-muted">
      {view.kind === "photo" && (
        <img
          src={view.url}
          alt="Cover photo"
          className="h-full w-8 object-contain"
          // Bytes that the browser cannot show count as a failed load.
          onError={() => {
            setLoaded({ titleId, view: { kind: "unavailable" } });
          }}
        />
      )}
      {view.kind === "none" && <BoxText>{noCoverPhotoText}</BoxText>}
      {view.kind === "unavailable" && <BoxText>{unavailableText}</BoxText>}
    </div>
  );
}

function BoxText({ children }: { children: string }) {
  return (
    <span className="px-1.5 text-small whitespace-nowrap text-muted-foreground">
      {children}
    </span>
  );
}
