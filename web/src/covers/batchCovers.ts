import type { Outcome } from "@/api/settle";
import { formatCount } from "@/lib/paging";
import {
  coverPhoto,
  noWebpMessage,
  preparePhotoInBrowser,
  tooDetailedMessage,
  unreadablePhotoMessage,
  type Preparation,
  type PreparedPhoto,
} from "@/photos/preparePhoto";
import type { StoredImage } from "@/photos/storedPhoto";
import type { TitleOfCopy } from "@/titles/answers";
import { findTitleByBarcode } from "@/titles/titleApi";
import { loadStandardCover, putCover } from "./coverApi";

/**
 * The batch upload of cover photos (brief 059, part 2): what the page knows
 * about each photo that staff chose, and the run that handles the photos, a
 * few at the same time.
 */

/** How many photos the page handles at the same time at most (rule 5). */
const photosAtOnce = 4;

/** The reasons of a failed photo (step 7). */
export const failureReasons = {
  notABarcode: "The file name is not a barcode.",
  noCopy: "No copy has this barcode.",
  unreadable: "This file is not a photo that Minioasis can read.",
  tooDetailed: "This photo is too detailed to store.",
  noWebp: noWebpMessage,
  tryAgain: "Minioasis could not handle this photo. Try again.",
} as const;

export type FailureReason =
  (typeof failureReasons)[keyof typeof failureReasons];

/** A photo whose title already has a cover, until staff choose one of the two (step 6). */
export interface WaitingChoice {
  kind: "waiting";
  title: TitleOfCopy;
  /** The standard image of the title's stored cover. */
  current: Blob;
  /** The two images that the browser prepared from the photo. */
  prepared: PreparedPhoto;
  /** What "Use new photo" does: nothing yet, it runs, or its last attempt failed. */
  save: "idle" | "saving" | "failed";
}

/** `not-handled` means that the page has not started the photo, and `in-hand` that it has started but not finished it. */
export type PhotoResult =
  | { kind: "not-handled" }
  | { kind: "in-hand" }
  | { kind: "uploaded" }
  | { kind: "kept" }
  | { kind: "failed"; reason: FailureReason }
  | WaitingChoice;

/** One file that staff chose. Its `key` is its place in the batch, because two files can have the same name. */
export interface BatchPhoto {
  key: number;
  file: File;
  result: PhotoResult;
}

export interface BatchState {
  /** The photos in the order of their file names. */
  photos: BatchPhoto[];
  /** `stopping` means that staff pressed "Stop" and the photos in hand still run. */
  run: "not-started" | "running" | "stopping" | "ended";
  /** The key of the waiting photo that the card shows, or undefined while no photo waits (step 6). */
  inView: number | undefined;
}

/** What the batch needs from the API and the browser, replaced in tests. */
export interface BatchCalls {
  findTitle: (
    barcode: string,
    signal: AbortSignal,
  ) => Promise<Outcome<TitleOfCopy>>;
  loadCover: (titleId: string, signal: AbortSignal) => Promise<StoredImage>;
  putCover: (
    titleId: string,
    photo: PreparedPhoto,
  ) => Promise<Outcome<undefined>>;
  prepare: (file: File) => Promise<Preparation>;
}

export const batchCalls: BatchCalls = {
  findTitle: (barcode, signal) => findTitleByBarcode(barcode, signal),
  loadCover: (titleId, signal) => loadStandardCover(titleId, signal),
  putCover: (titleId, photo) => putCover(titleId, photo),
  prepare: (file) => preparePhotoInBrowser(file, coverPhoto),
};

/** What the lookup of a photo's title gave: the title, or why the photo failed. */
type TitleSearch =
  { title: TitleOfCopy } | { title: undefined; reason: FailureReason };

/** A photo that the page has started and not finished. */
interface PhotoInHand {
  search: Promise<TitleSearch>;
  /** Settles when the photo has its result. */
  finished: Promise<void>;
}

const maxBarcodeLength = 32;

