import { expect, test, vi } from "vitest";
import { createApiClient } from "@/api/client";
import { createSignInRecovery } from "@/api/signInRecovery";
import {
  noWebpMessage,
  tooDetailedMessage,
  unreadablePhotoMessage,
  type Preparation,
} from "@/photos/preparePhoto";
import { fakeStorage } from "@/test/fakeStorage";
import { findTitleByBarcode } from "@/titles/titleApi";
import {
  countResults,
  createBatch,
  isRunning,
  percentage,
  photoBarcode,
  progressLine,
  waitingPhotos,
  type BatchState,
} from "./batchCovers";
import { loadStandardCover, putCover } from "./coverApi";

/** Brief 059, part 2, and rules 4 to 9. */

const origin = "http://minioasis.test";
class PageRequest extends Request {
  constructor(input: RequestInfo | URL, init?: RequestInit) {
    super(typeof input === "string" ? new URL(input, origin) : input, init);
  }
}

const problem = (status: number, code: string) =>
  new Response(JSON.stringify({ status, title: "Title", code }), {
    status,
    headers: { "Content-Type": "application/problem+json" },
  });

const tryAgainReason = "Minioasis could not handle this photo. Try again.";

/**
 * A batch over the real API calls and a stand-in for the backend. `titles`
 * maps each barcode to its title's number, and `covers` maps a title's number
 * to its stored standard image. `answers` replaces the answer of one request,
 * named as in `requests`, such as "find 30001", "read 12", or "store 12"; it
 * may return undefined to leave the answer as it is. The browser's
 * preparation makes a standard image whose text is the file's own text, or
 * fails with the message in `unprepared`.
 */
function setUp({
  files,
  titles = {},
  covers = {},
  unprepared = {},
}: {
  files: string[];
  titles?: Record<string, string>;
  covers?: Record<string, string>;
  unprepared?: Record<string, string>;
}) {
  const requests: string[] = [];
  const stored = new Map(Object.entries(covers));
  const answers = new Map<
    string,
    () => Response | undefined | Promise<Response | undefined>
  >();
  const reload = vi.fn();
  const storage = fakeStorage();

  async function backend(request: Request): Promise<Response> {
    // As in the browser, a request that is already aborted is not sent.
    request.signal.throwIfAborted();
    const path = new URL(request.url).pathname;
    const titleId = /^\/api\/v1\/titles\/(\d+)\/cover/.exec(path)?.[1] ?? "";
    let name: string;
    let answer: () => Response | Promise<Response>;
    if (path === "/api/v1/titles/find-by-barcode") {
      const { barcode } = (await request.json()) as { barcode: string };
      name = `find ${barcode}`;
      const id = titles[barcode];
      answer = () =>
        id === undefined
          ? problem(404, "titles.barcode_not_found")
          : Response.json({ id, title: `Name ${id}` });
    } else if (request.method === "GET") {
      name = `read ${titleId}`;
      const cover = stored.get(titleId);
      answer = () =>
        cover === undefined
          ? problem(404, "covers.not_found")
          : new Response(cover, { headers: { "Content-Type": "image/webp" } });
    } else {
      name = `store ${titleId}`;
      const form = await request.formData();
      answer = async () => {
        stored.set(titleId, await (form.get("standard") as Blob).text());
        return new Response(null, { status: 204 });
      };
    }
    requests.push(name);
    return (await answers.get(name)?.()) ?? (await answer());
  }

  const client = createApiClient({
    recovery: createSignInRecovery({ storage: () => storage, reload }),
    Request: PageRequest,
    fetch: backend,
  });
  const states: BatchState[] = [];
  const batch = createBatch(
    files.map((name) => new File([`photo ${name}`], name)),
    {
      findTitle: (barcode, signal) =>
        findTitleByBarcode(barcode, signal, client),
      loadCover: (id, signal) => loadStandardCover(id, signal, client),
      putCover: (id, photo) => putCover(id, photo, client),
      prepare: (file): Promise<Preparation> => {
        const message = unprepared[file.name];
        return Promise.resolve(
          message === undefined
            ? { ok: true, photo: { standard: file, thumbnail: file } }
            : { ok: false, message },
        );
      },
    },
    (state) => states.push(state),
  );

  const state = () => {
    const last = states.at(-1);
    if (last === undefined) {
      throw new Error("The batch has shown no state.");
    }
    return last;
  };
  return {
    batch,
    requests,
    stored,
    answers,
    reload,
    states,
    state,
    /** The result of the photo `name`: its kind, or its reason when it failed. */
    result: (name: string) => {
      const result = state().photos.find(
        ({ file }) => file.name === name,
      )?.result;
      return result?.kind === "failed" ? result.reason : result?.kind;
    },
    /** The name of the photo that the card shows. */
    inView: () => {
      const { photos, inView } = state();
      return photos.find(({ key }) => key === inView)?.file.name;
    },
    keyOf: (name: string) =>
      state().photos.find(({ file }) => file.name === name)?.key ?? -1,
    ended: () =>
      vi.waitFor(() => {
        expect(state().run).toBe("ended");
      }),
  };
}

