import { expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { CatalogueListPage } from "./answers";
import {
  boxChoices,
  boxView,
  heldSearchText,
  listHasName,
  markedHeldValue,
  noEntriesText,
  noMatchText,
  notInListLabel,
  showsNotInListMark,
} from "./catalogueBox";

/** Brief 026, part 2, steps 5 and 6: the Publisher box and the Source box. */

const ok = (data: CatalogueListPage): Outcome<CatalogueListPage> => ({
  ok: true,
  data,
});
const failed = (failure: Failure): Outcome<never> => ({ ok: false, failure });

const entries = [
  { id: "7", name: "Linking" },
  { id: "8", name: "Penguin" },
];

test("the box shows the names in the backend's order, and says to type more when more entries match (step 5)", () => {
  expect(boxView("publishers", "", ok({ total: 2, entries }))).toEqual({
    kind: "names",
    names: ["Linking", "Penguin"],
    more: false,
  });
  expect(boxView("publishers", "", ok({ total: 51, entries }))).toEqual({
    kind: "names",
    names: ["Linking", "Penguin"],
    more: true,
  });
});

test("an empty list says where to add entries, and a search without a match says so (step 5)", () => {
  const none = ok({ total: 0, entries: [] });
  expect(boxView("publishers", " ", none)).toEqual({
    kind: "message",
    text: "No publishers yet. Add them in Catalogue lists.",
  });
  expect(boxView("sources", "", none)).toEqual({
    kind: "message",
    text: noEntriesText.sources,
  });
  expect(boxView("sources", "shop", none)).toEqual({
    kind: "message",
    text: noMatchText.sources,
  });
});

test("a failed search shows the failure with Try again, except a refused search text (step 5)", () => {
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

test("a value that is not in the list is marked, and is the first choice until staff type (step 6)", () => {
  expect(notInListLabel("Old Press")).toBe("Old Press (not in the list)");
  expect(boxChoices(["Linking"], "Old Press", "")).toEqual([
    "Old Press",
    "Linking",
  ]);
  expect(boxChoices(["Linking"], "Old Press", "lin")).toEqual(["Linking"]);
  expect(boxChoices(["Linking"], undefined, "")).toEqual(["Linking"]);
});

test("the closed box shows the mark beside the marked value until staff type over it (step 6)", () => {
  expect(showsNotInListMark("Old Press", "Old Press", false)).toBe(true);
  expect(showsNotInListMark("Old Press", "Old Press", true)).toBe(false);
  expect(showsNotInListMark("Linking", "Old Press", false)).toBe(false);
  expect(showsNotInListMark("", "Old Press", false)).toBe(false);
  expect(showsNotInListMark("Linking", undefined, false)).toBe(false);
});

test("the page searches for the value cut to 100 characters (step 6)", () => {
  expect(heldSearchText("Penguin")).toBe("Penguin");
  expect(heldSearchText("p".repeat(150))).toBe("p".repeat(100));
});

test("the value is marked only when no returned entry has its name, without regard to letter case (step 6)", () => {
  expect(listHasName(entries, "PENGUIN")).toBe(true);
  expect(listHasName(entries, "Penguin Books")).toBe(false);
  expect(markedHeldValue("penguin", ok({ total: 2, entries }))).toBeUndefined();
  expect(markedHeldValue("Old Press", ok({ total: 2, entries }))).toBe(
    "Old Press",
  );
  expect(markedHeldValue("Old Press", ok({ total: 0, entries: [] }))).toBe(
    "Old Press",
  );
});

test("a failed search marks nothing, so the value stays selected under its own name (step 6)", () => {
  expect(markedHeldValue("Old Press", failed(noAnswer))).toBeUndefined();
});
