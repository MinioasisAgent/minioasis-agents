import { useEffect, useState, type ReactNode } from "react";
import { XIcon } from "lucide-react";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogClose,
  DialogContent,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import type { StoredImage } from "./storedPhoto";
import { useObjectUrl } from "./useObjectUrl";

/**
 * Where the enlarged photo comes from: a standard image that the page already
 * holds in memory, such as a photo not saved yet, or a standard image that is
 * loaded from the backend when staff click a thumbnail. `load` must be the
 * same function on every render.
 */
export type EnlargedSource =
  | { kind: "memory"; image: Blob }
  | {
      kind: "stored";
      id: string;
      load: (id: string, signal: AbortSignal) => Promise<StoredImage>;
    };

export const loadingText = "Loading…";

/**
 * A photo that staff can click to see its standard image enlarged in a
 * dialog (brief 012, part 2, step 8, and brief 018, part 2, step 10). The
 * photo is a button, so that the keyboard reaches it too. The dialog's content
 * exists only while the dialog is open, so a stored image is loaded only after
 * a click, and again after each click.
 */
export function EnlargeablePhoto({
  children,
  ...photo
}: EnlargedPhoto & {
  /** The photo as the page shows it. */
  children: ReactNode;
}) {
  const [open, setOpen] = useState(false);

  return (
    <>
      <button
        type="button"
        aria-haspopup="dialog"
        className="flex size-full cursor-zoom-in items-center justify-center focus-visible:-outline-offset-2"
        onClick={() => {
          setOpen(true);
        }}
      >
        {children}
      </button>
      <Dialog open={open} onOpenChange={setOpen}>
        {/* As wide as the image, at most the window's width less a margin;
            at least wide enough for the heading and "Loading…". */}
        <DialogContent className="w-max max-w-[calc(100vw-2rem)] min-w-80">
          <EnlargedPhotoWindow {...photo} />
        </DialogContent>
      </Dialog>
    </>
  );
}

/** What the dialog shows, and the texts it shows them with. */
export interface EnlargedPhoto {
  /** The title's or the patron's name, or "Cover photo" or "Portrait" for a photo not saved yet. */
  heading: string;
  source: EnlargedSource;
  /** The image's alternative text: "Cover photo" or "Portrait". */
  alt: string;
  /** What the dialog shows when the standard image cannot be loaded. */
  unavailableText: string;
}

/** The content of the open dialog: the heading, the × button, and the image. */
export function EnlargedPhotoWindow({
  heading,
  source,
  alt,
  unavailableText,
}: EnlargedPhoto) {
  const image = useEnlargedImage(source);
  const url = useObjectUrl(image?.kind === "photo" ? image.image : undefined);
  const [broken, setBroken] = useState<string | undefined>();

  let view: EnlargedView;
  if (image === undefined || (image.kind === "photo" && url === undefined)) {
    view = { kind: "loading" };
  } else if (image.kind !== "photo" || url === undefined || broken === url) {
    view = { kind: "unavailable" };
  } else {
    view = { kind: "photo", url };
  }

  return (
    <>
      {/* The heading does not widen the dialog: a long name wraps to the
          width that the image sets. */}
      <DialogHeader className="pr-10 [contain:inline-size]">
        <DialogTitle className="break-words">{heading}</DialogTitle>
      </DialogHeader>
      <EnlargedImage
        view={view}
        alt={alt}
        unavailableText={unavailableText}
        onBroken={setBroken}
      />
      <DialogClose
        render={
          <Button
            variant="ghost"
            size="icon"
            className="absolute top-4 right-4"
          />
        }
        aria-label="Close"
      >
        <XIcon aria-hidden="true" />
      </DialogClose>
    </>
  );
}

/** What the dialog shows in place of the image. */
export type EnlargedView =
  | { kind: "loading" }
  | { kind: "photo"; url: string }
  | { kind: "unavailable" };

/**
 * The standard image at its own size, shrunk only when the window is too
 * small for it, and never enlarged (brief 012, part 2, step 8). The height
 * left for it is the window's height less the dialog's margin, padding, and
 * heading.
 */
export function EnlargedImage({
  view,
  alt,
  unavailableText,
  onBroken,
}: {
  view: EnlargedView;
  alt: string;
  unavailableText: string;
  onBroken: (url: string) => void;
}) {
  switch (view.kind) {
    case "loading":
      return (
        <p role="status" className="text-body text-muted-foreground">
          {loadingText}
        </p>
      );
    case "unavailable":
      return (
        <p className="text-body text-muted-foreground">{unavailableText}</p>
      );
    case "photo":
      return (
        <img
          src={view.url}
          alt={alt}
          className="mx-auto h-auto max-h-[calc(100dvh-10rem)] w-auto max-w-full object-contain"
          // Bytes that the browser cannot show count as a failed load.
          onError={() => {
            onBroken(view.url);
          }}
        />
      );
  }
}

/**
 * The standard image of the source: at once for one in memory, which needs
 * no request, or after its load for a stored one. `undefined` while it loads.
 * Closing the dialog aborts the load.
 */
function useEnlargedImage(source: EnlargedSource): StoredImage | undefined {
  const [loaded, setLoaded] = useState<StoredImage | undefined>();
  const id = source.kind === "stored" ? source.id : undefined;
  const load = source.kind === "stored" ? source.load : undefined;

  useEffect(() => {
    if (id === undefined || load === undefined) {
      return;
    }
    const controller = new AbortController();
    void load(id, controller.signal).then((image) => {
      if (!controller.signal.aborted) {
        setLoaded(image);
      }
    });
    return () => {
      controller.abort();
    };
  }, [id, load]);

  return source.kind === "memory"
    ? { kind: "photo", image: source.image }
    : loaded;
}