/** An answer that waits until the test calls `release`. */
function heldAnswer() {
  let release: () => void = () => undefined;
  const released = new Promise<void>((resolve) => {
    release = resolve;
  });
  return {
    answer: () => released.then(() => undefined),
    release: () => {
      release();
    },
  };
}

/** Waits long enough for every request that the batch can send now. */
const allSent = () => new Promise((resolve) => setTimeout(resolve, 20));

/** The barcodes that the batch looked up, in the order of the requests. */
const lookedUp = (requests: string[]) =>
  requests
    .filter((name) => name.startsWith("find "))
    .map((name) => name.slice("find ".length));

test.each([
  ["30001.jpg", "30001"],
  ["MO.30001.jpg", "MO.30001"],
  ["30001", "30001"],
  [" 30001 .jpg", "30001"],
  [".jpg", ""],
])("the barcode of the file %j is %j (rule 4)", (fileName, barcode) => {
  expect(photoBarcode(fileName)).toBe(barcode);
});

test("a barcode that is empty or longer than 32 characters fails without a request, and one of 32 characters is sent (rule 4)", async () => {
  const longest = "1".repeat(32);
  const { batch, requests, result, ended } = setUp({
    files: [" .jpg", `${longest}.jpg`, `${longest}1.jpg`],
    titles: { [longest]: "12" },
  });

  batch.upload();
  await ended();

  expect(result(" .jpg")).toBe("The file name is not a barcode.");
  expect(result(`${longest}1.jpg`)).toBe("The file name is not a barcode.");
  expect(result(`${longest}.jpg`)).toBe("uploaded");
  expect(requests).toEqual([`find ${longest}`, "read 12", "store 12"]);
});

test("nothing is sent before Upload (step 2)", async () => {
  const { requests, state } = setUp({
    files: ["1.jpg"],
    titles: { "1": "12" },
  });

  await new Promise((resolve) => setTimeout(resolve));

  expect(requests).toEqual([]);
  expect(state().run).toBe("not-started");
});

test("the page handles at most four photos at the same time, starts them in the order of their file names, and goes on after a failed photo (rule 5, step 4)", async () => {
  const { batch, answers, requests, state, result, ended } = setUp({
    files: ["12.jpg", "11.jpg", "10.jpg", "9.jpg", "8.jpg", "7.jpg"],
    titles: { "7": "107", "8": "108", "10": "110", "11": "111", "12": "112" },
  });
  const first = heldAnswer();
  const failing = heldAnswer();
  const others = heldAnswer();
  answers.set("store 107", first.answer);
  answers.set("find 9", failing.answer);
  for (const title of ["108", "110", "111", "112"]) {
    answers.set(`store ${title}`, others.answer);
  }

  batch.upload();
  await allSent();
  expect(lookedUp(requests)).toEqual(["7", "8", "9", "10"]);
  expect(progressLine(state())).toBe("Uploading photo 4 of 6…");

  // The third photo fails while the other three are still in hand.
  failing.release();
  await allSent();
  expect(result("9.jpg")).toBe("No copy has this barcode.");
  expect(lookedUp(requests)).toEqual(["7", "8", "9", "10", "11"]);
  expect(progressLine(state())).toBe("Uploading photo 5 of 6…");

  first.release();
  await allSent();
  expect(lookedUp(requests)).toEqual(["7", "8", "9", "10", "11", "12"]);
  expect(progressLine(state())).toBe("Uploading photo 6 of 6…");

  others.release();
  await ended();
  expect(countResults(state().photos)).toMatchObject({
    uploaded: 5,
    failed: 1,
  });
});

