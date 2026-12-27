import { expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import {
  tooDetailedMessage,
  type Preparation,
  type PreparedPhoto,
} from "@/photos/preparePhoto";
import type {
  AddedCopy,
  NewCopy,
  NewTitle,
  TitleCreated,
  TitleRecord,
} from "./answers";
import {
  afterSave,
  copyReason,
  copyStatuses,
  createTitleSaver,
  noAnswerReason,
  openTitleIfDone,
  readTitleAdded,
  saveTitle,
  titleAddedState,
  type SavedTitle,
  type TitleSaveCalls,
  type TitleSaveResult,
} from "./saveTitle";
import { emptyCopyRow, type CopyRow } from "./titleForm";

/**
 * Brief 013, part 2, steps 5, 6, and 9, as brief 019, part 2, steps 5 to 9,
 * change them.
 */

const title: NewTitle = {
  title: "光之書",
  materialTypeId: "BK",
  noIsbn: true,
  noAuthor: true,
  languageIds: ["chi"],
};
const photo: PreparedPhoto = {
  standard: new Blob(["standard"], { type: "image/webp" }),
  thumbnail: new Blob(["thumbnail"], { type: "image/webp" }),
};
const ready = (): Promise<Preparation> => Promise.resolve({ ok: true, photo });

const internal: Failure = { kind: "internal", status: 503, traceId: "t-1" };
const barcodeInUse = (barcode: string): Failure => ({
  kind: "problem",
  status: 409,
  title: "Barcode already in use",
  detail: `Another copy already has the barcode ${barcode}.`,
  code: "titles.barcode_in_use",
});
const invalidBarcode: Failure = {
  kind: "problem",
  status: 400,
  title: "Invalid barcode",
  detail: "The barcode must have from 1 to 32 characters.",
  code: "titles.invalid_barcode",
};
const invalidIsbn: Failure = {
  kind: "problem",
  status: 400,
  title: "Invalid ISBN",
  code: "titles.invalid_isbn",
};

const fail = (failure: Failure) => ({ ok: false as const, failure });

let nextKey = 0;
/** A row not yet sent, with its own key. */
function row(barcode: string, shelfMark = ""): CopyRow {
  nextKey += 1;
  return { ...emptyCopyRow(nextKey), barcode, shelfMark };
}

function titleHolding(...barcodes: string[]): Outcome<TitleRecord> {
  return {
    ok: true,
    data: {
      id: "42",
      title: "光之書",
      materialType: { id: "BK", name: "Book" },
      isbn: null,
      issn: null,
      classMark: null,
      author: null,
      publisher: null,
      series: null,
      subject: null,
      languages: [],
      tags: [],
      binding: null,
      dateAdded: null,
      lastModified: null,
      checkoutCount: 0,
      lastCheckout: null,
      copies: barcodes.map((barcode, index) => ({
        id: String(index + 1),
        barcode,
        shelfMark: null,
        source: null,
        price: null,
        status: ["available"],
        borrower: null,
        checkoutCount: 0,
        lastCheckout: null,
        dateAdded: null,
        lastModified: null,
      })),
    },
  };
}

/**
 * Calls that record every request in the order sent. Each copy's answer comes
 * from `copyAnswers` by its trimmed barcode; a barcode without an entry is
 * saved. `held` is the answer to the read of step 8.
 */
function recordingCalls({
  titleAnswer = { ok: true, data: { id: "42" } },
  copyAnswers = {},
  coverAnswer = { ok: true, data: undefined },
  held = titleHolding(),
}: {
  titleAnswer?: Outcome<TitleCreated>;
  copyAnswers?: Record<string, Failure>;
  coverAnswer?: Outcome<undefined>;
  held?: Outcome<TitleRecord>;
} = {}) {
  const sent: string[] = [];
  const calls: TitleSaveCalls = {
    addTitle: (request) => {
      sent.push(`title ${request.title}`);
      return Promise.resolve(titleAnswer);
    },
    addCopy: (titleId, copy: NewCopy): Promise<Outcome<AddedCopy>> => {
      sent.push(`copy ${titleId} ${copy.barcode}`);
      const failure = copyAnswers[copy.barcode.trim()];
      return Promise.resolve(
        failure === undefined
          ? {
              ok: true,
              data: {
                id: "1",
                barcode: copy.barcode,
                shelfMark: null,
                source: null,
                price: null,
              },
            }
          : fail(failure),
      );
    },
    putCover: (titleId, sentPhoto) => {
      sent.push(`cover ${titleId}`);
      expect(sentPhoto).toBe(photo);
      return Promise.resolve(coverAnswer);
    },
    getTitle: (titleId) => {
      sent.push(`read ${titleId}`);
      return Promise.resolve(held);
    },
  };
  return { calls, sent };
}

/** The status that a save gave each row, by barcode. */
function statusesOf(rows: CopyRow[], result: TitleSaveResult) {
  if (result.kind !== "title-saved") {
    throw new Error("The title was not saved.");
  }
  return Object.fromEntries(
    rows.map((entry) => [
      entry.barcode,
      result.copies.statuses.get(entry.key) ?? "not sent",
    ]),
  );
}

test("sends the title, then each copy one after another, then the photo, and reads nothing when every copy is saved (step 5)", async () => {
  const { calls, sent } = recordingCalls();
  const rows = [row("B1"), row("B2", "851.486")];

  const result = await saveTitle(calls, { title, rows, photo: ready() });

  expect(sent).toEqual([
    "title 光之書",
    "copy 42 B1",
    "copy 42 B2",
    "cover 42",
  ]);
  expect(statusesOf(rows, result)).toEqual({
    B1: { kind: "saved" },
    B2: { kind: "saved" },
  });
  expect(afterSave(rows, undefined, result)).toEqual({
    kind: "open-title",
    path: "/titles/42",
    state: { titleAdded: { photoNotSaved: false } },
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
                  data: {
                    id: "1",
                    barcode: "B1",
                    shelfMark: null,
                    source: null,
                    price: null,
                  },
                });
              };
            })
          : calls.addCopy(titleId, copy);
      },
    },
    { title, rows: [row("B1"), row("B2")] },
  );

  await Promise.resolve();
  await Promise.resolve();
  expect(sent).toEqual(["B1"]);
  release();
  await save;
  expect(sent).toEqual(["B1", "B2"]);
});