/** The barcode of a photo: its file name without the extension and the white space around it (rule 4). */
export function photoBarcode(fileName: string): string {
  const lastStop = fileName.lastIndexOf(".");
  return (lastStop === -1 ? fileName : fileName.slice(0, lastStop)).trim();
}

/** Orders file names as the file dialog of Windows does, so that 9.jpg comes before 10.jpg. */
const fileNameOrder = new Intl.Collator("en", { numeric: true });

export type Batch = ReturnType<typeof createBatch>;

/**
 * A batch of the photos `files`. It calls `show` with its state at once and
 * after each change. Nothing is sent until `upload`. The page closes a batch
 * when staff leave the page or choose other photos.
 */
export function createBatch(
  files: File[],
  calls: BatchCalls,
  show: (state: BatchState) => void,
) {
  const closing = new AbortController();
  // The covers that "Use new photo" stored since the photo in hand of the
  // same title began to read that title's cover, by the title's number.
  const chosenCovers = new Map<string, Blob>();
  let state: BatchState = {
    photos: files
      .toSorted((a, b) => fileNameOrder.compare(a.name, b.name))
      .map((file, key) => ({ key, file, result: { kind: "not-handled" } })),
    run: "not-started",
    inView: undefined,
  };
  show(state);

  // The state can change during every `await`, so it is read again after each.
  const isClosed = () => closing.signal.aborted;
  const runState = () => state.run;

  function change(next: Partial<BatchState>) {
    if (!isClosed()) {
      state = { ...state, ...next };
      show(state);
    }
  }

  /** Gives each photo the result that `next` returns; a photo whose result stays the same stays the same object. */
  function changeResults(next: (photo: BatchPhoto) => PhotoResult) {
    const photos = state.photos.map((photo) => {
      const result = next(photo);
      return result === photo.result ? photo : { ...photo, result };
    });
    change({ photos, inView: nextInView(photos, state.inView) });
  }

  function setResult(key: number, result: PhotoResult) {
    changeResults((photo) => (photo.key === key ? result : photo.result));
  }

  /** Handles the photos, at most `photosAtOnce` at the same time, and starts them in their order (rule 5). */
  async function run(photos: BatchPhoto[]) {
    change({ run: "running" });
    const notStarted = [...photos];
    const inHand = new Set<PhotoInHand>();

    async function handleOneAfterAnother() {
      while (runState() === "running" && !isClosed()) {
        const photo = notStarted.shift();
        if (photo === undefined) {
          return;
        }
        setResult(photo.key, { kind: "in-hand" });
        const search = findTitle(photo.file);
        const finished = finish(photo, search, [...inHand]);
        const started = { search, finished };
        inHand.add(started);
        await finished;
        inHand.delete(started);
      }
    }

    await Promise.all(
      Array.from({ length: photosAtOnce }, () => handleOneAfterAnother()),
    );
    change({ run: "ended" });
  }

  /** Finds the title of the copy that has the photo's barcode (step 3). */
  async function findTitle(file: File): Promise<TitleSearch> {
    const barcode = photoBarcode(file.name);
    if (barcode === "" || barcode.length > maxBarcodeLength) {
      return { title: undefined, reason: failureReasons.notABarcode };
    }

    const found = await calls.findTitle(barcode, closing.signal);
    if (found.ok) {
      return { title: found.data };
    }
    const { failure } = found;
    return {
      title: undefined,
      reason:
        failure.kind === "problem" &&
        failure.status === 404 &&
        failure.code === "titles.barcode_not_found"
          ? failureReasons.noCopy
          : failureReasons.tryAgain,
    };
  }

  /**
   * Handles a photo from the lookup of its title to its result (step 3).
   * `earlier` holds the photos that were in hand when this one was started.
   */
  async function finish(
    { key, file }: BatchPhoto,
    search: Promise<TitleSearch>,
    earlier: PhotoInHand[],
  ) {
    const found = await search;
    if (found.title === undefined) {
      setResult(key, failed(found.reason));
      return;
    }
    // Two photos of one title are never handled at the same time (rule 9). An
    // earlier photo may still look for its title, so this one waits for that
    // answer too.
    for (const other of earlier) {
      const { title } = await other.search;
      if (title?.id === found.title.id) {
        await other.finished;
      }
    }
    setResult(key, await handleCover(file, found.title));
  }

  /** Stores the photo as the cover of its title by itself only when the title has no cover (rule 6). */
  async function handleCover(
    file: File,
    title: TitleOfCopy,
  ): Promise<PhotoResult> {
    chosenCovers.delete(title.id);
    const cover = await calls.loadCover(title.id, closing.signal);
    if (cover.kind === "unavailable") {
      return failed(failureReasons.tryAgain);
    }

    const preparation = await calls.prepare(file);
    if (!preparation.ok) {
      return failed(preparationReason(preparation.message));
    }
    const prepared = preparation.photo;

    // Staff may have stored another photo of the batch for this title since
    // its cover was read.
    const current =
      chosenCovers.get(title.id) ??
      (cover.kind === "photo" ? cover.image : undefined);
    if (current !== undefined) {
      return { kind: "waiting", title, current, prepared, save: "idle" };
    }
    // Staff left the page: a photo that is not yet sent is not sent (step 9).
    if (isClosed()) {
      return { kind: "not-handled" };
    }
    const stored = await calls.putCover(title.id, prepared);
    return stored.ok ? { kind: "uploaded" } : failed(failureReasons.tryAgain);
  }

  function waitingChoice(key: number): WaitingChoice | undefined {
    const result = state.photos.find((photo) => photo.key === key)?.result;
    return result?.kind === "waiting" ? result : undefined;
  }

  /** Whether a new photo is being stored. The card ignores every press meanwhile (step 6). */
  function isSaving(): boolean {
    return waitingPhotos(state.photos).some(
      ({ choice }) => choice.save === "saving",
    );
  }

  /** Shows the waiting photo that is `step` places after the one in view, and wraps around at both ends (step 6). */
  function moveView(step: 1 | -1) {
    if (isSaving()) {
      return;
    }
    const waiting = waitingPhotos(state.photos);
    const index = waiting.findIndex(({ key }) => key === state.inView);
    // `at` reads the place -1 as the last one.
    change({ inView: waiting.at((index + step) % waiting.length)?.key });
  }

  /** "Use new photo" (step 6). */
  async function saveNewPhoto(key: number) {
    const choice = waitingChoice(key);
    if (choice === undefined || isSaving()) {
      return;
    }
    setResult(key, { ...choice, save: "saving" });
    const { title, prepared } = choice;
    const stored = await calls.putCover(title.id, prepared);

    if (!stored.ok) {
      changeResults(({ key: other, result }) =>
        other === key && result.kind === "waiting"
          ? { ...result, save: "failed" }
          : result,
      );
      return;
    }
    // The new photo is now the current cover of every other photo of the
    // same title that waits.
    chosenCovers.set(title.id, prepared.standard);
    changeResults(({ key: other, result }) => {
      if (other === key) {
        return { kind: "uploaded" };
      }
      return result.kind === "waiting" && result.title.id === title.id
        ? { ...result, current: prepared.standard }
        : result;
    });
  }

  return {
    /** "Upload" and "Upload the rest": handles every photo that is not handled yet (steps 3 and 4). */
    upload: () => {
      if (!isRunning(state)) {
        void run(
          state.photos.filter(({ result }) => result.kind === "not-handled"),
        );
      }
    },
    /** "Stop": starts no further photo, and ends the run after the photos in hand (step 4). */
    stop: () => {
      if (state.run === "running") {
        change({ run: "stopping" });
      }
    },
    /** "Try the failed photos again": the photos count as not handled until the run starts them (step 7). */
    tryFailedAgain: () => {
      if (!isRunning(state)) {
        const again = state.photos.filter(canTryAgain);
        changeResults((photo) =>
          canTryAgain(photo) ? { kind: "not-handled" } : photo.result,
        );
        void run(again);
      }
    },
    /** The arrow "Previous title" (step 6). */
    showPrevious: () => {
      moveView(-1);
    },
    /** The arrow "Next title" (step 6). */
    showNext: () => {
      moveView(1);
    },
    /** "Keep current cover" (step 6). */
    keepCurrentCover: (key: number) => {
      if (!isSaving()) {
        changeResults((photo) =>
          photo.key === key ? keptWhenWaiting(photo.result) : photo.result,
        );
      }
    },
    /** "Keep all current covers": answers every photo that waits now (step 6). */
    keepAllCurrentCovers: () => {
      if (!isSaving()) {
        changeResults((photo) => keptWhenWaiting(photo.result));
      }
    },
    /** "Use new photo" (step 6). */
    useNewPhoto: (key: number) => void saveNewPhoto(key),
    /** Ends the run and forgets the result (steps 2 and 9). */
    close: () => {
      closing.abort();
    },
  };
}

