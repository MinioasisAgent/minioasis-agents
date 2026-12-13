import { beforeEach, expect, test, vi } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { correctFieldsReason, noChangesReason } from "@/lib/saveButton";
import { requiredMessage } from "@/patrons/addPatronForm";
import { isCatalogueListPage } from "./answers";
import {
  addCatalogueEntry,
  deleteCatalogueEntry,
  renameCatalogueEntry,
  searchCatalogueList,
} from "./catalogueListApi";
import {
  addEntryView,
  addReloadsList,
  catalogueListView,
  nameMessage,
  newNameProblem,
  removeEntryQuestion,
  removeEntryView,
  removeReloadsList,
  renameBlockedReason,
  renameChanged,
  renameEntryView,
  renameReloadsList,
  totalText,
} from "./catalogueLists";

/** Brief 026, part 2, steps 2 to 4, and brief 033, part 2: the page "Catalogue lists". */

// The API client is replaced, so that each test gives the answer that the
// backend would give.
const client = vi.hoisted(() => ({
  POST: vi.fn(),
  PUT: vi.fn(),
  DELETE: vi.fn(),
}));
vi.mock("@/api/api", () => ({ api: client }));

beforeEach(() => {
  client.POST.mockReset();
  client.PUT.mockReset();
  client.DELETE.mockReset();
});

const ok = <T>(data: T): Outcome<T> => ({ ok: true, data });
const failed = (failure: Failure): Outcome<never> => ({ ok: false, failure });
const problem = (
  status: number,
  code: string,
  title: string,
  detail?: string,
): Failure => ({
  kind: "problem",
  status,
  title,
  code,
  ...(detail === undefined ? {} : { detail }),
});
const internal: Failure = { kind: "internal", status: 500, traceId: "t-1" };

const answer = (status: number, data?: unknown) => ({
  data,
  response: new Response(null, { status }),
});

test("each list calls its own routes (part 3)", async () => {
  client.POST.mockResolvedValue(answer(200, { total: 0, entries: [] }));
  const search = { text: "", page: 1, pageSize: 10 };
  const signal = new AbortController().signal;

  await searchCatalogueList("publishers", search, signal);
  await searchCatalogueList("sources", search, signal);
  expect(client.POST.mock.calls).toEqual([
    ["/api/v1/publishers/search", { body: search, signal }],
    ["/api/v1/sources/search", { body: search, signal }],
  ]);

  client.POST.mockReset();
  client.POST.mockResolvedValue(answer(201, { id: "7", name: "Penguin" }));
  expect(await addCatalogueEntry("publishers", "Penguin")).toEqual(
    ok({ id: "7", name: "Penguin" }),
  );
  await addCatalogueEntry("sources", "Donation");
  expect(client.POST.mock.calls).toEqual([
    ["/api/v1/publishers", { body: { name: "Penguin" } }],
    ["/api/v1/sources", { body: { name: "Donation" } }],
  ]);

  client.DELETE.mockResolvedValue(answer(204));
  expect(await deleteCatalogueEntry("sources", "7")).toEqual(ok(undefined));
  await deleteCatalogueEntry("publishers", "8");
  expect(client.DELETE.mock.calls).toEqual([
    ["/api/v1/sources/{id}", { params: { path: { id: "7" } } }],
    ["/api/v1/publishers/{id}", { params: { path: { id: "8" } } }],
  ]);
});

test("each list renames and removes through its own routes (brief 033, part 3)", async () => {
  const lists = ["publishers", "sources", "series", "tags"] as const;

  client.PUT.mockResolvedValue(answer(200, { id: "7", name: "Penguin" }));
  for (const list of lists) {
    expect(await renameCatalogueEntry(list, "7", "Penguin")).toEqual(
      ok({ id: "7", name: "Penguin" }),
    );
  }
  expect(client.PUT.mock.calls).toEqual(
    lists.map((list) => [
      `/api/v1/${list}/{id}`,
      { params: { path: { id: "7" } }, body: { name: "Penguin" } },
    ]),
  );

  client.DELETE.mockResolvedValue(answer(204));
  for (const list of lists) {
    expect(await deleteCatalogueEntry(list, "8")).toEqual(ok(undefined));
  }
  expect(client.DELETE.mock.calls).toEqual(
    lists.map((list) => [
      `/api/v1/${list}/{id}`,
      { params: { path: { id: "8" } } },
    ]),
  );
});

test("a rename's success without an entry counts as no usable answer (brief 033, part 5)", async () => {
  client.PUT.mockResolvedValue(answer(200, { id: "7" }));
  expect(await renameCatalogueEntry("series", "7", "Discworld")).toEqual(
    failed(noAnswer),
  );
});

