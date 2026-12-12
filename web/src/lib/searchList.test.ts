import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import {
  listMemory,
  sameSearch,
  nextSearchList,
  searchListView,
  typingDelayMs,
  type SearchListState,
} from "./searchList";
import { emptySearchQuery } from "./searchQuery";

/** The list of these tests: the search it answers and its rows. */
interface Page {
  text: string;
  page: number;
  pageSize: number;
  rows: string[];
}

const search = { text: "", page: 2, pageSize: 20 };
const toPage = (rows: string[]): Page => ({ ...search, rows });

const problem = (status: number, title: string): Failure => ({
  kind: "problem",
  status,
  title,
});

describe("while a page loads (brief 016, step 3)", () => {
  const listed: SearchListState<Page> = {
    view: searchListView({ ok: true, data: ["a"] }, toPage),
    loading: false,
  };

  test("the rows of the last page stay until the new page arrives", () => {
    expect(nextSearchList(listed, { kind: "load-started" })).toEqual({
      view: listed.view,
      loading: true,
    });
  });

  test("a failure or a message below the field goes when the next request starts", () => {
    for (const failure of [noAnswer, problem(400, "Invalid search")]) {
      const failed = nextSearchList(listed, {
        kind: "load-ended",
        view: searchListView({ ok: false, failure }, toPage),
      });
      expect(failed.loading).toBe(false);
      expect(nextSearchList(failed, { kind: "load-started" })).toEqual({
        view: { kind: "waiting" },
        loading: true,
      });
    }
  });
});

describe("Back to the page (brief 016, step 9)", () => {
  test("shows the last list again only on the history entry where it was shown", () => {
    const memory = listMemory<Page>();
    const list = { ...search, rows: [] };
    const query = { ...emptySearchQuery, text: "tan mei" };
    memory.remember({ entry: "first", query, list });

    expect(memory.recall("first")).toEqual({ entry: "first", query, list });
    expect(memory.recall("other")).toBeUndefined();
  });

  test("each page has its own memory", () => {
    const patrons = listMemory<Page>();
    const titles = listMemory<Page>();
    patrons.remember({
      entry: "first",
      query: emptySearchQuery,
      list: undefined,
    });

    expect(titles.recall("first")).toBeUndefined();
  });
});

test("the page asks for the list 300 milliseconds after the last key (brief 016, step 3)", () => {
  // The tests run without a DOM, so they cannot type into the page; the page
  // waits exactly this long before it asks.
  expect(typingDelayMs).toBe(300);
});

test("Back shows the remembered list without a request only when it is the same page of the same search (brief 025, step 8)", () => {
  const simple = { text: "", page: 2, pageSize: 20 };
  const advanced = { ...simple, form: { city: "Ipoh", state: "" } };

  expect(sameSearch(advanced, { ...simple, form: { city: "Ipoh" } })).toBe(
    true,
  );
  expect(sameSearch(advanced, { ...simple, form: { city: "Kuala" } })).toBe(
    false,
  );
  expect(sameSearch(advanced, simple)).toBe(false);
  expect(sameSearch(advanced, { ...advanced, page: 1 })).toBe(false);
  expect(sameSearch(advanced, { ...advanced, pageSize: 10 })).toBe(false);
});
