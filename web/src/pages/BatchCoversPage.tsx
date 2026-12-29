import { memo, useEffect, useId, useRef, useState } from "react";
import { LinkedText } from "@/components/LinkedText";
import { ResizableTable, type TableColumn } from "@/components/ResizableTable";
import { Button } from "@/components/ui/button";
import { TableBody, TableCell, TableRow } from "@/components/ui/table";
import {
  batchCalls,
  canTryAgain,
  chosenLine,
  countResults,
  createBatch,
  failureReasons,
  isRunning,
  progressLine,
  resultLines,
  type Batch,
  type BatchState,
  type WaitingChoice,
} from "@/covers/batchCovers";
import { CoverBox } from "@/covers/TitleCover";
import { titlePageLink } from "@/lib/links";
import { PhotoFilesInput } from "@/photos/PhotoFileInput";

/** The columns of "Failed photos", each as wide as its content (FE-009). */
const failedColumns: TableColumn[] = [
  { key: "file", header: "File" },
  { key: "reason", header: "Reason" },
];

/**
 * The page "Batch upload covers", `/batch-covers` (brief 059, part 2). Each
 * choice of photos is a new batch. Leaving the page, or choosing again, closes
 * the batch.
 */
export function BatchCoversPage() {
  const [batch, setBatch] = useState<Batch>();
  const [state, setState] = useState<BatchState>();
  const fileInput = useRef<HTMLInputElement>(null);

  useEffect(
    () => () => {
      batch?.close();
    },
    [batch],
  );

  return (
    <div className="flex flex-col gap-6">
      <h1 className="text-page-title">Batch upload covers</h1>
      <p className="text-body">
        Name each photo after the barcode of a copy, for example 30001.jpg.
      </p>
      <PhotoFilesInput
        ref={fileInput}
        multiple
        onFiles={(files) => {
          setBatch(createBatch(files, batchCalls, setState));
        }}
      />
      <Button
        variant="outline"
        className="self-start"
        disabled={state !== undefined && isRunning(state)}
        onClick={() => fileInput.current?.click()}
      >
        Choose photos
      </Button>
      {batch !== undefined && state !== undefined && (
        <BatchView batch={batch} state={state} />
      )}
    </div>
  );
}

/** Everything below "Choose photos" once staff have chosen photos (steps 2 to 7). */
export function BatchView({
  batch,
  state,
}: {
  batch: Batch;
  state: BatchState;
}) {
  const running = isRunning(state);

  return (
    <>
      {state.run !== "ended" && (
        <div className="flex items-center gap-4">
          <p className="text-body">{chosenLine(state.photos.length)}</p>
          <Button disabled={running} onClick={batch.upload}>
            Upload
          </Button>
        </div>
      )}
      {running && (
        <div className="flex items-center gap-4">
          <p role="status" className="text-body tabular-nums">
            {progressLine(state)}
          </p>
          <Button
            variant="outline"
            disabled={state.run === "stopping"}
            onClick={batch.stop}
          >
            Stop
          </Button>
        </div>
      )}
      {state.run !== "not-started" && (
        <ul className="flex flex-col gap-1 text-body tabular-nums">
          {resultLines(state).map((line) => (
            <li key={line}>{line}</li>
          ))}
        </ul>
      )}
      {state.run === "ended" &&
        countResults(state.photos)["not-handled"] > 0 && (
          <Button className="self-start" onClick={batch.upload}>
            Upload the rest
          </Button>
        )}
      <WaitingChoices batch={batch} state={state} />
      <FailedPhotos batch={batch} state={state} />
    </>
  );
}

/** "These titles already have a cover": one row for each photo that waits for a choice (step 6). */
function WaitingChoices({ batch, state }: { batch: Batch; state: BatchState }) {
  const headingId = useId();
  const rows = state.photos.flatMap(({ key, file, result }) =>
    result.kind === "waiting" ? [{ key, file, choice: result }] : [],
  );
  if (rows.length === 0) {
    return null;
  }

  return (
    <section
      aria-labelledby={headingId}
      className="flex flex-col items-start gap-4"
    >
      <h2 id={headingId} className="text-section-title">
        These titles already have a cover
      </h2>
      <Button variant="outline" onClick={batch.keepAllCurrentCovers}>
        Keep all current covers
      </Button>
      <ul className="flex w-full flex-col gap-4">
        {rows.map(({ key, file, choice }) => (
          <WaitingRow
            key={key}
            batch={batch}
            photoKey={key}
            fileName={file.name}
            choice={choice}
          />
        ))}
      </ul>
    </section>
  );
}

/**
 * One photo that waits, with the two photos side by side (step 6). The list
 * can hold hundreds of rows and the page draws again for every photo of the
 * run, so a row draws again only when it changes itself.
 */
const WaitingRow = memo(function WaitingRow({
  batch,
  photoKey,
  fileName,
  choice,
}: {
  batch: Batch;
  photoKey: number;
  fileName: string;
  choice: WaitingChoice;
}) {
  const { title, current, prepared, save } = choice;
  const name = title.title ?? `Title ${title.id}`;

  return (
    <li className="flex flex-col items-start gap-3 rounded-xl border border-border bg-card p-4 text-body shadow-xs">
      <div className="flex flex-col gap-1 break-all">
        <span>{fileName}</span>
        <span>
          <LinkedText cell={titlePageLink(title.id, name)} />
        </span>
      </div>
      <div className="flex gap-6">
        <figure className="flex flex-col gap-2">
          <figcaption className="text-label">Current cover</figcaption>
          <CoverBox image={{ kind: "photo", image: current }} heading={name} />
        </figure>
        <figure className="flex flex-col gap-2">
          <figcaption className="text-label">New photo</figcaption>
          {/* A photo that is not saved yet has the heading "Cover photo"
              (brief 012, part 2, step 8). */}
          <CoverBox
            image={{ kind: "photo", image: prepared.standard }}
            heading="Cover photo"
          />
        </figure>
      </div>
      {save === "failed" && (
        <p role="alert" className="text-small text-destructive">
          {failureReasons.tryAgain}
        </p>
      )}
      <div className="flex gap-2">
        <Button
          variant="outline"
          onClick={() => {
            batch.keepCurrentCover(photoKey);
          }}
        >
          Keep current cover
        </Button>
        <Button
          variant="outline"
          onClick={() => {
            batch.useNewPhoto(photoKey);
          }}
        >
          {save === "saving" ? "Saving photo…" : "Use new photo"}
        </Button>
      </div>
    </li>
  );
});

/** "Failed photos": one row for each failed photo, with its reason (step 7). */
function FailedPhotos({ batch, state }: { batch: Batch; state: BatchState }) {
  const headingId = useId();
  const rows = state.photos.flatMap(({ key, file, result }) =>
    result.kind === "failed" ? [{ key, file, reason: result.reason }] : [],
  );
  if (rows.length === 0) {
    return null;
  }

  return (
    <section
      aria-labelledby={headingId}
      className="flex flex-col items-start gap-4"
    >
      <h2 id={headingId} className="text-section-title">
        Failed photos
      </h2>
      {!isRunning(state) && state.photos.some(canTryAgain) && (
        <Button variant="outline" onClick={batch.tryFailedAgain}>
          Try the failed photos again
        </Button>
      )}
      <ResizableTable storageKey="failedPhotos" columns={failedColumns}>
        <TableBody>
          {rows.map(({ key, file, reason }) => (
            <TableRow key={key}>
              <TableCell>{file.name}</TableCell>
              <TableCell>{reason}</TableCell>
            </TableRow>
          ))}
        </TableBody>
      </ResizableTable>
    </section>
  );
}