test.each([
  ["1", "2"],
  ["2", "1"],
])(
  "two photos of one title are never handled at the same time, and the one with the earlier file name is stored, when the title of photo %s is found before that of photo %s (rule 9)",
  async (foundFirst, foundSecond) => {
    const { batch, answers, requests, stored, state, result, ended } = setUp({
      files: ["1.jpg", "2.jpg"],
      titles: { "1": "11", "2": "11" },
    });
    const finds = { "1": heldAnswer(), "2": heldAnswer() };
    answers.set("find 1", finds["1"].answer);
    answers.set("find 2", finds["2"].answer);
    const store = heldAnswer();
    answers.set("store 11", store.answer);
    const afterTheLookups = () =>
      requests.filter((name) => !name.startsWith("find "));

    batch.upload();
    finds[foundFirst as "1" | "2"].release();
    await allSent();
    // The later photo does not go on before the earlier one knows its title.
    expect(afterTheLookups()).toEqual(
      foundFirst === "1" ? ["read 11", "store 11"] : [],
    );

    finds[foundSecond as "1" | "2"].release();
    await allSent();
    expect(afterTheLookups()).toEqual(["read 11", "store 11"]);

    store.release();
    await ended();
    expect(afterTheLookups()).toEqual(["read 11", "store 11", "read 11"]);
    expect(stored.get("11")).toBe("photo 1.jpg");
    expect(result("1.jpg")).toBe("uploaded");
    const later = state().photos[1]?.result;
    expect(later?.kind === "waiting" && (await later.current.text())).toBe(
      "photo 1.jpg",
    );
  },
);

test("when the earlier photo of a title fails, the later one goes on and is stored (rule 9)", async () => {
  const { batch, answers, stored, result, ended } = setUp({
    files: ["1.jpg", "2.jpg"],
    titles: { "1": "11", "2": "11" },
    unprepared: { "1.jpg": unreadablePhotoMessage },
  });
  const held = heldAnswer();
  answers.set("find 1", held.answer);

  batch.upload();
  await allSent();
  held.release();
  await ended();

  expect(result("1.jpg")).toBe(
    "This file is not a photo that Minioasis can read.",
  );
  expect(result("2.jpg")).toBe("uploaded");
  expect(stored.get("11")).toBe("photo 2.jpg");
});

test("a photo is stored by itself only when its title has no cover; otherwise it waits with both photos, and only Use new photo stores it (rule 6)", async () => {
  const { batch, requests, stored, state, result, keyOf, ended } = setUp({
    files: ["1.jpg", "2.jpg"],
    titles: { "1": "11", "2": "12" },
    covers: { "12": "the old cover" },
  });

  batch.upload();
  await ended();

  expect(result("1.jpg")).toBe("uploaded");
  expect(requests).not.toContain("store 12");
  const waiting = state().photos[1]?.result;
  if (waiting?.kind !== "waiting") {
    throw new Error("The photo does not wait.");
  }
  expect(waiting.title).toEqual({ id: "12", title: "Name 12" });
  expect(await waiting.current.text()).toBe("the old cover");
  expect(await waiting.prepared.standard.text()).toBe("photo 2.jpg");

  batch.useNewPhoto(keyOf("2.jpg"));
  await vi.waitFor(() => {
    expect(result("2.jpg")).toBe("uploaded");
  });
  expect(stored.get("12")).toBe("photo 2.jpg");
});

test.each([
  ["find 1", 400, "invalid_request"],
  ["find 1", 404, "not_found"],
  ["find 1", 503, "internal_error"],
  ["read 11", 404, "not_found"],
  ["read 11", 500, "internal_error"],
  ["store 11", 404, "titles.not_found"],
  ["store 11", 503, "internal_error"],
])(
  "the answer of %s with %i %s fails the photo with the last reason, and stores nothing (rule 6)",
  async (request, status, code) => {
    const { batch, answers, stored, result, ended } = setUp({
      files: ["1.jpg"],
      titles: { "1": "11" },
    });
    answers.set(request, () => problem(status, code));

    batch.upload();
    await ended();

    expect(result("1.jpg")).toBe(tryAgainReason);
    expect(stored.size).toBe(0);
  },
);

