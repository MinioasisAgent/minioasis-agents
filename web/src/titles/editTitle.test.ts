import { beforeEach, expect, test, vi } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { requiredMessage } from "@/patrons/addPatronForm";
import type { Language, MaterialType, TitleRecord } from "./answers";
import { copyEditEnter } from "./CopyListRow";
import {
  choicesWithHeldValue,
  copyEditProblems,
  copyEditView,
  copyRemovalView,
  editTitlePageState,
  formValuesOfTitle,
  readTitleRemoved,
  removalReloadsCopies,
  removeCopyQuestion,
  scanOrTypeBarcodeMessage,
  titleRemovedState,
} from "./editTitle";
import { deleteCopy, deleteTitle, updateCopy, updateTitle } from "./titleApi";
import {
  authorRequiredMessage,
  barcodeMessage,
  invalidIsbnMessage,
  invalidIssnMessage,
  isbnRequiredMessage,
  newCopyRequest,
  newTitleRequest,
  priceMessage,
  shelfMarkMessage,
  titleFormProblems,
} from "./titleForm";

/** Brief 014, part 2: the edit title page, and the edit and remove of a copy and of a title. */

// The API client is replaced, so that each test gives the answer that the
// backend would give.
const client = vi.hoisted(() => ({ PUT: vi.fn(), DELETE: vi.fn() }));
vi.mock("@/api/api", () => ({ api: client }));

beforeEach(() => {
  client.PUT.mockReset();
  client.DELETE.mockReset();
});

const book: MaterialType = { id: "BK", name: "Book" };
const chinese: Language = { id: "chi", name: "Chinese" };

const record: TitleRecord = {
  id: "42",
  title: "光之書",
  materialType: book,
  isbn: "9789570812343",
  issn: "0376-4583",
  classMark: null,
  author: "羅智成",
  publisher: null,
  series: null,
  subject: "",
  languages: [chinese],
  tags: [],
  binding: "thread-bound",
  dateAdded: null,
  lastModified: null,
  checkoutCount: 0,
  lastCheckout: null,
  copies: [
    {
      id: "17",
      barcode: "B000123",
      shelfMark: null,
      source: null,
      price: null,
      status: ["available"],
      borrower: null,
      checkoutCount: 0,
      lastCheckout: null,
      dateAdded: null,
      lastModified: null,
    },
  ],
};

const failed = (failure: Failure): Outcome<never> => ({ ok: false, failure });
const ok = <T>(data: T): Outcome<T> => ({ ok: true, data });

const problem = (status: number, code: string, title: string): Failure => ({
  kind: "problem",
  status,
  title,
  code,
});
const notFound = problem(404, "titles.not_found", "Title not found");
const serverFailures: Failure[] = [
  { kind: "internal", status: 500, traceId: "trace" },
  { kind: "internal", status: 502 },
  { kind: "internal", status: 503 },
  noAnswer,
];

const noContent = () => ({
  data: undefined,
  response: new Response(null, { status: 204 }),
});

test("the form is filled in with the title's values, and a value that Koha does not hold is empty (step 1)", () => {
  expect(formValuesOfTitle(record)).toEqual({
    title: "光之書",
    materialTypeId: "BK",
    isbn: "9789570812343",
    issn: "0376-4583",
    classMark: "",
    author: "羅智成",
    noAuthor: false,
    publisher: null,
    series: null,
    subject: "",
    languageIds: ["chi"],
    tags: [],
    binding: "thread-bound",
    noIsbn: false,
    copies: [],
  });
  expect(
    formValuesOfTitle({
      ...record,
      title: null,
      materialType: null,
      issn: null,
      languages: [],
      binding: null,
    }),
  ).toMatchObject({
    title: "",
    materialTypeId: "",
    issn: "",
    languageIds: [],
    binding: "",
  });
});

test("a title without an ISBN opens with 'This book has no ISBN' ticked, and its form passes the checks (brief 032, part 2, step 2)", () => {
  for (const isbn of [null, ""]) {
    const values = formValuesOfTitle({ ...record, isbn });
    expect(values).toMatchObject({ isbn: "", noIsbn: true });
    expect(titleFormProblems(values)).toEqual({});
    expect(newTitleRequest(values)).toMatchObject({ noIsbn: true });
  }
});

