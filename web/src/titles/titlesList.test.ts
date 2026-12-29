import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import { dash } from "@/patrons/display";
import type { TitleListEntry } from "./answers";
import { countToRun } from "./titleCount";
import {
  emptyListMessage,
  endLine,
  moreThanOneScreen,
  nextTitles,
  noMatchMessage,
  noTitlesMessage,
  shownTitles,
  titleCard,
  titlesPlaceMemory,
  titlesView,
  withNextTitles,
  type TitlesPage,
} from "./titlesList";

const entry: TitleListEntry = {
  id: "42",
  title: "The Little Prince",
  author: "Antoine de Saint-Exupéry",
  isbn: "9780156012195",
  materialTypeName: "Book",
  copyCount: 2,
  onShelfCount: 1,
  lastModified: "2026-12-10T23:05:31+08:00",
  checkoutCount: 1234,
  lastCheckout: "2026-12-11",
};

const search = { text: "", page: 1, pageSize: 50 };

describe("a card (step 4)", () => {
  test("shows every value as staff see it", () => {
    expect(titleCard(entry)).toEqual({
      id: "42",
      title: { link: "/titles/42", text: "The Little Prince" },
      authorAndIsbn: "Antoine de Saint-Exupéry · 9780156012195",
      materialType: "Book",
      copies: "2 copies",
      onShelf: { text: "1 on the shelf", some: true },
      checkouts: "1,234 checkouts, last 2026-12-11",
      // The date as the value writes it, in the library's time (brief 027, rule 4).
      lastModified: "Last modified 2026-12-10",
    });
  });

  test("shows a dash for each value that Koha does not hold, and says so when there is no copy and no checkout", () => {
    expect(
      titleCard({
        ...entry,
        title: null,
        author: "",
        isbn: null,
        materialTypeName: null,
        copyCount: 0,
        onShelfCount: 0,
        lastModified: null,
        checkoutCount: 0,
        lastCheckout: null,
      }),
    ).toEqual({
      id: "42",
      // A dash is never a link (brief 052, rule 2).
      title: { link: undefined, text: dash },
      authorAndIsbn: `${dash} · ${dash}`,
      materialType: dash,
      copies: "No copies",
      // A title without copies has no label for the shelf.
      onShelf: undefined,
      checkouts: "Never checked out",
      lastModified: `Last modified ${dash}`,
    });
  });

  test("words the number of copies", () => {
    const copies = (copyCount: number) => titleCard({ ...entry, copyCount });
    expect(copies(1).copies).toBe("1 copy");
    expect(copies(1200).copies).toBe("1,200 copies");
  });

  test("words the number of copies on the shelf", () => {
    const onShelf = (onShelfCount: number) =>
      titleCard({ ...entry, copyCount: 1200, onShelfCount }).onShelf;
    expect(onShelf(1100)).toEqual({ text: "1,100 on the shelf", some: true });
    expect(onShelf(0)).toEqual({ text: "None on the shelf", some: false });
  });

  test("words one checkout, and a checkout whose date Koha does not hold", () => {
    expect(titleCard({ ...entry, checkoutCount: 1 }).checkouts).toBe(
      "1 checkout, last 2026-12-11",
    );
    expect(
      titleCard({ ...entry, checkoutCount: 3, lastCheckout: null }).checkouts,
    ).toBe(`3 checkouts, last ${dash}`);
  });
});

describe("what the list area shows after an answer", () => {
  test("the titles, in the order of the answer, with the search it answers", () => {
    const view = titlesView(search, {
      ok: true,
      data: { hasMore: true, titles: [entry, { ...entry, id: "7" }] },
    });
    expect(view.kind).toBe("list");
    if (view.kind === "list") {
      expect(view.list).toMatchObject({ ...search, hasMore: true });
      expect(view.list.rows.map((row) => row.id)).toEqual(["42", "7"]);
    }
  });

  test("shows a 400 answer below the field, without Try again (step 8)", () => {
    const failure: Failure = {
      kind: "problem",
      status: 400,
      title: "Invalid search",
      detail: "Type at most 100 characters.",
      code: "titles.invalid_search",
    };
    expect(titlesView(search, { ok: false, failure })).toEqual({
      kind: "invalid",
      failure,
    });
  });

  test.each<[string, Failure]>([
    ["a masked server failure", { kind: "internal", status: 503 }],
    ["no answer", noAnswer],
  ])("shows %s with Try again (step 8)", (_, failure) => {
    expect(titlesView(search, { ok: false, failure })).toEqual({
      kind: "failed",
      failure,
    });
  });
});