test("a page of a list is usable only with a total and entries that each have an id and a name", () => {
  expect(
    isCatalogueListPage({ total: 1, entries: [{ id: "7", name: "Penguin" }] }),
  ).toBe(true);
  expect(isCatalogueListPage({ total: 0, entries: [] })).toBe(true);
  expect(isCatalogueListPage({ entries: [] })).toBe(false);
  expect(isCatalogueListPage({ total: 1, entries: [{ id: "7" }] })).toBe(false);
  expect(isCatalogueListPage({ total: 1, entries: [{ name: "P" }] })).toBe(
    false,
  );
});

test("the total names the list's entries (step 2, and brief 033, step 1)", () => {
  expect(totalText("publishers", 1284)).toBe("Total: 1,284 publishers");
  expect(totalText("publishers", 1)).toBe("Total: 1 publisher");
  expect(totalText("sources", 0)).toBe("Total: 0 sources");
  expect(totalText("series", 42)).toBe("Total: 42 series");
  expect(totalText("series", 1)).toBe("Total: 1 series");
  expect(totalText("tags", 42)).toBe("Total: 42 tags");
  expect(totalText("tags", 1)).toBe("Total: 1 tag");
});

test("the table shows the page that the backend answered, and a 400 shows under the search field (step 2)", () => {
  const search = { text: "pen", page: 2, pageSize: 10 };
  const entries = [{ id: "7", name: "Penguin" }];
  expect(catalogueListView(search, ok({ total: 11, entries }))).toEqual({
    kind: "list",
    list: { ...search, total: 11, rows: entries },
  });

  const tooLong = problem(
    400,
    "catalogue_lists.invalid_search",
    "Invalid search",
  );
  expect(catalogueListView(search, failed(tooLong)).kind).toBe("invalid");
  expect(catalogueListView(search, failed(noAnswer))).toEqual({
    kind: "failed",
    failure: noAnswer,
  });
});

test("Add is enabled only for a name of 1 to 255 characters, without the white space around it (step 3)", () => {
  expect(newNameProblem("")).toBe(requiredMessage);
  expect(newNameProblem("   ")).toBe(requiredMessage);
  expect(newNameProblem("P")).toBeUndefined();
  expect(newNameProblem(` ${"p".repeat(255)} `)).toBeUndefined();
  expect(newNameProblem("p".repeat(256))).toBe(nameMessage);
});

test("after an add, the field empties and the table reloads (step 3)", () => {
  const view = addEntryView(ok({ id: "7", name: "Penguin" }));
  expect(view).toEqual({ kind: "added" });
  expect(addReloadsList(view)).toBe(true);
});

test("a name that the list already holds shows the backend's text under the field, and nothing reloads (step 3)", () => {
  const inUse = problem(
    409,
    "catalogue_lists.name_in_use",
    "Name already in the list",
    "Penguin is already in the list.",
  );
  const view = addEntryView(failed(inUse));
  expect(view).toEqual({
    kind: "name-refused",
    text: "Penguin is already in the list.",
  });
  expect(addReloadsList(view)).toBe(false);

  const invalid = problem(
    400,
    "catalogue_lists.invalid_name",
    "Invalid name",
    nameMessage,
  );
  expect(addEntryView(failed(invalid))).toEqual({
    kind: "name-refused",
    text: nameMessage,
  });
});

test("after a server failure or no usable answer to an add, the failure is followed by a line, and the table reloads (step 3, and part 5)", () => {
  for (const failure of [internal, noAnswer]) {
    const view = addEntryView(failed(failure));
    expect(view).toEqual({ kind: "unknown", failure });
    expect(addReloadsList(view)).toBe(true);
  }
});

test("another refusal of an add is shown as a failure, and nothing reloads", () => {
  const request = problem(
    400,
    "catalogue_lists.invalid_request",
    "Invalid request",
  );
  const view = addEntryView(failed(request));
  expect(view).toEqual({ kind: "refused", failure: request });
  expect(addReloadsList(view)).toBe(false);
});

test("Remove asks first (brief 033, step 3)", () => {
  expect(removeEntryQuestion("Penguin")).toBe("Remove Penguin from the list?");
});

test("an entry that a title or copy still uses shows the backend's answer under the table, and nothing reloads (brief 033, step 3)", () => {
  const inUse = problem(
    409,
    "catalogue_lists.in_use",
    "Entry in use",
    "Titles or copies still use Penguin. Change them first.",
  );
  const view = removeEntryView(failed(inUse));
  expect(view).toEqual({ kind: "in-use", failure: inUse });
  expect(removeReloadsList(view)).toBe(false);
});

