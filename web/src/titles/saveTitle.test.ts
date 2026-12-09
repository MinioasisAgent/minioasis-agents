import { expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { PreparedPhoto } from "@/covers/coverApi";
import { tooDetailedMessage, type Preparation } from "@/covers/preparePhoto";
import type { Copy, NewCopy, NewTitle, TitleCreated } from "./answers";
import {
  createTitleSaver,
  followTitleSave,
  readTitleAdded,
  saveTitle,
  titleAddedState,
  type TitleSaveCalls,
} from "./saveTitle";

/** Brief 013, part 2, steps 5 to 9. */

const title: NewTitle = { title: "光之書", materialTypeId: "BK" };
const photo: PreparedPhoto = {
  standard: new Blob(["standard"], { type: "image/webp" }),
  thumbnail: new Blob(["thumbnail"], { type: "image/webp" }),
};
const ready = (): Promise<Preparation> => Promise.resolve({ ok: true, photo });

const internal: Failure = { kind: "internal", status: 503, traceId: "t-1" };
const barcodeInUse: Failure = {
  kind: "problem",
  status: 409,
  title: "Barcode already in use",
  detail: "Another copy already has the barcode B2.",
  code: "titles.barcode_in_use",
};
const invalidIsbn: Failure = {
  kind: "problem",
  status: 400,
  title: "Invalid ISBN",
  code: "titles.invalid_isbn",
};

const fail = (failure: Failure) => ({ ok: false as const, failure });

/**
 * Calls that record every request in the order sent. Each copy's answer comes
 * from `copyAnswers` by its barcode; a barcode without an entry is saved.
 */
function recordingCalls({
  titleAnswer = { ok: true, data: { id: "42" } },
  copyAnswers = {},
  coverAnswer = { ok: true, data: undefined },
}: {
  titleAnswer?: Outcome<TitleCreated>;
  copyAnswers?: Record<string, Failure>;
  coverAnswer?: Outcome<undefined>;
} = {}) {
  const sent: string[] = [];
  const calls: TitleSaveCalls = {
    addTitle: (request) => {
      sent.push(`title ${request.title}`);
      return Promise.resolve(titleAnswer);
    },
    addCopy: (titleId, copy: NewCopy): Promise<Outcome<Copy>> => {
      sent.push(`copy ${titleId} ${copy.barcode}`);
      const failure = copyAnswers[copy.barcode.trim()];
      return Promise.resolve(
        failure === undefined
          ? {
              ok: true,
              data: { id: "1", barcode: copy.barcode, shelfMark: null },
            }
          : fail(failure),
      );
    },
    putCover: (titleId, sentPhoto) => {
      sent.push(`cover ${titleId}`);
      expect(sentPhoto).toBe(photo);
      return Promise.resolve(coverAnswer);
    },
  };
  return { calls, sent };
}

test("sends the title, then each copy one after another, then the photo (step 6)", async () => {
  const { calls, sent } = recordingCalls();

  const result = await saveTitle(calls, {
    title,
    copies: [{ barcode: "B1" }, { barcode: "B2", shelfMark: "851.486" }],
    photo: ready(),
  });

  expect(sent).toEqual([
    "title 光之書",
    "copy 42 B1",
    "copy 42 B2",
    "cover 42",
  ]);
  expect(result).toEqual({
    kind: "title-saved",
    titleId: "42",
    copiesNotSaved: [],
    photoNotSaved: false,
  });
  expect(
    titleAddedState(result.kind === "title-saved" ? result : never()),
  ).toEqual({
    titleAdded: { kind: "all-saved" },
  });
});

test("each copy waits for the answer to the copy before it", async () => {
  const sent: string[] = [];
  let release: () => void = () => undefined;
  const { calls } = recordingCalls();
  const save = saveTitle(
    {
      ...calls,
      addCopy: (titleId, copy) => {
        sent.push(copy.barcode);
        return copy.barcode === "B1"
          ? new Promise((resolve) => {
              release = () => {
                resolve({
                  ok: true,
                  data: { id: "1", barcode: "B1", shelfMark: null },
                });
              };
            })
          : calls.addCopy(titleId, copy);
      },
    },
    { title, copies: [{ barcode: "B1" }, { barcode: "B2" }] },
  );

  await Promise.resolve();
  await Promise.resolve();
  expect(sent).toEqual(["B1"]);
  release();
  await save;
  expect(sent).toEqual(["B1", "B2"]);
});

test("a title without copies and without a photo sends only the title", async () => {
  const { calls, sent } = recordingCalls();

  const result = await saveTitle(calls, { title, copies: [] });

  expect(sent).toEqual(["title 光之書"]);
  expect(result).toMatchObject({ copiesNotSaved: [], photoNotSaved: false });
});

test("a copy that fails does not stop the copies after it or the photo (steps 6 and 8)", async () => {
  const { calls, sent } = recordingCalls({
    copyAnswers: { B1: barcodeInUse, B2: noAnswer },
  });

  const result = await saveTitle(calls, {
    title,
    copies: [{ barcode: " B1 " }, { barcode: "B2" }, { barcode: "B3" }],
    photo: ready(),
  });

  // The barcode is sent as typed; the backend trims it.
  expect(sent).toEqual([
    "title 光之書",
    "copy 42  B1 ",
    "copy 42 B2",
    "copy 42 B3",
    "cover 42",
  ]);
  expect(result).toEqual({
    kind: "title-saved",
    titleId: "42",
    copiesNotSaved: [
      { barcode: "B1", reason: "Barcode already in use" },
      { barcode: "B2", reason: "No answer from Minioasis" },
    ],
    photoNotSaved: false,
  });
});

test("a photo that is not saved is reported, and the title and copies stay saved (step 8)", async () => {
  const { calls } = recordingCalls({ coverAnswer: fail(internal) });

  const result = await saveTitle(calls, {
    title,
    copies: [{ barcode: "B1" }],
    photo: ready(),
  });

  expect(result).toEqual({
    kind: "title-saved",
    titleId: "42",
    copiesNotSaved: [],
    photoNotSaved: true,
  });
});

test("a photo still being prepared is awaited after the copies, and one that cannot be prepared counts as not saved", async () => {
  const { calls, sent } = recordingCalls();
  let finish: (preparation: Preparation) => void = () => undefined;
  const preparation = new Promise<Preparation>((resolve) => {
    finish = resolve;
  });

  const save = saveTitle(calls, {
    title,
    copies: [{ barcode: "B1" }],
    photo: preparation,
  });
  await new Promise((resolve) => setTimeout(resolve, 0));
  expect(sent).toEqual(["title 光之書", "copy 42 B1"]);

  finish({ ok: false, message: tooDetailedMessage });
  const result = await save;

  expect(sent).toEqual(["title 光之書", "copy 42 B1"]);
  expect(result).toMatchObject({ photoNotSaved: true });
});

test("a title that is not saved sends no copy and no photo (step 9)", async () => {
  for (const failure of [invalidIsbn, internal, noAnswer]) {
    const { calls, sent } = recordingCalls({ titleAnswer: fail(failure) });

    const result = await saveTitle(calls, {
      title,
      copies: [{ barcode: "B1" }],
      photo: ready(),
    });

    expect(sent).toEqual(["title 光之書"]);
    expect(result).toEqual({ kind: "title-not-saved", failure });
  }
});

test("a press while the save runs sends nothing, and once the title is saved it is never sent again (step 8)", async () => {
  const { calls, sent } = recordingCalls({
    copyAnswers: { B1: barcodeInUse },
  });
  const saver = createTitleSaver(calls);
  const request = { title, copies: [{ barcode: "B1" }] };

  const first = saver.save(request);
  expect(first).toBeDefined();
  expect(saver.save(request)).toBeUndefined();
  await first;
  // A copy failed, but the title was saved: a further press sends nothing.
  expect(saver.save(request)).toBeUndefined();

  expect(sent.filter((line) => line.startsWith("title"))).toHaveLength(1);
});

test("after a title that was not saved, staff may save again (step 9)", async () => {
  let answers: Outcome<TitleCreated>[] = [
    fail(noAnswer),
    { ok: true, data: { id: "43" } },
  ];
  const { calls, sent } = recordingCalls();
  const saver = createTitleSaver({
    ...calls,
    addTitle: (request) => {
      sent.push(`title ${request.title}`);
      const [answer, ...rest] = answers;
      answers = rest;
      return Promise.resolve(answer ?? never());
    },
  });

  expect(await saver.save({ title, copies: [] })).toEqual({
    kind: "title-not-saved",
    failure: noAnswer,
  });
  expect(await saver.save({ title, copies: [] })).toMatchObject({
    kind: "title-saved",
    titleId: "43",
  });
  expect(sent).toEqual(["title 光之書", "title 光之書"]);
});

test("the title's page reads the panel of a partial save from the navigation state, and nothing else", () => {
  const state = titleAddedState({
    copiesNotSaved: [{ barcode: "B1", reason: "Barcode already in use" }],
    photoNotSaved: true,
  });

  expect(readTitleAdded(structuredClone(state))).toEqual({
    kind: "partly-saved",
    copiesNotSaved: [{ barcode: "B1", reason: "Barcode already in use" }],
    photoNotSaved: true,
  });
  expect(
    readTitleAdded(
      titleAddedState({ copiesNotSaved: [], photoNotSaved: true }),
    ),
  ).toMatchObject({ kind: "partly-saved", photoNotSaved: true });
  expect(readTitleAdded(null)).toBeUndefined();
  expect(
    readTitleAdded({ titleAdded: { kind: "partly-saved" } }),
  ).toBeUndefined();
  expect(readTitleAdded({ memberAdded: {} })).toBeUndefined();
});

function never(): never {
  throw new Error("Not reached.");
}

/** What the form did after an answer, in order. */
function followed(result: Parameters<typeof followTitleSave>[0]) {
  const done: string[] = [];
  followTitleSave(result, {
    openTitle: (path, state) => {
      done.push(`open ${path} ${JSON.stringify(state)}`);
    },
    showFailure: (failure) => {
      done.push(`show ${failure.kind}`);
    },
    reloadRecentTitles: () => {
      done.push("reload recent titles");
    },
  });
  return done;
}

test("after a server failure or no usable answer to the title, the form shows it and reloads Recently added titles (step 9)", () => {
  for (const failure of [
    { kind: "internal", status: 500 },
    { kind: "internal", status: 502, traceId: "t-2" },
    internal,
    noAnswer,
  ] satisfies Failure[]) {
    expect(followed({ kind: "title-not-saved", failure })).toEqual([
      `show ${failure.kind}`,
      "reload recent titles",
    ]);
  }
});

test("after a refused title, the form shows the refusal and leaves Recently added titles as they are (step 9)", () => {
  expect(followed({ kind: "title-not-saved", failure: invalidIsbn })).toEqual([
    "show problem",
  ]);
});

test("after the title is saved, the form opens the title's page with its panel (steps 7 and 8)", () => {
  expect(
    followed({
      kind: "title-saved",
      titleId: "42",
      copiesNotSaved: [],
      photoNotSaved: false,
    }),
  ).toEqual([`open /titles/42 {"titleAdded":{"kind":"all-saved"}}`]);
});
