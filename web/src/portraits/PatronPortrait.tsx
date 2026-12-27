import { useEffect, useEffectEvent, useRef, useState } from "react";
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
import { EnlargeablePhoto } from "@/photos/EnlargeablePhoto";
import { PhotoFileInput } from "@/photos/PhotoFileInput";
import { portraitPhoto } from "@/photos/preparePhoto";
import {
  photoButtons,
  photoIsBusy,
  type StoredPhotoState,
} from "@/photos/storedPhoto";
import { useObjectUrl } from "@/photos/useObjectUrl";
import { useStoredPhoto, type StoredPhotoCalls } from "@/photos/useStoredPhoto";
import {
  deletePortrait,
  loadPortrait,
  noPortraitText,
  portraitUnavailableText,
  putPortrait,
} from "./portraitApi";

const savingPortraitText = "Saving portrait…";
const removingPortraitText = "Removing portrait…";
const removePortraitQuestion = "Remove the portrait of this patron?";

const portraitCalls: StoredPhotoCalls = {
  load: (patronId, signal) => loadPortrait(patronId, signal),
  put: (patronId, photo) => putPortrait(patronId, photo),
  remove: (patronId) => deletePortrait(patronId),
};

/**
 * The portrait of the patron's page, with upload, replace, and remove (brief
 * 018, part 2, steps 6 and 7). A chosen photo is prepared and saved at once.
 * The page gives each patron a new instance, so that nothing of another
 * patron stays. The rest of the page works whatever happens here.
 *
 * `onSaved` runs once, after the first portrait saved here, so that the page
 * can drop the panel "the portrait was not saved" (step 5). It runs from an
 * effect, so a save that ends after staff left the patron changes nothing.
 *
 * A click on the portrait enlarges it, under the heading `name`, the
 * patron's name, or "Portrait" while the patron loads (step 10).
 */
export function PatronPortrait({
  patronId,
  name,
  onSaved,
}: {
  patronId: string;
  name: string | undefined;
  onSaved: () => void;
}) {
  const [saved, setSaved] = useState(false);
  // Only `put` is wrapped. `load` stays the same function, so that no render
  // loads the portrait again.
  const calls: StoredPhotoCalls = {
    ...portraitCalls,
    put: async (id, photo) => {
      const outcome = await portraitCalls.put(id, photo);
      if (outcome.ok) {
        setSaved(true);
      }
      return outcome;
    },
  };
  const portrait = useStoredPhoto(patronId, portraitPhoto, calls);
  const reportSaved = useEffectEvent(onSaved);
  useEffect(() => {
    if (saved) {
      reportSaved();
    }
  }, [saved]);
  const { state } = portrait;
  const { work } = state;
  const [confirming, setConfirming] = useState(false);
  const fileInput = useRef<HTMLInputElement>(null);

  function chooseFile() {
    if (!portrait.isBusy()) {
      fileInput.current?.click();
    }
  }

  const buttons = photoButtons(state.image);
  const savingLine =
    work.kind === "saving" ? (
      <p role="status" className="text-small text-muted-foreground">
        {savingPortraitText}
      </p>
    ) : null;

  return (
    <div className="flex shrink-0 flex-col items-start gap-3">
      <PortraitBox image={state.image} heading={name ?? "Portrait"} />

      <PhotoFileInput ref={fileInput} onFile={portrait.prepareAndSave} />
      {buttons === "add" && (
        <div className="flex items-center gap-3">
          <Button variant="outline" onClick={chooseFile}>
            Upload portrait
          </Button>
          {savingLine}
        </div>
      )}
      {buttons === "replace-remove" && (
        <div className="flex flex-col items-start gap-2">
          <div className="flex items-center gap-3">
            <Button variant="outline" onClick={chooseFile}>
              Replace portrait
            </Button>
            {savingLine}
          </div>
          <div className="flex items-center gap-3">
            <Button
              variant="outline"
              onClick={() => {
                if (!photoIsBusy(state)) {
                  setConfirming(true);
                }
              }}
            >
              Remove portrait
            </Button>
            {work.kind === "removing" && (
              <p role="status" className="text-small text-muted-foreground">
                {removingPortraitText}
              </p>
            )}
          </div>
        </div>
      )}

      {work.kind === "prepare-failed" && (
        <p role="alert" className="w-72 text-small text-destructive">
          {work.message}
        </p>
      )}
      {(work.kind === "save-failed" || work.kind === "remove-failed") && (
        <div className="flex w-72 flex-col items-start gap-4">
          <FailureAlert failure={work.failure} />
          <Button variant="outline" onClick={portrait.tryAgain}>
            Try again
          </Button>
        </div>
      )}

      <Dialog open={confirming} onOpenChange={setConfirming}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>{removePortraitQuestion}</DialogTitle>
          </DialogHeader>
          <DialogFooter>
            <DialogClose render={<Button variant="outline" />}>
              Cancel
            </DialogClose>
            <Button
              variant="destructive"
              onClick={() => {
                setConfirming(false);
                portrait.remove();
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
 * The 180 × 240 pixel box of the portrait (step 6, and brief 020, part 2,
 * step 7). The portrait is already cut to 3:4, so it fills the box. A photo is
 * shown from an object URL in memory. The box already holds the standard
 * image, so enlarging it needs no request.
 */
function PortraitBox({
  image,
  heading,
}: {
  image: StoredPhotoState["image"];
  heading: string;
}) {
  const url = useObjectUrl(image.kind === "photo" ? image.image : undefined);
  const [broken, setBroken] = useState<string | undefined>();

  let content;
  if (image.kind === "none") {
    content = <BoxText>{noPortraitText}</BoxText>;
  } else if (
    image.kind === "unavailable" ||
    (url !== undefined && broken === url)
  ) {
    content = <BoxText>{portraitUnavailableText}</BoxText>;
  } else if (image.kind === "photo" && url !== undefined) {
    content = (
      <EnlargeablePhoto
        heading={heading}
        source={{ kind: "memory", image: image.image }}
        alt="Portrait"
        unavailableText={portraitUnavailableText}
      >
        <img
          src={url}
          alt="Portrait"
          className="h-full w-full object-cover"
          // Bytes that the browser cannot show count as an unavailable portrait.
          onError={() => {
            setBroken(url);
          }}
        />
      </EnlargeablePhoto>
    );
  }

  return (
    <div
      aria-busy={image.kind === "loading" || undefined}
      className="flex h-60 w-45 items-center justify-center overflow-hidden rounded-md border border-border bg-muted"
    >
      {content}
    </div>
  );
}

function BoxText({ children }: { children: string }) {
  return (
    <span className="px-1.5 text-center text-small text-muted-foreground">
      {children}
    </span>
  );
}