test("no answer fails the photo with the last reason (step 7)", async () => {
  const { batch, answers, result, ended } = setUp({ files: ["1.jpg"] });
  answers.set("find 1", () => {
    throw new TypeError("Failed to fetch");
  });

  batch.upload();
  await ended();

  expect(result("1.jpg")).toBe(tryAgainReason);
});

test.each([
  [unreadablePhotoMessage, "This file is not a photo that Minioasis can read."],
  [tooDetailedMessage, "This photo is too detailed to store."],
  [
    noWebpMessage,
    "This browser cannot prepare photos. Use Chrome, Edge, or Firefox.",
  ],
])(
  "a photo that the browser cannot prepare is not stored: %s (step 7)",
  async (message, reason) => {
    const { batch, stored, result, ended } = setUp({
      files: ["1.jpg"],
      titles: { "1": "11" },
      unprepared: { "1.jpg": message },
    });

    batch.upload();
    await ended();

    expect(result("1.jpg")).toBe(reason);
    expect(stored.size).toBe(0);
  },
);

test("the counts always add up to all photos, and they follow what staff choose (rule 7, steps 5 and 6)", async () => {
  const { batch, states, state, result, keyOf, ended } = setUp({
    files: ["1.jpg", "2.jpg", "3.jpg", "4.jpg", "5.jpg", "6.jpg"],
    titles: { "1": "11", "3": "13", "4": "14", "5": "15", "6": "16" },
    covers: { "13": "old", "14": "old", "15": "old", "16": "old" },
  });

  batch.upload();
  await ended();
  const none = {
    "not-handled": 0,
    "in-hand": 0,
    uploaded: 0,
    failed: 0,
    waiting: 0,
    kept: 0,
  };
  expect(countResults(state().photos)).toEqual({
    ...none,
    uploaded: 1,
    failed: 1,
    waiting: 4,
  });

  batch.useNewPhoto(keyOf("3.jpg"));
  await vi.waitFor(() => {
    expect(result("3.jpg")).toBe("uploaded");
  });
  batch.keepCurrentCover(keyOf("4.jpg"));
  expect(countResults(state().photos)).toEqual({
    ...none,
    uploaded: 2,
    failed: 1,
    waiting: 2,
    kept: 1,
  });

  batch.keepAllCurrentCovers();
  expect(countResults(state().photos)).toEqual({
    ...none,
    uploaded: 2,
    failed: 1,
    kept: 3,
  });

  for (const { photos } of states) {
    const counts = Object.values(countResults(photos));
    expect(counts.reduce((sum, count) => sum + count, 0)).toBe(6);
  }
});

test.each([
  [318, 340, "93.5%"],
  [10, 340, "2.9%"],
  [0, 340, "0.0%"],
  [340, 340, "100.0%"],
  // Exactly 28.75 and 0.15, which toFixed would round down.
  [23, 80, "28.8%"],
  [3, 2000, "0.2%"],
])("%i of %i photos is %s (rule 7)", (count, total, text) => {
  expect(percentage(count, total)).toBe(text);
});

test("a 401 answer reloads the page (rule 8)", async () => {
  const { batch, answers, reload, ended } = setUp({ files: ["1.jpg"] });
  answers.set("find 1", () => new Response(null, { status: 401 }));

  batch.upload();
  await ended();

  expect(reload).toHaveBeenCalledTimes(1);
});

test("Stop finishes the photos in hand and starts no further photo, and Upload the rest continues with the others, four at a time (step 4)", async () => {
  const numbers = ["1", "2", "3", "4", "5", "6", "7", "8", "9"];
  const { batch, answers, requests, state, ended } = setUp({
    files: numbers.map((number) => `${number}.jpg`),
    titles: Object.fromEntries(numbers.map((number) => [number, `1${number}`])),
  });
  const firstRun = heldAnswer();
  const secondRun = heldAnswer();
  for (const number of numbers) {
    answers.set(
      `read 1${number}`,
      Number(number) <= 4 ? firstRun.answer : secondRun.answer,
    );
  }

  batch.upload();
  await allSent();
  batch.stop();
  expect(isRunning(state())).toBe(true);
  firstRun.release();
  await ended();

  expect(lookedUp(requests)).toEqual(["1", "2", "3", "4"]);
  expect(countResults(state().photos)).toMatchObject({
    uploaded: 4,
    "not-handled": 5,
  });

  batch.upload();
  await allSent();
  expect(lookedUp(requests)).toEqual(numbers.slice(0, 8));
  expect(progressLine(state())).toBe("Uploading photo 8 of 9…");
  secondRun.release();
  await ended();
  expect(lookedUp(requests)).toEqual(numbers);
  expect(countResults(state().photos).uploaded).toBe(9);
});