test("an empty row is ignored, so a title without copies and without a photo sends only the title", async () => {
  const { calls, sent } = recordingCalls();

  const result = await saveTitle(calls, { title, rows: [row("", " ")] });

  expect(sent).toEqual(["title 光之書"]);
  expect(result).toMatchObject({ photoNotSaved: false });
});

test("a refused copy does not stop the copies after it or the photo, and keeps its reason without a read (step 7)", async () => {
  const { calls, sent } = recordingCalls({
    copyAnswers: { B1: invalidBarcode },
  });
  const rows = [row(" B1 "), row("B2")];

  const result = await saveTitle(calls, { title, rows, photo: ready() });

  // The barcode is sent as typed; the backend trims it.
  expect(sent).toEqual([
    "title 光之書",
    "copy 42  B1 ",
    "copy 42 B2",
    "cover 42",
  ]);
  expect(statusesOf(rows, result)).toEqual({
    " B1 ": {
      kind: "refused",
      reason: "Invalid barcode. The barcode must have from 1 to 32 characters.",
    },
    B2: { kind: "saved" },
  });
  expect(result).toMatchObject({ copies: { checkFailed: false } });
});

test("after a copy without an answer or with a barcode in use, the title is read once, after the photo (step 8)", async () => {
  const { calls, sent } = recordingCalls({
    copyAnswers: {
      B1: noAnswer,
      B2: internal,
      B3: barcodeInUse("B3"),
      B4: noAnswer,
      B5: barcodeInUse("B5"),
    },
    // An earlier attempt saved B1 and B3, and B2's answer was lost.
    held: titleHolding("B1", "B2", "B3"),
  });
  const rows = [row("B1"), row(" B2 "), row("B3"), row("B4"), row("B5")];

  const result = await saveTitle(calls, { title, rows, photo: ready() });

  expect(sent).toEqual([
    "title 光之書",
    "copy 42 B1",
    "copy 42  B2 ",
    "copy 42 B3",
    "copy 42 B4",
    "copy 42 B5",
    "cover 42",
    "read 42",
  ]);
  expect(statusesOf(rows, result)).toEqual({
    B1: { kind: "saved" },
    " B2 ": { kind: "saved" },
    B3: { kind: "saved" },
    B4: { kind: "refused", reason: noAnswerReason },
    // Another title holds B5, so the row keeps Koha's reason.
    B5: {
      kind: "refused",
      reason:
        "Barcode already in use. Another copy already has the barcode B5.",
    },
  });
  expect(result).toMatchObject({ copies: { checkFailed: false } });
});