describe("an empty list (step 7)", () => {
  const empty = (text: string): TitlesPage => ({
    text,
    page: 1,
    pageSize: 50,
    hasMore: false,
    rows: [],
  });

  test("without a text, Koha holds no title", () => {
    expect(emptyListMessage(empty(""))).toBe(noTitlesMessage);
    expect(emptyListMessage(empty("   "))).toBe(noTitlesMessage);
    expect(noTitlesMessage).toBe("No titles yet.");
  });

  test("with a text, no title matches it", () => {
    expect(emptyListMessage(empty("prince"))).toBe(noMatchMessage);
    // Brief 025, step 5: an advanced search with a filled box matches no
    // title; one with no filled box lists every title.
    expect(emptyListMessage({ ...empty(""), form: { author: "Lee" } })).toBe(
      noMatchMessage,
    );
    expect(emptyListMessage({ ...empty(""), form: { author: " " } })).toBe(
      noTitlesMessage,
    );
    expect(noMatchMessage).toBe("No title matches this search.");
  });

  test("a list with cards has no message", () => {
    expect(
      emptyListMessage({ ...empty(""), rows: [titleCard(entry)] }),
    ).toBeUndefined();
  });
});

describe("loading more titles (step 5)", () => {
  const entries = (...ids: string[]) => ids.map((id) => ({ ...entry, id }));
  const ids = (list: TitlesPage | undefined) => list?.rows.map(({ id }) => id);
  const first: TitlesPage = {
    text: "prince",
    form: undefined,
    page: 1,
    pageSize: 50,
    hasMore: true,
    rows: entries("9", "8", "7").map(titleCard),
  };
  const second = withNextTitles(first, {
    ok: true,
    data: { hasMore: true, titles: entries("7", "6") },
  });

  test("asks for the next page of the same text or advanced search", () => {
    expect(nextTitles(first)).toEqual({
      text: "prince",
      form: undefined,
      page: 2,
      pageSize: 50,
    });
    expect(nextTitles(second).page).toBe(3);
    const form = { author: "Saint" };
    expect(nextTitles({ ...first, text: "", form })).toMatchObject({
      text: "",
      form,
    });
  });

  test("adds the titles below the cards, and skips a title that is already shown", () => {
    expect(ids(second)).toEqual(["9", "8", "7", "6"]);
    expect(second).toMatchObject({ page: 2, hasMore: true });
  });

  test("the last titles end the list", () => {
    const last = withNextTitles(second, {
      ok: true,
      data: { hasMore: false, titles: entries("5") },
    });
    expect(ids(last)).toEqual(["9", "8", "7", "6", "5"]);
    expect(last.hasMore).toBe(false);
  });

  test("a failure keeps the cards, Try again asks for the same page, and its answer clears the failure", () => {
    const failed = withNextTitles(second, { ok: false, failure: noAnswer });
    expect(failed.rows).toEqual(second.rows);
    expect(failed.nextFailed).toEqual(noAnswer);
    expect(nextTitles(failed)).toEqual(nextTitles(second));

    const loaded = withNextTitles(failed, {
      ok: true,
      data: { hasMore: true, titles: entries("5") },
    });
    expect(ids(loaded)).toEqual(["9", "8", "7", "6", "5"]);
    expect(loaded.nextFailed).toBeUndefined();
  });

  test("the titles that grew from an older search are never shown with a new one", () => {
    const grown = { first, list: second };
    expect(shownTitles(first, undefined)).toBe(first);
    expect(shownTitles(first, grown)).toBe(second);

    // The same text searched again is a new search too.
    const newer = { ...first };
    expect(shownTitles(newer, grown)).toBe(newer);
    // Before the first titles of a search, and after its failure.
    expect(shownTitles(undefined, grown)).toBeUndefined();
  });

  test("more titles of the same search do not count again (step 6)", () => {
    const run = countToRun(first, undefined);
    const counted = { search: run?.search ?? "", total: 120 };
    expect(countToRun(second, counted)).toBeUndefined();
  });

  test("the line below the cards says that more titles load, or that a list longer than one screen has ended", () => {
    const ended = { ...first, hasMore: false };
    expect(endLine(first, true, true)).toBe("Loading more titles…");
    expect(endLine(first, false, true)).toBeUndefined();
    expect(endLine(ended, false, true)).toBe("No more titles.");
    expect(endLine(ended, false, false)).toBeUndefined();
  });

  test("exactly one screen is not more than one screen", () => {
    expect(moreThanOneScreen(900, 900)).toBe(false);
    expect(moreThanOneScreen(901, 900)).toBe(true);
  });

  test("Back finds the cards and the scroll position of its own history entry only (step 8)", () => {
    const place = {
      entry: "entry-1",
      grown: { first, list: second },
      scrollY: 2400,
    };
    titlesPlaceMemory.remember(place);
    expect(titlesPlaceMemory.recall("entry-1")).toEqual(place);
    expect(titlesPlaceMemory.recall("entry-2")).toBeUndefined();
  });
});
