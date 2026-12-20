import { useRef, useState } from "react";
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
import { PhotoFileInput } from "@/photos/PhotoFileInput";
import { coverPhoto } from "@/photos/preparePhoto";
import {
  photoButtons,
  photoIsBusy,
  type StoredPhotoState,
} from "@/photos/storedPhoto";
import { useObjectUrl } from "@/photos/useObjectUrl";
import { useStoredPhoto, type StoredPhotoCalls } from "@/photos/useStoredPhoto";
import { deleteCover, loadCover, noCoverPhotoText, putCover } from "./coverApi";

const coverUnavailableText = "Cover photo unavailable";
const savingPhotoText = "Saving photo…";
const removingPhotoText = "Removing photo…";
const removeQuestion = "Remove the cover photo of this title?";

const coverCalls: StoredPhotoCalls = {
  load: (titleId, signal) => loadCover(titleId, "standard", signal),
  put: (titleId, photo) => putCover(titleId, photo),
  remove: (titleId) => deleteCover(titleId),
};

/**
 * The cover of the title's page, with add, replace, and remove (brief 012,
 * part 2, steps 1 to 6). The page gives each title a new instance, so that
 * nothing of another title stays. The rest of the page works whatever
 * happens here.
 */
export function TitleCover({ titleId }: { titleId: string }) {
  const cover = useStoredPhoto(titleId, coverPhoto, coverCalls);
  const { state } = cover;
  const [confirming, setConfirming] = useState(false);
  const fileInput = useRef<HTMLInputElement>(null);

  function chooseFile() {
    if (!cover.isBusy()) {
      fileInput.current?.click();
    }
  }

  const buttons = photoButtons(state.image);
  const saving = state.work.kind === "saving";
  const { work } = state;

  return (
    <div className="flex flex-col items-start gap-3">
      <CoverBox image={state.image} />

      <PhotoFileInput ref={fileInput} onFile={cover.prepareAndSave} />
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
                if (!photoIsBusy(state)) {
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
          <Button variant="outline" onClick={cover.tryAgain}>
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
                cover.remove();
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

/**
 * The 180 × 240 pixel box of the standard image, the size of the portrait on
 * the patron's page (step 1, and brief 039, part 2, step 8). The whole cover
 * shows, shrunk to fit and never cropped. A photo is shown from an object URL
 * in memory.
 */
function CoverBox({ image }: { image: StoredPhotoState["image"] }) {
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
      className="flex h-60 w-45 items-center justify-center overflow-hidden rounded-xl border border-border bg-muted"
    >
      {content}
    </div>
  );
}

function BoxText({ children }: { children: string }) {
  return (
    <span className="px-3 text-center text-body text-muted-foreground">
      {children}
    </span>
  );
}
