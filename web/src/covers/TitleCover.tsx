import { useEffect, useReducer, useRef, useState } from "react";
import { FailureAlert } from "@/components/FailureAlert";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogClose,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import {
  deleteCover,
  loadCover,
  noCoverPhotoText,
  putCover,
  type PreparedPhoto,
} from "./coverApi";
import { PhotoFileInput } from "./PhotoFileInput";
import {
  coverButtons,
  coverIsBusy,
  coverUnavailableText,
  loadingCover,
  nextTitleCover,
  removeQuestion,
  removingPhotoText,
  savingPhotoText,
  type TitleCoverState,
} from "./titleCover";
import { preparePhotoInBrowser } from "./preparePhoto";

/**
 * The cover of the title's page, with add, replace, and remove (brief 012,
 * part 2, steps 1 to 6). The page gives each title a new instance, so that
 * nothing of another title stays. The rest of the page works whatever
 * happens here.
 */
export function TitleCover({ titleId }: { titleId: string }) {
  const [state, dispatch] = useReducer(nextTitleCover, loadingCover);
  const [confirming, setConfirming] = useState(false);
  const fileInput = useRef<HTMLInputElement>(null);
  // Set at once, before React renders, so that one press is one request (step 4).
  const busy = useRef(false);

  useEffect(() => {
    const controller = new AbortController();
    void loadCover(titleId, "standard", controller.signal).then((image) => {
      if (!controller.signal.aborted) {
        dispatch({ kind: "loaded", image });
      }
    });
    return () => {
      controller.abort();
    };
  }, [titleId]);

  async function save(photo: PreparedPhoto) {
    busy.current = true;
    dispatch({ kind: "save-started" });
    const outcome = await putCover(titleId, photo);
    busy.current = false;
    dispatch({ kind: "save-ended", photo, outcome });
  }

  async function prepareAndSave(file: File) {
    if (busy.current) {
      return;
    }
    busy.current = true;
    dispatch({ kind: "save-started" });
    const preparation = await preparePhotoInBrowser(file);
    if (!preparation.ok) {
      busy.current = false;
      dispatch({ kind: "prepare-failed", message: preparation.message });
      return;
    }
    await save(preparation.photo);
  }

  async function remove() {
    busy.current = true;
    dispatch({ kind: "remove-started" });
    const outcome = await deleteCover(titleId);
    busy.current = false;
    dispatch({ kind: "remove-ended", outcome });
  }

  function chooseFile() {
    if (!busy.current) {
      fileInput.current?.click();
    }
  }

  function tryAgain() {
    if (busy.current) {
      return;
    }
    if (state.work.kind === "save-failed") {
      void save(state.work.photo);
    } else if (state.work.kind === "remove-failed") {
      void remove();
    }
  }

  const buttons = coverButtons(state.image);
  const saving = state.work.kind === "saving";
  const { work } = state;

  return (
    <div className="flex flex-col items-start gap-3">
      <CoverBox image={state.image} />

      <PhotoFileInput
        ref={fileInput}
        onFile={(file) => void prepareAndSave(file)}
      />
      <div className="flex flex-wrap items-center gap-2">
        {buttons === "add" && (
          <Button variant="outline" onClick={chooseFile}>
            {saving ? savingPhotoText : "Add cover photo"}
          </Button>
        )}
        {buttons === "replace-remove" && (
          <>
            <Button variant="outline" onClick={chooseFile}>
              {saving ? savingPhotoText : "Replace photo"}
            </Button>
            <Button
              variant="outline"
              onClick={() => {
                if (!coverIsBusy(state)) {
                  setConfirming(true);
                }
              }}
            >
              {work.kind === "removing" ? removingPhotoText : "Remove photo"}
            </Button>
          </>
        )}
      </div>

      {work.kind === "prepare-failed" && (
        <p role="alert" className="text-small text-destructive">
          {work.message}
        </p>
      )}
      {(work.kind === "save-failed" || work.kind === "remove-failed") && (
        <div className="flex flex-col items-start gap-4">
          <FailureAlert failure={work.failure} />
          <Button variant="outline" onClick={tryAgain}>
            Try again
          </Button>
        </div>
      )}

      <Dialog open={confirming} onOpenChange={setConfirming}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>{removeQuestion}</DialogTitle>
          </DialogHeader>
          <DialogFooter>
            <DialogClose render={<Button variant="outline" />}>
              Cancel
            </DialogClose>
            <Button
              variant="destructive"
              onClick={() => {
                setConfirming(false);
                if (!busy.current) {
                  void remove();
                }
              }}
            >
              Remove
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  );
}

/** The box of the standard image (step 1). A photo is shown from an object URL in memory. */
function CoverBox({ image }: { image: TitleCoverState["image"] }) {
  const url = useObjectUrl(image.kind === "photo" ? image.image : undefined);
  const [broken, setBroken] = useState<string | undefined>();

  let content;
  if (image.kind === "none") {
    content = <BoxText>{noCoverPhotoText}</BoxText>;
  } else if (
    image.kind === "unavailable" ||
    (url !== undefined && broken === url)
  ) {
    content = <BoxText>{coverUnavailableText}</BoxText>;
  } else if (url !== undefined) {
    content = (
      <img
        src={url}
        alt="Cover photo"
        className="h-full w-full object-contain"
        // Bytes that the browser cannot show count as an unavailable photo.
        onError={() => {
          setBroken(url);
        }}
      />
    );
  }

  return (
    <div
      aria-busy={image.kind === "loading" || undefined}
      className="flex h-80 w-60 items-center justify-center overflow-hidden rounded-xl border border-border bg-muted"
    >
      {content}
    </div>
  );
}

/** An object URL for the blob, freed when the blob changes or the box goes. */
export function useObjectUrl(blob: Blob | undefined): string | undefined {
  const [url, setUrl] = useState<{ blob: Blob; url: string } | undefined>();

  useEffect(() => {
    if (blob === undefined) {
      return;
    }
    const created = URL.createObjectURL(blob);
    setUrl({ blob, url: created });
    return () => {
      URL.revokeObjectURL(created);
    };
  }, [blob]);

  return url !== undefined && url.blob === blob ? url.url : undefined;
}

function BoxText({ children }: { children: string }) {
  return (
    <span className="px-3 text-center text-body text-muted-foreground">
      {children}
    </span>
  );
}
