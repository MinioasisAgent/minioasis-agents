import { expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import { isAddedCopy, isTitleRecord, type TitleRecord } from "./answers";
import {
  addCopyView,
  loadingTitlePage,
  nextTitlePage,
  reloadsCopies,
  sourceCell,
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
  series: { id: "9", name: "Poets", inList: true },
  subject: "",
  languages: [
    { id: "chi", name: "Chinese" },
    { id: "eng", name: "English" },
  ],
  tags: [
    { id: "12", name: "Poetry", inList: true },
    { id: "classic", name: "classic", inList: false },
  ],
  binding: "thread-bound",
  dateAdded: "2026-12-01",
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
      dateAdded: null,
      lastModified: null,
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
    { label: "Series", value: "Poets" },
    { label: "Subject", value: "—" },
    { label: "Languages", value: "Chinese, English" },
    { label: "Tags", value: "Poetry, classic (not in the list)" },
    { label: "Binding", value: "Thread-bound" },
    { label: "Added", value: "2026-12-01" },
    { label: "Last modified", value: "2026-12-10 14:05" },
    { label: "Checkouts", value: "7" },
    { label: "Last checkout", value: "2026-12-11" },
  ]);
  expect(titleRows({ ...record, binding: "Leather" })[10]?.value).toBe(
    "Leather",
  );
  expect(
    titleRows({
      ...record,
      dateAdded: null,
      lastModified: null,
      lastCheckout: null,
    })
      .slice(11)
      .map((row) => row.value),
  ).toEqual(["—", "—", "7", "Never"]);
  expect(titleRows(undefined).map((row) => row.label)).toEqual(titleLabels);
});

test("a value that is not in its list is marked, and no series, no tags, and no languages are dashes (brief 032, part 2, steps 6 and 7)", () => {
  const values = (title: TitleRecord) =>
    Object.fromEntries(titleRows(title).map((row) => [row.label, row.value]));
  expect(
    values({
      ...record,
      publisher: { id: "Old Press", name: "Old Press", inList: false },
      series: null,
      tags: [],
      languages: [],
    }),
  ).toMatchObject({
    Publisher: "Old Press (not in the list)",
    Series: "—",
    Tags: "—",
    Languages: "—",
  });
  expect(sourceCell({ id: "Gift", name: "Gift", inList: false })).toBe(
    "Gift (not in the list)",
  );
  expect(sourceCell({ id: "4", name: "Donation", inList: true })).toBe(
    "Donation",
  );
  expect(sourceCell(null)).toBe("—");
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
  // Brief 032: a list's value is a ListValue, and the languages a list.
  expect(isTitleRecord({ ...record, publisher: "Linking" })).toBe(false);
  expect(isTitleRecord({ ...record, languages: null })).toBe(false);
  expect(
    isAddedCopy({
      ...addedCopy,
      source: { id: "4", name: "Donation", inList: true },
    }),
  ).toBe(true);
  expect(isAddedCopy({ ...addedCopy, source: "Donation" })).toBe(false);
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