test("a title without an author opens with 'This title has no author' ticked, and needs one when staff untick it (brief 032, part 2, step 9)", () => {
  for (const author of [null, ""]) {
    const values = formValuesOfTitle({ ...record, author });
    expect(values).toMatchObject({ author: "", noAuthor: true });
    expect(titleFormProblems(values, values)).toEqual({});
    expect(newTitleRequest(values)).toMatchObject({ noAuthor: true });
    expect(titleFormProblems({ ...values, noAuthor: false }, values)).toEqual({
      author: authorRequiredMessage,
    });
  }
});

test("an older title without a language needs one before it can be saved (brief 032, part 2, step 3)", () => {
  const saved = formValuesOfTitle({ ...record, languages: [] });
  expect(titleFormProblems(saved, saved)).toEqual({
    languageIds: requiredMessage,
  });
});

test("a title with an ISSN and no ISBN keeps its ISSN, and saving sends it back (brief 048, part 2, step 1)", () => {
  const values = formValuesOfTitle({ ...record, isbn: null });
  expect(values).toMatchObject({ noIsbn: true, issn: "0376-4583" });
  expect(newTitleRequest(values)).toMatchObject({
    noIsbn: true,
    issn: "0376-4583",
  });
});

test("an ISSN that staff empty is left out of the request, which removes it (brief 048, rule 3)", () => {
  const request = newTitleRequest({ ...formValuesOfTitle(record), issn: " " });
  expect(request).not.toHaveProperty("issn");
});

test("the form holds the title's publisher, series, tags, and languages in their order, and sends them back by id (brief 032, part 2, step 7)", () => {
  const oldPress = { id: "Old Press", name: "Old Press", inList: false };
  const series = { id: "9", name: "Poets", inList: true };
  const tags = [
    { id: "12", name: "Poetry", inList: true },
    { id: "classic", name: "classic", inList: false },
  ];
  const values = formValuesOfTitle({
    ...record,
    publisher: oldPress,
    series,
    tags,
    languages: [{ id: "eng", name: "English" }, chinese],
  });

  expect(values).toMatchObject({
    publisher: oldPress,
    series,
    tags,
    languageIds: ["eng", "chi"],
  });
  expect(newTitleRequest(values)).toMatchObject({
    publisherId: "Old Press",
    seriesId: "9",
    tagIds: ["12", "classic"],
    languageIds: ["eng", "chi"],
  });
});

test("a value that is not in its list is an extra choice '{code} (not in the list)'; a value in the list adds none (rule 3)", () => {
  expect(choicesWithHeldValue([book], "BK")).toEqual([book]);
  expect(choicesWithHeldValue([book], null)).toEqual([book]);
  expect(choicesWithHeldValue([book], "MAP")).toEqual([
    book,
    { id: "MAP", name: "MAP (not in the list)" },
  ]);
});

test("the page loads until all three arrive; a missing title shows without Try again; no material types shows the message (step 1)", () => {
  const lists = [ok([book]), ok([chinese])] as const;

  expect(editTitlePageState(failed(notFound), ...lists)).toEqual({
    kind: "not-found",
    failure: notFound,
  });
  expect(editTitlePageState(failed(noAnswer), ...lists)).toEqual({
    kind: "failed",
    failure: noAnswer,
  });
  expect(editTitlePageState(ok(record), ok([book]), failed(noAnswer))).toEqual({
    kind: "failed",
    failure: noAnswer,
  });
  expect(editTitlePageState(ok(record), ok([]), ok([chinese]))).toEqual({
    kind: "empty",
  });

  const migrated: TitleRecord = {
    ...record,
    materialType: { id: "MAP", name: "MAP" },
    languages: [chinese, { id: "tib", name: "tib" }],
    binding: "Leather",
  };
  const ready = editTitlePageState(ok(migrated), ...lists);
  expect(ready.kind === "ready" && ready.choices).toEqual({
    materialTypes: [book, { id: "MAP", name: "MAP (not in the list)" }],
    languages: [chinese, { id: "tib", name: "tib (not in the list)" }],
    bindings: [
      { id: "paperback", name: "Softcover" },
      { id: "hardcover", name: "Hardcover" },
      { id: "thread-bound", name: "Thread-bound" },
      { id: "spiral", name: "Spiral" },
      { id: "Leather", name: "Leather (not in the list)" },
    ],
  });
});