test("Try the failed photos again runs only the photos with the last reason, and the numbers follow (step 7)", async () => {
  const { batch, answers, requests, state, ended } = setUp({
    files: ["1.jpg", "2.jpg", "3.jpg"],
    titles: { "1": "11", "3": "13" },
  });
  answers.set("find 3", () => problem(503, "internal_error"));
  batch.upload();
  await ended();
  expect(countResults(state().photos).failed).toBe(2);

  answers.clear();
  requests.length = 0;
  batch.tryFailedAgain();
  expect(progressLine(state())).toBe("Uploading photo 3 of 3…");
  await ended();

  expect(requests).toEqual(["find 3", "read 13", "store 13"]);
  expect(countResults(state().photos)).toMatchObject({
    uploaded: 2,
    failed: 1,
  });
});

test("Try the failed photos again handles at most four photos at the same time (step 7)", async () => {
  const numbers = ["1", "2", "3", "4", "5"];
  const { batch, answers, requests, state, ended } = setUp({
    files: numbers.map((number) => `${number}.jpg`),
    titles: Object.fromEntries(numbers.map((number) => [number, `1${number}`])),
  });
  for (const number of numbers) {
    answers.set(`find ${number}`, () => problem(503, "internal_error"));
  }
  batch.upload();
  await ended();
  expect(countResults(state().photos).failed).toBe(5);

  const held = heldAnswer();
  for (const number of numbers) {
    answers.set(`find ${number}`, held.answer);
  }
  requests.length = 0;
  batch.tryFailedAgain();
  await allSent();
  expect(lookedUp(requests)).toEqual(["1", "2", "3", "4"]);
  expect(progressLine(state())).toBe("Uploading photo 4 of 5…");

  held.release();
  await ended();
  expect(countResults(state().photos).uploaded).toBe(5);
});

test("after Use new photo, the other photos of the title show it as the current cover, also the photo in hand (step 6)", async () => {
  const { batch, answers, requests, state, result, keyOf, ended } = setUp({
    files: ["1.jpg", "2.jpg", "3.jpg"],
    titles: { "1": "11", "2": "11", "3": "11" },
    covers: { "11": "old" },
  });
  // The third photo reads the old cover, and its answer arrives only after
  // the first photo has replaced that cover.
  const held = heldAnswer();
  let reads = 0;
  answers.set("read 11", async () => {
    reads += 1;
    if (reads < 3) {
      return undefined;
    }
    await held.answer();
    return new Response("old", { headers: { "Content-Type": "image/webp" } });
  });

  batch.upload();
  await vi.waitFor(() => {
    expect(reads).toBe(3);
  });
  expect(isRunning(state())).toBe(true);
  batch.useNewPhoto(keyOf("1.jpg"));
  await vi.waitFor(() => {
    expect(result("1.jpg")).toBe("uploaded");
  });
  held.release();
  await ended();

  for (const index of [1, 2]) {
    const waiting = state().photos[index]?.result;
    expect(waiting?.kind === "waiting" && (await waiting.current.text())).toBe(
      "photo 1.jpg",
    );
  }
  expect(requests.filter((name) => name === "store 11")).toHaveLength(1);
});

/** A batch whose photos 1.jpg, 2.jpg, and so on all wait, because each title already has a cover. */
async function setUpWaiting(count: number) {
  const numbers = Array.from({ length: count }, (_, index) => index + 1);
  const setup = setUp({
    files: numbers.map((number) => `${String(number)}.jpg`),
    titles: Object.fromEntries(
      numbers.map((number) => [number, String(10 + number)]),
    ),
    covers: Object.fromEntries(numbers.map((number) => [10 + number, "old"])),
  });
  setup.batch.upload();
  await setup.ended();
  return setup;
}

