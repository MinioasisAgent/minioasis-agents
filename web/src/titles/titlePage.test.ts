import { expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import { isAddedCopy, isTitleRecord, type TitleRecord } from "./answers";
import {
  addCopyView,
  loadingTitlePage,
  nextTitlePage,
  reloadsCopies,
  titleLabels,
  titleRows,
} from "./titlePage";

/** The title's page, brief 013, part 2, steps 10 and 11. */

const record: TitleRecord = {
  id: "42",
  title: "光之書",
  materialType: { id: "BK", name: "Book" },
  isbn: "9789570812345",
  classMark: "851.486",
  author: "羅智成",
  publisher: null,
  subject: "",
  language: { id: "chi", name: "Chinese" },
  binding: "thread-bound",
  lastModified: "2026-12-10T14:05:31+08:00",
  checkoutCount: 7,
  lastCheckout: "2026-12-11",
  copies: [
    {
      id: "17",
      barcode: "B000123",
      shelfMark: null,
      source: null,
      price: null,
      status: ["checked_out"],
      checkoutCount: 7,
      lastCheckout: "2026-12-11",
    },
  ],
};

const notFound: Failure = {
  kind: "problem",
  status: 404,
  title: "Title not found",
  detail: "No title was found with identifier 42.",
  code: "titles.not_found",
};

test("shows the fields with names, and a dash where Koha holds no value", () => {
  expect(titleRows(record)).toEqual([
    { label: "Title", value: "光之書" },
    { label: "Material type", value: "Book" },
    { label: "ISBN", value: "9789570812345" },
    { label: "Class mark", value: "851.486" },
    { label: "Author", value: "羅智成" },
    { label: "Publisher", value: "—" },
    { label: "Subject", value: "—" },
    { label: "Language", value: "Chinese" },
    { label: "Binding", value: "Thread-bound" },
    { label: "Last modified", value: "2026-12-10 14:05" },
    { label: "Checkouts", value: "7" },
    { label: "Last checkout", value: "2026-12-11" },
  ]);
  expect(titleRows({ ...record, binding: "Leather" })[8]?.value).toBe(
    "Leather",
  );
  expect(
    titleRows({ ...record, lastModified: null, lastCheckout: null })
      .slice(9)
      .map((row) => row.value),
  ).toEqual(["—", "7", "Never"]);
  expect(titleRows(undefined).map((row) => row.label)).toEqual(titleLabels);
});

test("a title's answer holds the status and the checkouts of each copy (brief 027)", () => {
  expect(isTitleRecord(record)).toBe(true);
  expect(
    isTitleRecord({ ...record, lastModified: null, lastCheckout: null }),
  ).toBe(true);
  // A copy as the answer to addCopy sends it, without its status.
  const addedCopy = {
    id: "18",
    barcode: "B000124",
    shelfMark: null,
    source: null,
    price: null,
  };
  expect(isAddedCopy(addedCopy)).toBe(true);
  expect(isTitleRecord({ ...record, copies: [addedCopy] })).toBe(false);
  expect(isAddedCopy({ ...addedCopy, id: undefined })).toBe(false);
  expect(isTitleRecord({ ...record, checkoutCount: undefined })).toBe(false);
});

test("a title that Koha does not have shows Title not found; any other failure offers Try again (step 11)", () => {
  expect(
    nextTitlePage(loadingTitlePage, {
      kind: "load-ended",
      outcome: { ok: false, failure: notFound },
    }),
  ).toEqual({ kind: "not-found", failure: notFound });

  const failed = nextTitlePage(loadingTitlePage, {
    kind: "load-ended",
    outcome: { ok: false, failure: noAnswer },
  });
  expect(failed).toEqual({ kind: "failed", failure: noAnswer });
  expect(nextTitlePage(failed, { kind: "load-started" })).toEqual(
    loadingTitlePage,
  );
});

test("a reload after Add copy keeps the title on screen, and a failed reload keeps it too (step 10)", () => {
  const loaded = nextTitlePage(loadingTitlePage, {
    kind: "load-ended",
    outcome: { ok: true, data: record },
  });
  const reloading = nextTitlePage(loaded, { kind: "load-started" });
  expect(reloading).toEqual({
    kind: "loaded",
    title: record,
    reloading: true,
  });

  expect(
    nextTitlePage(reloading, {
      kind: "load-ended",
      outcome: { ok: false, failure: noAnswer },
    }),
  ).toEqual({
    kind: "loaded",
    title: record,
    reloading: false,
    reloadFailure: noAnswer,
  });
});

test("Add copy: a success and a server failure reload the list; a refusal keeps the form as typed (step 10)", () => {
  const added = addCopyView({ ok: true, data: record.copies[0] ?? never() });
  expect(added).toEqual({ kind: "added" });
  expect(reloadsCopies(added)).toBe(true);

  const inUse: Failure = {
    kind: "problem",
    status: 409,
    title: "Barcode already in use",
    code: "titles.barcode_in_use",
  };
  const refused = addCopyView({ ok: false, failure: inUse });
  expect(refused).toEqual({ kind: "refused", failure: inUse });
  expect(reloadsCopies(refused)).toBe(false);

  for (const failure of [
    noAnswer,
    { kind: "internal", status: 500 } satisfies Failure,
  ]) {
    const unknown = addCopyView({ ok: false, failure });
    expect(unknown).toEqual({ kind: "unknown", failure });
    expect(reloadsCopies(unknown)).toBe(true);
  }
});

function never(): never {
  throw new Error("Not reached.");
}
