import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import { settle } from "@/api/settle";
import { dash } from "@/patrons/display";
import { isTitleSearchResult, type TitleListEntry } from "./answers";
import {
  emptyListMessage,
  noMatchMessage,
  noTitlesMessage,
  titleRow,
  titlesView,
  type TitlesPage,
} from "./titlesList";

const entry: TitleListEntry = {
  id: "42",
  title: "The Little Prince",
  author: "Antoine de Saint-Exupéry",
  isbn: "9780156012195",
  materialTypeName: "Book",
  copyCount: 2,
  lastModified: "2026-12-10T23:05:31+08:00",
  checkoutCount: 1234,
  lastCheckout: "2026-12-11",
};

const search = { text: "", page: 2, pageSize: 20 };

describe("a row of the table (step 4)", () => {
  test("shows every column as staff see it", () => {
    expect(titleRow(entry)).toEqual({
      id: "42",
      title: "The Little Prince",
      authorAndIsbn: "Antoine de Saint-Exupéry · 9780156012195",
      materialType: "Book",
      copies: "2",
      checkouts: "1,234",
      lastCheckout: "2026-12-11",
      // The date as the value writes it, in the library's time (brief 027, rule 4).
      lastModified: "2026-12-10",
    });
  });

  test("shows a dash for each value that Koha does not hold, and Never for no checkout", () => {
    expect(
      titleRow({
        ...entry,
        title: null,
        author: "",
        isbn: null,
        materialTypeName: null,
        copyCount: 0,
        lastModified: null,
        checkoutCount: 0,
        lastCheckout: null,
      }),
    ).toEqual({
      id: "42",
      title: dash,
      authorAndIsbn: `${dash} · ${dash}`,
      materialType: dash,
      copies: "0",
      checkouts: "0",
      lastCheckout: "Never",
      lastModified: dash,
    });
  });
});

describe("what the list area shows after an answer", () => {
  test("one page of titles, in the order of the answer, with the search it answers", () => {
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

  test("shows a 400 answer below the field, without Try again (step 7)", () => {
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
  ])("shows %s with Try again (step 7)", (_, failure) => {
    expect(titlesView(search, { ok: false, failure })).toEqual({
      kind: "failed",
      failure,
    });
  });

  test("a success that is not a page of titles counts as no answer", async () => {
    for (const data of [
      { titles: [entry] },
      { hasMore: false, titles: [{ ...entry, copyCount: "2" }] },
      { hasMore: false, titles: [{ ...entry, id: 42 }] },
    ]) {
      const outcome = await settle(
        () =>
          Promise.resolve({
            data,
            response: new Response(null, { status: 200 }),
          }),
        isTitleSearchResult,
      );
      expect(titlesView(search, outcome)).toEqual({
        kind: "failed",
        failure: noAnswer,
      });
    }
  });
});

describe("an empty list (step 6)", () => {
  const empty = (text: string, page = 1): TitlesPage => ({
    text,
    page,
    pageSize: 20,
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

  test("a page with rows, and a later page without rows, keep the table", () => {
    expect(
      emptyListMessage({ ...empty(""), rows: [titleRow(entry)] }),
    ).toBeUndefined();
    expect(emptyListMessage(empty("prince", 3))).toBeUndefined();
  });
});