function failed(reason: FailureReason): PhotoResult {
  return { kind: "failed", reason };
}

/** The short reason for what `preparePhoto` says about a photo that it cannot prepare (step 7). */
function preparationReason(message: string): FailureReason {
  switch (message) {
    case unreadablePhotoMessage:
      return failureReasons.unreadable;
    case tooDetailedMessage:
      return failureReasons.tooDetailed;
    default:
      return failureReasons.noWebp;
  }
}

function keptWhenWaiting(result: PhotoResult): PhotoResult {
  return result.kind === "waiting" ? { kind: "kept" } : result;
}

/** The photos that wait for a choice, in the order of their file names (step 6). */
export function waitingPhotos(photos: BatchPhoto[]) {
  return photos.flatMap(({ key, file, result }) =>
    result.kind === "waiting" ? [{ key, file, choice: result }] : [],
  );
}

/**
 * The key of the photo that the card shows after a change of the results: the
 * one in view while it still waits, otherwise the next one that waits, and
 * the first one after the last (step 6).
 */
function nextInView(
  photos: BatchPhoto[],
  inView: number | undefined,
): number | undefined {
  const keys = waitingPhotos(photos).map(({ key }) => key);
  // The keys follow the order of the file names.
  return keys.find((key) => key >= (inView ?? 0)) ?? keys[0];
}