test("if the read fails, every row keeps the reason of its answer, and the panel says so (step 8)", async () => {
  const { calls, sent } = recordingCalls({
    copyAnswers: { B1: noAnswer, B2: barcodeInUse("B2"), B3: internal },
    held: fail(noAnswer),
  });
  const rows = [row("B1"), row("B2"), row("B3")];

  const result = await saveTitle(calls, { title, rows });

  expect(sent.filter((line) => line.startsWith("read"))).toEqual(["read 42"]);
  expect(statusesOf(rows, result)).toEqual({
    B1: {
      kind: "refused",
      reason: "No answer from Minioasis. Check the connection and try again.",
    },
    B2: {
      kind: "refused",
      reason:
        "Barcode already in use. Another copy already has the barcode B2.",
    },
    B3: { kind: "refused", reason: "Internal error. Trace identifier: t-1." },
  });
  expect(result).toMatchObject({ copies: { checkFailed: true } });
});

test("the reason is the title and the detail of the backend's answer", () => {
  expect(copyReason(barcodeInUse("MO-1"))).toBe(
    "Barcode already in use. Another copy already has the barcode MO-1.",
  );
  expect(
    copyReason({
      kind: "problem",
      status: 404,
      title: "Title not found",
      detail: "No title was found with identifier 42.",
    }),
  ).toBe("Title not found. No title was found with identifier 42.");
  expect(copyReason({ kind: "internal", status: 500 })).toBe("Internal error.");
});

test("the statuses of answers that need no read", () => {
  expect(
    copyStatuses(
      [
        { key: 1, barcode: "B1" },
        { key: 2, barcode: "B2", failure: invalidBarcode },
      ],
      undefined,
    ),
  ).toEqual({
    statuses: new Map([
      [1, { kind: "saved" }],
      [2, { kind: "refused", reason: copyReason(invalidBarcode) }],
    ]),
    checkFailed: false,
  });
});

test("a photo that is not saved is reported, and the title and copies stay saved (step 9)", async () => {
  const { calls } = recordingCalls({ coverAnswer: fail(internal) });
  const rows = [row("B1")];

  const result = await saveTitle(calls, { title, rows, photo: ready() });

  expect(result).toMatchObject({ photoNotSaved: true });
  expect(afterSave(rows, undefined, result)).toEqual({
    kind: "open-title",
    path: "/titles/42",
    state: { titleAdded: { photoNotSaved: true } },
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
    rows: [row("B1")],
    photo: preparation,
  });
  await new Promise((resolve) => setTimeout(resolve, 0));
  expect(sent).toEqual(["title 光之書", "copy 42 B1"]);

  finish({ ok: false, message: tooDetailedMessage });
  const result = await save;

  expect(sent).toEqual(["title 光之書", "copy 42 B1"]);
  expect(result).toMatchObject({ photoNotSaved: true });
});

test("a title that is not saved sends no copy and no photo (brief 013, step 9)", async () => {
  for (const failure of [invalidIsbn, internal, noAnswer]) {
    const { calls, sent } = recordingCalls({ titleAnswer: fail(failure) });

    const result = await saveTitle(calls, {
      title,
      rows: [row("B1")],
      photo: ready(),
    });

    expect(sent).toEqual(["title 光之書"]);
    expect(result).toEqual({ kind: "title-not-saved", failure });
  }
});

test("a title that is not saved shows its failure", () => {
  for (const failure of [internal, noAnswer, invalidIsbn]) {
    expect(
      afterSave([row("B1")], undefined, { kind: "title-not-saved", failure }),
    ).toEqual({ kind: "show-failure", failure });
  }
});

test("a press while the save runs sends nothing", async () => {
  const { calls, sent } = recordingCalls();
  const saver = createTitleSaver(calls);
  const request = { title, rows: [row("B1")] };

  const first = saver.save(request);
  expect(first).toBeDefined();
  expect(saver.save(request)).toBeUndefined();
  await first;

  expect(sent).toEqual(["title 光之書", "copy 42 B1"]);
});

