import { expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { CatalogueEntry, CatalogueListPage, ListValue } from "./answers";
import {
  addView,
  boxChoices,
  boxView,
  choiceLabel,
  listValueLabel,
  nameToAdd,
  noEntriesText,
  noMatchText,
  notInListLabel,
  sameChoice,
  searchNearEnd,
  showsNotInListMark,
  valueChoice,
  withNextPage,
  type BoxSearch,
  type BoxView,
} from "./catalogueBox";
import { keepsChosenOnEscape } from "./CatalogueBox";

/**
 * Brief 026, part 2, steps 5 and 6, and brief 032, part 2, steps 4, 5, and
 * 7: the boxes that choose from a list.
 */

const ok = <T>(data: T): Outcome<T> => ({ ok: true, data });
const failed = (failure: Failure): Outcome<never> => ({ ok: false, failure });

const entries = [
  { id: "7", name: "Linking" },
  { id: "8", name: "Penguin" },
];
const linking: ListValue = { id: "7", name: "Linking", inList: true };
const penguin: ListValue = { id: "8", name: "Penguin", inList: true };
const oldPress: ListValue = {
  id: "Old Press",
  name: "Old Press",
  inList: false,
};

const view = (text: string, shown: CatalogueEntry[] = entries): BoxView =>
  boxView("series", text, ok({ total: shown.length, entries: shown }));

/** The entries numbered `from` to `to`, as one answer of a list with `total` entries. */
const page = (from: number, to: number, total: number) =>
  ok<CatalogueListPage>({
    total,
    entries: Array.from({ length: to - from + 1 }, (_, index) => ({
      id: String(from + index),
      name: `Entry ${String(from + index)}`,
    })),
  });
const ids = (shown: BoxView) =>
  shown.kind === "entries" ? shown.entries.map((entry) => entry.id) : [];
const numbers = (from: number, to: number) =>
  Array.from({ length: to - from + 1 }, (_, index) => String(from + index));

test("the box shows the entries in the backend's order, and knows whether a next page follows (brief 026, step 5)", () => {
  expect(boxView("publishers", "", ok({ total: 50, entries }))).toEqual({
    kind: "entries",
    text: "",
    entries,
    nextPage: undefined,
  });
  expect(boxView("publishers", "", ok({ total: 51, entries }))).toEqual({
    kind: "entries",
    text: "",
    entries,
    nextPage: 2,
  });
});

test("the next pages follow the entries shown until every matching entry is loaded (brief 026, step 5)", () => {
  const first = boxView("tags", "e", page(1, 50, 101));
  const second = withNextPage(first, 2, page(51, 100, 101));
  expect(ids(second)).toEqual(numbers(1, 100));
  expect(second).toMatchObject({ text: "e", nextPage: 3 });
  const third = withNextPage(second, 3, page(101, 101, 101));
  expect(ids(third)).toEqual(numbers(1, 101));
  expect(third).toMatchObject({ nextPage: undefined });
});

test("a list that changes between two pages repeats no entry, and an empty page ends the loading", () => {
  const first = boxView("tags", "", page(1, 50, 120));
  const second = withNextPage(first, 2, page(50, 99, 121));
  expect(ids(second)).toEqual(numbers(1, 99));
  expect(second).toMatchObject({ nextPage: 3 });
  expect(withNextPage(first, 2, ok({ total: 120, entries: [] }))).toEqual({
    ...first,
    nextPage: undefined,
  });
  expect(withNextPage(first, 2, page(51, 60, 60))).toMatchObject({
    nextPage: undefined,
  });
});

test("a failed next page keeps the entries, and its next answer replaces the failure (brief 026, step 5)", () => {
  const first = boxView("tags", "", page(1, 50, 60));
  const broken = withNextPage(first, 2, failed(noAnswer));
  expect(broken).toEqual({
    ...first,
    nextFailed: { kind: "failed", failure: noAnswer, canRetry: true },
  });
  const loaded = withNextPage(broken, 2, page(51, 60, 60));
  expect(ids(loaded)).toEqual(numbers(1, 60));
  expect(loaded).not.toHaveProperty("nextFailed");
});

test("nearing the end asks for the next page once, and never for an older text, after a failure, or after the last page (brief 026, step 5)", () => {
  const search = (text: string, number: number): BoxSearch => ({
    text,
    page: number,
    delay: 300,
  });
  const first = boxView("tags", "e", page(1, 50, 120));
  expect(searchNearEnd(search("e", 1), first)).toEqual({
    text: "e",
    page: 2,
    delay: 0,
  });
  // The same object is no new request.
  const unchanged = (current: BoxSearch, shown: BoxView) => {
    expect(searchNearEnd(current, shown)).toBe(current);
  };
  unchanged(search("e", 2), first);
  unchanged(search("e", 2), withNextPage(first, 2, failed(noAnswer)));
  unchanged(search("en", 1), first);
  unchanged(search("e", 1), boxView("tags", "e", page(1, 50, 50)));
  unchanged(search("", 1), { kind: "waiting" });
});

test("an empty list says to type a name to add one, each with its own word, and a search without a match says so (brief 032, step 4)", () => {
  const none = ok<CatalogueListPage>({ total: 0, entries: [] });
  expect(boxView("series", " ", none)).toEqual({
    kind: "message",
    text: " ",
    message: "No series yet. Type a name to add one.",
  });
  expect(noEntriesText).toEqual({
    publishers: "No publishers yet. Type a name to add one.",
    sources: "No sources yet. Type a name to add one.",
    series: "No series yet. Type a name to add one.",
    tags: "No tags yet. Type a name to add one.",
  });
  expect(boxView("tags", "poetry", none)).toEqual({
    kind: "message",
    text: "poetry",
    message: noMatchText.tags,
  });
});

test("a failed search shows the failure with Try again, except a refused search text (brief 026, step 5)", () => {
  expect(boxView("sources", "a", failed(noAnswer))).toEqual({
    kind: "failed",
    failure: noAnswer,
    canRetry: true,
  });
  const tooLong: Failure = {
    kind: "problem",
    status: 400,
    title: "Invalid search",
    detail: "Type at most 100 characters.",
    code: "catalogue_lists.invalid_search",
  };
  expect(boxView("sources", "a".repeat(101), failed(tooLong))).toEqual({
    kind: "failed",
    failure: tooLong,
    canRetry: false,
  });
});

test("the list ends with Add when the typed text is not the name of an entry, without regard to letter case (brief 032, step 4)", () => {
  expect(nameToAdd(view(" Link "), " Link ")).toBe("Link");
  expect(nameToAdd(view("linking"), "linking")).toBeUndefined();
  expect(nameToAdd(view("Poetry", []), "Poetry")).toBe("Poetry");
  expect(boxChoices(view("Link"), "Link", [])).toEqual([
    valueChoice(linking),
    valueChoice(penguin),
    { kind: "add", name: "Link" },
  ]);
  expect(choiceLabel({ kind: "add", name: "Link" })).toBe('Add "Link"');
});

test("Add is offered only once the answer for the typed text has arrived, and never for an empty text or a failed search", () => {
  expect(nameToAdd(view("Lin"), "Link")).toBeUndefined();
  expect(nameToAdd(view(""), "")).toBeUndefined();
  expect(nameToAdd(view("  ", []), "  ")).toBeUndefined();
  expect(nameToAdd({ kind: "waiting" }, "Link")).toBeUndefined();
  expect(
    nameToAdd({ kind: "failed", failure: noAnswer, canRetry: true }, "Link"),
  ).toBeUndefined();
});

test("Add is offered only once every matching entry is loaded, because a later page may hold the name (brief 032, step 4)", () => {
  const first = boxView("tags", "Entry", page(1, 50, 60));
  expect(nameToAdd(first, "Entry")).toBeUndefined();
  expect(
    nameToAdd(withNextPage(first, 2, failed(noAnswer)), "Entry"),
  ).toBeUndefined();
  expect(nameToAdd(withNextPage(first, 2, page(51, 60, 60)), "Entry")).toBe(
    "Entry",
  );
});

test("a value that is not in the list is marked, and is the first choice until staff type (brief 032, step 7)", () => {
  expect(notInListLabel("Old Press")).toBe("Old Press (not in the list)");
  expect(listValueLabel(oldPress)).toBe("Old Press (not in the list)");
  expect(listValueLabel(linking)).toBe("Linking");
  expect(boxChoices(view(""), "", [oldPress, linking])).toEqual([
    valueChoice(oldPress),
    valueChoice(linking),
    valueChoice(penguin),
  ]);
  expect(
    boxChoices(view("lin", [{ id: "7", name: "Linking" }]), "lin", [oldPress]),
  ).toEqual([valueChoice(linking), { kind: "add", name: "lin" }]);
});

test("choices are the same when they hold the same id, so that two entries with the same name stay apart", () => {
  expect(sameChoice(valueChoice(linking), valueChoice({ ...linking }))).toBe(
    true,
  );
  expect(
    sameChoice(valueChoice(linking), valueChoice({ ...linking, id: "9" })),
  ).toBe(false);
  expect(sameChoice(valueChoice(linking), { kind: "add", name: "x" })).toBe(
    false,
  );
});

test("the closed box shows the mark beside a value that is not in the list until staff type over it (brief 032, step 7)", () => {
  expect(showsNotInListMark(oldPress, false)).toBe(true);
  expect(showsNotInListMark(oldPress, true)).toBe(false);
  expect(showsNotInListMark(linking, false)).toBe(false);
  expect(showsNotInListMark(null, false)).toBe(false);
});

test("an added entry is selected as an entry of the list (brief 032, step 4)", () => {
  expect(addView("Poetry", ok({ id: "12", name: "Poetry" }))).toEqual({
    kind: "added",
    value: { id: "12", name: "Poetry", inList: true },
  });
});

test("a name that the list holds shows the backend's text, and any other failure says to try again (brief 032, step 4, and part 5)", () => {
  expect(
    addView(
      "poetry",
      failed({
        kind: "problem",
        status: 409,
        title: "Name already in the list",
        detail: "poetry is already in the list.",
        code: "catalogue_lists.name_in_use",
      }),
    ),
  ).toEqual({ kind: "in-list", text: "poetry is already in the list." });
  expect(addView("Poetry", failed(noAnswer))).toEqual({
    kind: "failed",
    text: "Poetry could not be added. Try again.",
  });
  expect(addView("Poetry", failed({ kind: "internal", status: 503 }))).toEqual({
    kind: "failed",
    text: "Poetry could not be added. Try again.",
  });
});

test("Escape on a closed box that chooses several values keeps the values, and any other change goes through", () => {
  const change = (reason: string) => {
    let cancelled = false;
    const kept = keepsChosenOnEscape({
      reason,
      cancel: () => {
        cancelled = true;
      },
    });
    return { kept, cancelled };
  };
  expect(change("escape-key")).toEqual({ kept: true, cancelled: true });
  expect(change("chip-remove-press")).toEqual({
    kept: false,
    cancelled: false,
  });
  expect(change("item-press")).toEqual({ kept: false, cancelled: false });
});