test("after a removal, and after an entry that is already gone, the table reloads (step 4)", () => {
  const removed = removeEntryView(ok(undefined));
  expect(removed).toEqual({ kind: "removed" });
  expect(removeReloadsList(removed)).toBe(true);

  const gone = problem(
    404,
    "catalogue_lists.not_found",
    "Entry not found",
    "This entry was already removed.",
  );
  const view = removeEntryView(failed(gone));
  expect(view).toEqual({ kind: "failed", failure: gone, reloads: true });
  expect(removeReloadsList(view)).toBe(true);
});

test("after a server failure or no usable answer to a removal, the table reloads; another refusal does not reload (part 5)", () => {
  for (const failure of [internal, noAnswer]) {
    expect(removeReloadsList(removeEntryView(failed(failure)))).toBe(true);
  }
  const invalid = problem(
    400,
    "catalogue_lists.invalid_identifier",
    "Invalid identifier",
  );
  expect(removeReloadsList(removeEntryView(failed(invalid)))).toBe(false);
  expect(removeReloadsList({ kind: "none" })).toBe(false);
});

test("Save of a rename is enabled only for a name of 1 to 255 characters that differs from the old name (brief 033, step 2)", () => {
  expect(renameBlockedReason("Penguin", "Penguin")).toBe(noChangesReason);
  // White space around the name is no change, as the backend trims it.
  expect(renameBlockedReason(" Penguin ", "Penguin")).toBe(noChangesReason);
  expect(renameBlockedReason("Penguin Books", "Penguin")).toBeUndefined();
  // A change of letter case is a rename that the backend allows.
  expect(renameBlockedReason("penguin", "Penguin")).toBeUndefined();
  expect(renameBlockedReason("", "Penguin")).toBe(correctFieldsReason);
  expect(renameBlockedReason("   ", "Penguin")).toBe(correctFieldsReason);
  expect(renameBlockedReason("p".repeat(255), "Penguin")).toBeUndefined();
  expect(renameBlockedReason("p".repeat(256), "Penguin")).toBe(
    correctFieldsReason,
  );

  expect(renameChanged("Penguin", "Penguin")).toBe(false);
  expect(renameChanged("penguin", "Penguin")).toBe(true);
});

test("after a rename, the field closes and the table reloads (brief 033, step 2)", () => {
  const view = renameEntryView(ok({ id: "7", name: "Penguin Books" }));
  expect(view).toEqual({ kind: "renamed" });
  expect(renameReloadsList(view)).toBe(true);
});

test("a name that another entry holds shows the backend's text under the field, which stays open (brief 033, step 2)", () => {
  const inUse = problem(
    409,
    "catalogue_lists.name_in_use",
    "Name already in the list",
    "Penguin is already in the list.",
  );
  const view = renameEntryView(failed(inUse));
  expect(view).toEqual({
    kind: "name-refused",
    text: "Penguin is already in the list.",
  });
  expect(renameReloadsList(view)).toBe(false);

  const invalid = problem(
    400,
    "catalogue_lists.invalid_name",
    "Invalid name",
    nameMessage,
  );
  expect(renameEntryView(failed(invalid))).toEqual({
    kind: "name-refused",
    text: nameMessage,
  });
});

test("an entry that is gone shows the backend's answer, and the table reloads (brief 033, step 2)", () => {
  const gone = problem(
    404,
    "catalogue_lists.not_found",
    "Entry not found",
    "This entry was already removed.",
  );
  const view = renameEntryView(failed(gone));
  expect(view).toEqual({ kind: "gone", failure: gone });
  expect(renameReloadsList(view)).toBe(true);
});

test("after a server failure or no usable answer to a rename, the failure is followed by a line, and the table reloads (brief 033, step 2, and part 5)", () => {
  for (const failure of [internal, noAnswer]) {
    const view = renameEntryView(failed(failure));
    expect(view).toEqual({ kind: "unknown", failure });
    expect(renameReloadsList(view)).toBe(true);
  }
});

test("another refusal of a rename is shown as a failure, the field stays open, and nothing reloads", () => {
  const invalid = problem(
    400,
    "catalogue_lists.invalid_identifier",
    "Invalid identifier",
  );
  const view = renameEntryView(failed(invalid));
  expect(view).toEqual({ kind: "refused", failure: invalid });
  expect(renameReloadsList(view)).toBe(false);
});