test("after a title that was not saved, staff may save again (brief 013, step 9)", async () => {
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

  expect(await saver.save({ title, rows: [] })).toEqual({
    kind: "title-not-saved",
    failure: noAnswer,
  });
  expect(await saver.save({ title, rows: [] })).toMatchObject({
    kind: "title-saved",
    titleId: "43",
  });
  expect(sent).toEqual(["title 光之書", "title 光之書"]);
});

test("a partial save keeps the form open, and Save remaining copies sends only the rows not saved, never the title or the photo again (step 7)", async () => {
  const copyAnswers: Record<string, Failure> = { B2: barcodeInUse("B2") };
  const { calls, sent } = recordingCalls({ copyAnswers });
  const saver = createTitleSaver(calls);
  const b1 = row("B1");
  const b2 = row("B2");
  const b3 = row("B3");
  const empty = row("");

  const first = await saver.save({
    title,
    rows: [b1, b2, b3, empty],
    photo: ready(),
  });
  const shown = afterSave([b1, b2, b3, empty], undefined, first ?? never());
  if (shown.kind !== "show-rows") {
    throw new Error("The form did not stay open.");
  }
  expect(shown.rows.map((entry) => entry.status.kind)).toEqual([
    "saved",
    "refused",
    "saved",
    "not-sent",
  ]);
  expect(shown.focusKey).toBe(b2.key);
  expect(shown.saved).toEqual({
    titleId: "42",
    photoNotSaved: false,
    checkFailed: false,
  });

  // Staff change the refused barcode and add a copy, then save again.
  sent.length = 0;
  const changed: CopyRow[] = [
    ...shown.rows.slice(0, 1),
    { ...b2, barcode: "B2a" },
    ...shown.rows.slice(2),
    row("B4"),
  ];
  const second = await saver.save({ title, rows: changed, photo: ready() });

  expect(sent).toEqual(["copy 42 B2a", "copy 42 B4"]);
  expect(afterSave(changed, shown.saved, second ?? never())).toEqual({
    kind: "open-title",
    path: "/titles/42",
    state: { titleAdded: { photoNotSaved: false } },
  });
});

test("a photo that was not saved in the first save is still reported after a later save (step 9)", () => {
  const before: SavedTitle = {
    titleId: "42",
    photoNotSaved: true,
    checkFailed: true,
  };
  const b1 = row("B1");

  expect(
    afterSave([b1], before, {
      kind: "title-saved",
      titleId: "42",
      copies: {
        statuses: new Map([[b1.key, { kind: "saved" }]]),
        checkFailed: false,
      },
      photoNotSaved: false,
    }),
  ).toEqual({
    kind: "open-title",
    path: "/titles/42",
    state: { titleAdded: { photoNotSaved: true } },
  });
});

test("once staff remove every row that is not saved, the title's page opens (step 7)", () => {
  const saved: SavedTitle = {
    titleId: "42",
    photoNotSaved: false,
    checkFailed: false,
  };
  const savedRow: CopyRow = { ...row("B1"), status: { kind: "saved" } };

  expect(openTitleIfDone([savedRow, row("")], saved)).toEqual({
    kind: "open-title",
    path: "/titles/42",
    state: { titleAdded: { photoNotSaved: false } },
  });
  expect(openTitleIfDone([savedRow, row("B2")], saved)).toBeUndefined();
});

test("the title's page reads the panel of an add from the navigation state, and nothing else", () => {
  expect(readTitleAdded(structuredClone(titleAddedState(true)))).toEqual({
    photoNotSaved: true,
  });
  expect(readTitleAdded(titleAddedState(false))).toEqual({
    photoNotSaved: false,
  });
  expect(readTitleAdded(null)).toBeUndefined();
  expect(readTitleAdded({ titleAdded: {} })).toBeUndefined();
  expect(readTitleAdded({ patronAdded: {} })).toBeUndefined();
});

function never(): never {
  throw new Error("Not reached.");
}

test("each copy is sent with the price typed in its row, and without a price when its Price is empty (brief 031, part 2, step 1)", async () => {
  const bodies: NewCopy[] = [];
  const { calls } = recordingCalls();
  const recording: TitleSaveCalls = {
    ...calls,
    addCopy: (titleId, copy) => {
      bodies.push(copy);
      return calls.addCopy(titleId, copy);
    },
  };

  await saveTitle(recording, {
    title,
    rows: [{ ...row("B1"), price: " 45.90 " }, row("B2")],
  });

  expect(bodies).toEqual([{ barcode: "B1", price: 45.9 }, { barcode: "B2" }]);
});
