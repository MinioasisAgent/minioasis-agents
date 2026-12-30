import { useEffect, useId, useRef, useState, type ReactNode } from "react";
import { ChevronLeftIcon, ChevronRightIcon } from "lucide-react";
import { BatchCoversIcon, FailedPhotosIcon } from "@/components/ColourIcons";
import { PageHeading, SectionHeading } from "@/components/IconHeading";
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
  percentage,
  progressLine,
  waitingPhotos,
  type Batch,
  type BatchState,
} from "@/covers/batchCovers";
import { CoverBox } from "@/covers/TitleCover";
import { titlePageLink } from "@/lib/links";
import { formatCount } from "@/lib/paging";
import { cn } from "@/lib/utils";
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
      <div className="flex items-start justify-between gap-4">
        <div>
          <PageHeading icon={BatchCoversIcon}>Batch upload covers</PageHeading>
          <p className="text-body text-muted-foreground">
            Name each photo after the barcode of a copy, for example 30001.jpg.
          </p>
        </div>
        <Button
          variant="outline"
          disabled={state !== undefined && isRunning(state)}
          onClick={() => fileInput.current?.click()}
        >
          Choose photos
        </Button>
      </div>
      <PhotoFilesInput
        ref={fileInput}
        multiple
        onFiles={(files) => {
          setBatch(createBatch(files, batchCalls, setState));
        }}
      />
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
  const notHandled = countResults(state.photos)["not-handled"];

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
      {state.run !== "not-started" && <ResultTiles state={state} />}
      {state.run === "ended" && notHandled > 0 && (
        <div className="flex items-center gap-4">
          <p className="text-body tabular-nums">
            Not uploaded: {formatCount(notHandled)}
          </p>
          <Button onClick={batch.upload}>Upload the rest</Button>
        </div>
      )}
      <WaitingCard batch={batch} state={state} />
      <FailedPhotos batch={batch} state={state} />
    </>
  );
}

/** The result of the batch in four tiles beside each other (step 5). */
function ResultTiles({ state: { photos } }: { state: BatchState }) {
  const counts = countResults(photos);

  return (
    <dl className="grid grid-cols-4 gap-4">
      <Tile label="Photos" count={photos.length} />
      <Tile
        label="Uploaded"
        count={counts.uploaded}
        share={percentage(counts.uploaded, photos.length)}
        className="text-success"
      />
      <Tile
        label="Failed"
        count={counts.failed}
        share={percentage(counts.failed, photos.length)}
        className="text-destructive"
      />
      <Tile
        label="Waiting for your choice"
        count={counts.waiting}
        className="text-warning"
      >
        <dd className="text-small text-muted-foreground tabular-nums">
          Current cover kept: {formatCount(counts.kept)}
        </dd>
      </Tile>
    </dl>
  );
}

/** One tile of the result: a label, a large number in the colour of `className`, and its share of all photos. */
function Tile({
  label,
  count,
  share,
  className,
  children,
}: {
  label: string;
  count: number;
  share?: string;
  className?: string;
  children?: ReactNode;
}) {
  return (
    <div className="flex min-w-0 flex-col gap-1 rounded-xl border border-border bg-card p-4 shadow-xs">
      <dt className="text-label text-muted-foreground">{label}</dt>
      <dd className={cn("tabular-nums", className)}>
        <span className="text-stat">{formatCount(count)}</span>
        {share !== undefined && <span className="text-body"> ({share})</span>}
      </dd>
      {children}
    </div>
  );
}

/**
 * "This title already has a cover": the one waiting photo in view, with the
 * title's current cover beside it (step 6). While a new photo is stored, the
 * batch ignores every press on this card.
 */
function WaitingCard({ batch, state }: { batch: Batch; state: BatchState }) {
  const headingId = useId();
  const waiting = waitingPhotos(state.photos);
  const index = waiting.findIndex(({ key }) => key === state.inView);
  const inView = waiting[index];
  if (inView === undefined) {
    return null;
  }

  const { key, file, choice } = inView;
  const name = choice.title.title ?? `Title ${choice.title.id}`;

  return (
    <section
      aria-labelledby={headingId}
      className="flex flex-col gap-4 rounded-xl border border-border bg-card p-4 shadow-xs"
    >
      <div className="flex items-center justify-between gap-4">
        <SectionHeading id={headingId} icon={BatchCoversIcon}>
          This title already has a cover
        </SectionHeading>
        <div className="flex items-center gap-3">
          <Button
            variant="outline"
            size="icon"
            aria-label="Previous title"
            onClick={batch.showPrevious}
          >
            <ChevronLeftIcon aria-hidden="true" />
          </Button>
          <p className="text-body tabular-nums">
            {`${formatCount(index + 1)} of ${formatCount(waiting.length)}`}
          </p>
          <Button
            variant="outline"
            size="icon"
            aria-label="Next title"
            onClick={batch.showNext}
          >
            <ChevronRightIcon aria-hidden="true" />
          </Button>
        </div>
      </div>
      <div className="flex flex-col gap-1 break-words">
        <p className="text-card-title">
          <LinkedText cell={titlePageLink(choice.title.id, name)} />
        </p>
        <p className="text-body text-muted-foreground">{file.name}</p>
      </div>
      <div className="grid grid-cols-2 gap-4">
        <PhotoPanel
          label="Current cover"
          photoKey={key}
          image={choice.current}
          heading={name}
          className="bg-muted"
        >
          <Button
            variant="outline"
            onClick={() => {
              batch.keepCurrentCover(key);
            }}
          >
            Keep current cover
          </Button>
        </PhotoPanel>
        {/* A photo that is not saved yet has the heading "Cover photo"
            (brief 012, part 2, step 8). */}
        <PhotoPanel
          label="New photo"
          photoKey={key}
          image={choice.prepared.standard}
          heading="Cover photo"
          className="bg-changed"
        >
          <Button
            onClick={() => {
              batch.useNewPhoto(key);
            }}
          >
            {choice.save === "saving" ? "Saving photo…" : "Use new photo"}
          </Button>
        </PhotoPanel>
      </div>
      {choice.save === "failed" && (
        <p role="alert" className="text-small text-destructive">
          {failureReasons.tryAgain}
        </p>
      )}
      <Button
        variant="ghost"
        className="self-end text-brand underline-offset-4 hover:bg-transparent hover:text-brand hover:underline"
        onClick={batch.keepAllCurrentCovers}
      >
        Keep all current covers
      </Button>
    </section>
  );
}

/** One of the two photos of the card, up to 360 pixels wide, with its button below it (step 6). */
function PhotoPanel({
  label,
  photoKey,
  image,
  heading,
  className,
  children,
}: {
  label: string;
  photoKey: number;
  image: Blob;
  /** The heading of the enlarged photo. */
  heading: string;
  className: string;
  /** The panel's button. */
  children: ReactNode;
}) {
  return (
    <div className={cn("flex flex-col gap-3 rounded-lg p-4", className)}>
      <h3 className="text-label">{label}</h3>
      {/* The key closes an enlarged photo when the card shows another title. */}
      <CoverBox
        key={photoKey}
        image={{ kind: "photo", image }}
        heading={heading}
        className="aspect-3/4 h-auto w-full max-w-90 self-center"
      />
      {children}
    </div>
  );
}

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
      <div className="flex items-center gap-4">
        <SectionHeading id={headingId} icon={FailedPhotosIcon}>
          Failed photos
        </SectionHeading>
        {!isRunning(state) && state.photos.some(canTryAgain) && (
          <Button variant="outline" onClick={batch.tryFailedAgain}>
            Try the failed photos again
          </Button>
        )}
      </div>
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
