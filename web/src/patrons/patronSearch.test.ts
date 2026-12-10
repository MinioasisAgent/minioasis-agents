import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import { settle } from "@/api/settle";
import { isPatronSearchResult, type PatronSummary } from "./answers";
import { dash } from "./display";
import {
  isEmptySearch,
  rememberSearch,
  rememberedSearch,
  resultRow,
  searchView,
} from "./patronSearch";

const patron: PatronSummary = {
  id: "42",
  cardNumber: "123",
  firstName: "Mei Ling",
  lastName: "Tan",
  chineseName: "陈美玲",
  ic: "900101-01-1234",
  mobile: "012-345 6789",
  patronTypeName: "Adult",
  expiryDate: "2027-12-04",
  expired: false,
};

const problem = (status: number, title: string, detail?: string): Failure => ({
  kind: "problem",
  status,
  title,
  ...(detail === undefined ? {} : { detail }),
});

describe("the box", () => {
  test.each(["", " ", "   ", "\t \n"])(
    "%j is empty, so nothing is sent",
    (text) => {
      expect(isEmptySearch(text)).toBe(true);
    },
  );

  test.each(["0219", " tan ", "a"])("%j is searched for", (text) => {
    expect(isEmptySearch(text)).toBe(false);
  });
});

describe("a result row", () => {
  test("shows every column as staff see it", () => {
    expect(resultRow(patron)).toEqual({
      id: "42",
      cardNumber: "0123",
      name: "Mei Ling Tan",
      chineseName: "陈美玲",
      ic: "900101-01-1234",
      mobile: "012-345 6789",
      patronType: "Adult",
      expiryDate: "2027-12-04",
      expired: false,
    });
  });

  test("shows a dash for each value that Koha does not hold", () => {
    const row = resultRow({
      ...patron,
      cardNumber: null,
      firstName: null,
      lastName: null,
      chineseName: null,
      ic: null,
      mobile: "",
      expiryDate: null,
    });
    expect(row).toMatchObject({
      cardNumber: dash,
      name: dash,
      chineseName: dash,
      ic: dash,
      mobile: dash,
      expiryDate: dash,
    });
  });

  test("shows the one part of the name that Koha holds, without a stray space", () => {
    expect(resultRow({ ...patron, firstName: null }).name).toBe("Tan");
    expect(resultRow({ ...patron, lastName: "" }).name).toBe("Mei Ling");
  });

  test("keeps the backend's expired mark", () => {
    expect(resultRow({ ...patron, expired: true }).expired).toBe(true);
  });
});

const masked: Failure = { kind: "internal", status: 500 };

describe("what the page shows after a search", () => {
  test("lists the patrons in the order of the answer, with no line about more", () => {
    const view = searchView({
      ok: true,
      data: { total: 2, patrons: [patron, { ...patron, id: "7" }] },
    });
    expect(view.kind === "found" && view.rows.map((row) => row.id)).toEqual([
      "42",
      "7",
    ]);
    expect(view.kind === "found" && view.moreLine).toBeUndefined();
  });

  test("says how many match when the answer holds only the first of them", () => {
    const patrons = Array.from({ length: 50 }, (_, index) => ({
      ...patron,
      id: String(index + 1),
    }));
    const view = searchView({ ok: true, data: { total: 137, patrons } });
    expect(view.kind === "found" && view.moreLine).toBe(
      "Showing the first 50 of 137 patrons. Type more to narrow the search.",
    );
  });

  test("shows no row when no patron matches", () => {
    expect(searchView({ ok: true, data: { total: 0, patrons: [] } })).toEqual({
      kind: "found",
      rows: [],
    });
  });

  test("shows a 400 answer below the box, without Try again", () => {
    const failure = problem(
      400,
      "Invalid search",
      "Type from 1 to 100 characters.",
    );
    expect(searchView({ ok: false, failure })).toEqual({
      kind: "invalid",
      failure,
    });
  });

  test.each([
    ["a masked server failure", masked],
    ["no answer", noAnswer],
    ["a refusal", problem(403, "Request refused", "Not allowed.")],
  ])("shows %s with Try again", (_, failure) => {
    expect(searchView({ ok: false, failure })).toEqual({
      kind: "failed",
      failure,
    });
  });

  test("a success that is not a search result counts as no answer", async () => {
    const outcome = await settle(
      () =>
        Promise.resolve({
          data: { total: 1, patrons: [{ ...patron, expired: "no" }] },
          response: new Response(null, { status: 200 }),
        }),
      isPatronSearchResult,
    );
    expect(searchView(outcome)).toEqual({ kind: "failed", failure: noAnswer });
  });
});

describe("Back to the page", () => {
  test("shows the last search again only on the history entry where it was made", () => {
    const view = searchView({ ok: true, data: { total: 0, patrons: [] } });
    rememberSearch({ entry: "first", text: "tan mei", view });

    expect(rememberedSearch("first")).toEqual({
      entry: "first",
      text: "tan mei",
      view,
    });
    expect(rememberedSearch("other")).toBeUndefined();
  });
});