test("a title with values that are not in their lists passes the form's checks and is sent with them, so that they are kept (rule 2)", () => {
  const values = formValuesOfTitle({
    ...record,
    materialType: { id: "MAP", name: "MAP" },
    languages: [{ id: "tib", name: "tib" }],
    binding: "Leather",
  });

  expect(titleFormProblems(values)).toEqual({});
  expect(newTitleRequest(values)).toMatchObject({
    materialTypeId: "MAP",
    languageIds: ["tib"],
    binding: "Leather",
  });
});

test("an ISBN and an ISSN that are not valid show no message until staff change them, and are sent back as they are (rule 2)", () => {
  const saved = formValuesOfTitle({
    ...record,
    isbn: " 978-957-08-1234-5",
    issn: "0376-4584",
  });

  expect(titleFormProblems(saved, saved)).toEqual({});
  expect(newTitleRequest(saved)).toMatchObject({
    isbn: " 978-957-08-1234-5",
    issn: "0376-4584",
  });
  // Typing the stored value again is not a change, whatever white space is
  // around it.
  expect(
    titleFormProblems(
      { ...saved, isbn: "978-957-08-1234-5 ", issn: " 0376-4584 " },
      saved,
    ),
  ).toEqual({});
  // The same digits written in another way are a change, as in the backend.
  expect(
    titleFormProblems(
      { ...saved, isbn: "9789570812345", issn: "03764584" },
      saved,
    ),
  ).toEqual({ isbn: invalidIsbnMessage, issn: invalidIssnMessage });
});

test("a title without an ISBN still needs one when staff untick 'This book has no ISBN' (brief 032, part 2, step 2)", () => {
  const saved = formValuesOfTitle({ ...record, isbn: null });
  expect(titleFormProblems({ ...saved, noIsbn: false }, saved)).toEqual({
    isbn: isbnRequiredMessage,
  });
});

test("Save changes sends the form to PUT /api/v1/titles/{id}; an emptied field is left out, which removes it (step 2)", async () => {
  client.PUT.mockResolvedValue(noContent());
  const values = { ...formValuesOfTitle(record), issn: "  " };

  expect(await updateTitle("42", newTitleRequest(values))).toEqual({
    ok: true,
    data: undefined,
  });
  expect(client.PUT).toHaveBeenCalledTimes(1);
  const [route, options] = client.PUT.mock.calls[0] as [
    string,
    { params: unknown; body: Record<string, unknown> },
  ];
  expect(route).toBe("/api/v1/titles/{id}");
  expect(options.params).toEqual({ path: { id: "42" } });
  expect(options.body).not.toHaveProperty("issn");
  expect(options.body).toMatchObject({
    title: "光之書",
    binding: "thread-bound",
  });
});

test("an empty Barcode of a copy's edit shows 'Scan or type a barcode.'; the other checks are those of a copy (step 4)", () => {
  expect(copyEditProblems("  ", "", "")).toEqual({
    barcode: scanOrTypeBarcodeMessage,
  });
  expect(copyEditProblems("B".repeat(33), "S".repeat(256), "0")).toEqual({
    barcode: barcodeMessage,
    shelfMark: shelfMarkMessage,
    price: priceMessage,
  });
  expect(copyEditProblems("B000124", "", "")).toEqual({});
});

test("a copy's Save sends the barcode and shelf mark to PUT .../copies/{copyId}; an empty shelf mark, no source, and no price are left out, which clears the source and the price (step 4, brief 026, part 3, rule 5, and brief 031, part 3, rule 1)", async () => {
  client.PUT.mockResolvedValue(noContent());

  expect(
    await updateCopy("42", "17", newCopyRequest("B000124", " ", null, " ")),
  ).toEqual({
    ok: true,
    data: undefined,
  });
  expect(client.PUT).toHaveBeenCalledWith(
    "/api/v1/titles/{id}/copies/{copyId}",
    {
      params: { path: { id: "42", copyId: "17" } },
      body: { barcode: "B000124" },
    },
  );
});

