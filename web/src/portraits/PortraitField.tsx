import { useId, useRef } from "react";
import { Button } from "@/components/ui/button";
import { EnlargeablePhoto } from "@/photos/EnlargeablePhoto";
import { PhotoFileInput } from "@/photos/PhotoFileInput";
import { useObjectUrl } from "@/photos/useObjectUrl";
import type { PhotoChoice } from "@/photos/usePhotoChoice";
import { noPortraitText, portraitUnavailableText } from "./portraitApi";

/**
 * The optional portrait of Add patron, beside its fields (brief 018, part 2,
 * steps 1 to 3): a 180 × 240 pixel box (brief 020, part 2, step 7), and the
 * buttons to choose a photo.
 * Nothing is stored until the patron is added, so "Remove" only clears the
 * choice. While the form waits for its answer, a press does nothing.
 */
export function PortraitField({
  choice,
  sending,
  onFile,
  onRemove,
}: {
  choice: PhotoChoice;
  sending: boolean;
  onFile: (file: File) => void;
  onRemove: () => void;
}) {
  const messageId = useId();
  const fileInput = useRef<HTMLInputElement>(null);
  const chosen = choice.kind === "ready" ? choice.photo : undefined;
  const preview = useObjectUrl(chosen?.standard);

  function chooseFile() {
    if (!sending) {
      fileInput.current?.click();
    }
  }

  return (
    <div
      role="group"
      aria-label="Portrait"
      className="flex w-45 shrink-0 flex-col items-start gap-2"
    >
      <div className="flex h-60 w-45 items-center justify-center overflow-hidden rounded-md border border-border bg-muted">
        {chosen === undefined || preview === undefined ? (
          <span className="px-2 text-center text-small text-muted-foreground">
            {noPortraitText}
          </span>
        ) : (
          // The enlarged portrait comes from memory (brief 018, part 2,
          // step 10).
          <EnlargeablePhoto
            heading="Portrait"
            source={{ kind: "memory", image: chosen.standard }}
            alt="Portrait"
            unavailableText={portraitUnavailableText}
          >
            <img
              src={preview}
              alt="Chosen portrait"
              className="h-full w-full object-cover"
            />
          </EnlargeablePhoto>
        )}
      </div>
      <PhotoFileInput ref={fileInput} onFile={onFile} />
      {choice.kind === "ready" ? (
        <>
          <Button variant="outline" onClick={chooseFile}>
            Replace portrait
          </Button>
          <Button
            variant="outline"
            onClick={() => {
              if (!sending) {
                onRemove();
              }
            }}
          >
            Remove
          </Button>
        </>
      ) : (
        <Button
          variant="outline"
          onClick={chooseFile}
          aria-describedby={choice.kind === "failed" ? messageId : undefined}
        >
          Upload portrait
        </Button>
      )}
      {choice.kind === "preparing" && (
        <p role="status" className="text-small text-muted-foreground">
          Preparing the portrait…
        </p>
      )}
      {choice.kind === "failed" && (
        <p id={messageId} role="alert" className="text-small text-destructive">
          {choice.message}
        </p>
      )}
    </div>
  );
}