/** Whether "Try the failed photos again" runs the photo again (step 7). */
export function canTryAgain({ result }: BatchPhoto): boolean {
  return result.kind === "failed" && result.reason === failureReasons.tryAgain;
}

export function isRunning({ run }: BatchState): boolean {
  return run === "running" || run === "stopping";
}

/** How many photos of the batch have each result. Every photo has exactly one, so the counts add up to all photos (rule 7). */
export function countResults(
  photos: BatchPhoto[],
): Record<PhotoResult["kind"], number> {
  const counts = {
    "not-handled": 0,
    "in-hand": 0,
    uploaded: 0,
    failed: 0,
    waiting: 0,
    kept: 0,
  };
  for (const { result } of photos) {
    counts[result.kind] += 1;
  }
  return counts;
}

/** A share of all photos with one decimal place, such as "93.5%" (rule 7). */
export function percentage(count: number, total: number): string {
  // Rounding a whole number of tenths avoids the rounding errors of toFixed.
  return `${(Math.round((count * 1000) / total) / 10).toFixed(1)}%`;
}

/** "340 photos chosen" (step 2). */
export function chosenLine(count: number): string {
  return count === 1 ? "1 photo chosen" : `${formatCount(count)} photos chosen`;
}

/** "Uploading photo 12 of 340…", where 12 is the number of photos that the page has started (step 4). */
export function progressLine({ photos }: BatchState): string {
  const started = photos.length - countResults(photos)["not-handled"];
  return `Uploading photo ${formatCount(started)} of ${formatCount(photos.length)}…`;
}