test("the arrows show the next and the previous waiting photo in the order of the file names, and wrap around at both ends (step 6)", async () => {
  const { batch, inView } = await setUpWaiting(3);
  expect(inView()).toBe("1.jpg");

  const next = [1, 2, 3].map(() => {
    batch.showNext();
    return inView();
  });
  expect(next).toEqual(["2.jpg", "3.jpg", "1.jpg"]);

  const previous = [1, 2, 3].map(() => {
    batch.showPrevious();
    return inView();
  });
  expect(previous).toEqual(["3.jpg", "2.jpg", "1.jpg"]);
});

test("after each answer, the card shows the next waiting photo, the first one after the last, and none when no photo waits (step 6)", async () => {
  const { batch, result, inView, keyOf } = await setUpWaiting(4);
  batch.showNext();

  batch.keepCurrentCover(keyOf("2.jpg"));
  expect(inView()).toBe("3.jpg");

  batch.useNewPhoto(keyOf("3.jpg"));
  await vi.waitFor(() => {
    expect(result("3.jpg")).toBe("uploaded");
  });
  expect(inView()).toBe("4.jpg");

  batch.keepCurrentCover(keyOf("4.jpg"));
  expect(inView()).toBe("1.jpg");

  batch.keepCurrentCover(keyOf("1.jpg"));
  expect(inView()).toBeUndefined();
});

test("a photo that starts to wait during the run takes its place in the order of the file names, and the photo in view stays in view (step 6)", async () => {
  const { batch, answers, state, inView, ended } = setUp({
    files: ["1.jpg", "2.jpg", "3.jpg"],
    titles: { "1": "11", "2": "12", "3": "13" },
    covers: { "11": "old", "12": "old", "13": "old" },
  });
  const waitingNames = () =>
    waitingPhotos(state().photos).map(({ file }) => file.name);
  const held = heldAnswer();
  answers.set("read 11", held.answer);
  batch.upload();
  await vi.waitFor(() => {
    expect(waitingNames()).toEqual(["2.jpg", "3.jpg"]);
  });
  expect(inView()).toBe("2.jpg");

  held.release();
  await ended();

  expect(waitingNames()).toEqual(["1.jpg", "2.jpg", "3.jpg"]);
  expect(inView()).toBe("2.jpg");
});

test("while the new photo is stored, every press on the card is ignored; a failure keeps the photo in view, and staff can press again (step 6)", async () => {
  const { batch, answers, requests, state, result, inView, keyOf } =
    await setUpWaiting(3);
  const save = () => {
    const waiting = state().photos[0]?.result;
    return waiting?.kind === "waiting" ? waiting.save : undefined;
  };
  const held = heldAnswer();
  answers.set("store 11", async () => {
    await held.answer();
    return problem(503, "internal_error");
  });

  batch.useNewPhoto(keyOf("1.jpg"));
  const saving = state();
  batch.useNewPhoto(keyOf("1.jpg"));
  batch.keepCurrentCover(keyOf("1.jpg"));
  batch.keepAllCurrentCovers();
  batch.showNext();
  batch.showPrevious();
  // An ignored press leaves the state as it is.
  expect(state()).toBe(saving);
  expect(save()).toBe("saving");
  held.release();
  await vi.waitFor(() => {
    expect(save()).toBe("failed");
  });
  expect(inView()).toBe("1.jpg");
  expect(requests.filter((name) => name === "store 11")).toHaveLength(1);

  answers.clear();
  batch.useNewPhoto(keyOf("1.jpg"));
  await vi.waitFor(() => {
    expect(result("1.jpg")).toBe("uploaded");
  });
});

test("closing the batch starts no further photo, stores nothing more, and shows nothing more (steps 2 and 9)", async () => {
  // The second photo waits for the first one, which has the same title.
  const { batch, answers, requests, states } = setUp({
    files: ["1.jpg", "2.jpg", "3.jpg", "4.jpg", "5.jpg"],
    titles: { "1": "11", "2": "11", "3": "13", "4": "14", "5": "15" },
  });
  const held = heldAnswer();
  for (const title of ["11", "13", "14"]) {
    answers.set(`read ${title}`, held.answer);
  }
  batch.upload();
  await allSent();
  const sent = [...requests];
  expect(sent.toSorted()).toEqual([
    "find 1",
    "find 2",
    "find 3",
    "find 4",
    "read 11",
    "read 13",
    "read 14",
  ]);

  const shown = states.length;
  batch.close();
  held.release();
  await allSent();

  expect(requests).toEqual(sent);
  expect(states).toHaveLength(shown);
});