test("after a copy's Save, a success leaves the edit; a refusal keeps it; a server failure or no usable answer may not have saved (step 4)", () => {
  expect(copyEditView(ok(undefined))).toEqual({ kind: "saved" });

  const inUse = problem(409, "titles.barcode_in_use", "Barcode already in use");
  expect(copyEditView(failed(inUse))).toEqual({
    kind: "refused",
    failure: inUse,
  });
  for (const failure of serverFailures) {
    expect(copyEditView(failed(failure))).toEqual({
      kind: "unknown",
      failure,
    });
  }
});

test("Enter in a copy's Barcode moves to Shelf mark, so that a scanner's Enter saves nothing; Enter in Shelf mark saves", () => {
  expect(copyEditEnter("barcode")).toBe("move-to-shelf-mark");
  expect(copyEditEnter("shelfMark")).toBe("save");
});

test("Remove asks with the copy's barcode, and sends DELETE .../copies/{copyId} (step 5)", async () => {
  client.DELETE.mockResolvedValue(noContent());

  expect(removeCopyQuestion("B000123")).toBe(
    "Remove the copy with barcode B000123?",
  );
  expect(await deleteCopy("42", "17")).toEqual({ ok: true, data: undefined });
  expect(client.DELETE).toHaveBeenCalledWith(
    "/api/v1/titles/{id}/copies/{copyId}",
    { params: { path: { id: "42", copyId: "17" } } },
  );
});

test("after a removal, and after a server failure or no usable answer, the list reloads; a refusal keeps it (step 5)", () => {
  const removed = copyRemovalView(ok(undefined));
  expect(removed).toEqual({ kind: "removed" });
  expect(removalReloadsCopies(removed)).toBe(true);

  for (const failure of serverFailures) {
    const view = copyRemovalView(failed(failure));
    expect(view).toEqual({ kind: "unknown", failure });
    expect(removalReloadsCopies(view)).toBe(true);
  }

  const onLoan = problem(409, "titles.copy_on_loan", "Copy on loan");
  const refused = copyRemovalView(failed(onLoan));
  expect(refused).toMatchObject({ kind: "refused", failure: onLoan });
  expect(removalReloadsCopies(refused)).toBe(false);

  // A copy that Koha no longer has goes from the list.
  const gone = problem(404, "titles.copy_not_found", "Copy not found");
  expect(removalReloadsCopies(copyRemovalView(failed(gone)))).toBe(true);
});

test("Remove title sends DELETE /api/v1/titles/{id}, and only a removal opens the add title page with Title removed (step 6)", async () => {
  client.DELETE.mockResolvedValue(noContent());

  expect(await deleteTitle("42")).toEqual({ ok: true, data: undefined });
  expect(client.DELETE).toHaveBeenCalledWith("/api/v1/titles/{id}", {
    params: { path: { id: "42" } },
  });
  expect(readTitleRemoved(titleRemovedState)).toBe(true);
  expect(readTitleRemoved(undefined)).toBe(false);
  expect(readTitleRemoved({ titleRemoved: "yes" })).toBe(false);
});

test("a refused removal of a title is a failure with the backend's text (step 6)", async () => {
  const body = {
    title: "Title has copies",
    detail: "Remove its copies first.",
    code: "titles.has_copies",
  };
  client.DELETE.mockResolvedValue({
    error: body,
    response: new Response(JSON.stringify(body), {
      status: 409,
      headers: { "Content-Type": "application/problem+json" },
    }),
  });

  expect(await deleteTitle("42")).toEqual({
    ok: false,
    failure: { kind: "problem", status: 409, ...body },
  });
});

test("a removal whose answer is lost has no answer", async () => {
  client.DELETE.mockRejectedValue(new TypeError("Failed to fetch"));

  expect(await deleteTitle("42")).toEqual({ ok: false, failure: noAnswer });
});
