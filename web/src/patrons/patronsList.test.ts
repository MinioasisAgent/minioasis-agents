import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import { settle } from "@/api/settle";
import { isPatronSearchResult, type PatronSummary } from "./answers";
import { dash } from "./display";
import {
  nextPatronsList,
  orderLine,
  patronRow,
  patronsView,
  rememberPatrons,
  rememberedPatrons,
  totalText,
  typingDelayMs,
  type PatronsListState,
} from "./patronsList";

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
  gender: "female",
  dateEnrolled: "2026-12-05",
  note: "Prefers large print.",
};

const search = { text: "", page: 2, pageSize: 20 };

const problem = (status: number, title: string, detail?: string): Failure => ({
  kind: "problem",
  status,
  title,
  ...(detail === undefined ? {} : { detail }),
});

describe("a row of the table (step 4)", () => {
  test("shows every column as staff see it", () => {
    expect(patronRow(patron)).toEqual({
      id: "42",
      name: "Tan, Mei Ling 陈美玲",
      genderAndIc: "Female · 900101-01-1234",
      mobile: "012-345 6789",
      patronType: "Adult",
      membership: "2026-12-05 to 2027-12-04",
      note: "Prefers large print.",
      expired: false,
    });
  });

  test("shows a dash for each value that Koha does not hold", () => {
    const row = patronRow({
      ...patron,
      firstName: null,
      lastName: "",
      chineseName: null,
      ic: null,
      mobile: "",
      gender: null,
      dateEnrolled: null,
      expiryDate: null,
      note: null,
    });
    expect(row).toMatchObject({
      name: dash,
      genderAndIc: `${dash} · ${dash}`,
      mobile: dash,
      membership: `${dash} to ${dash}`,
      note: undefined,
    });
  });

  test("shows the parts of the name that Koha holds, without a stray comma", () => {
    expect(patronRow({ ...patron, firstName: null }).name).toBe("Tan 陈美玲");
    expect(patronRow({ ...patron, chineseName: null }).name).toBe(
      "Tan, Mei Ling",
    );
    expect(patronRow({ ...patron, lastName: null, chineseName: "" }).name).toBe(
      "Mei Ling",
    );
  });

  test("keeps the backend's expired mark, which makes the row red", () => {
    expect(patronRow({ ...patron, expired: true }).expired).toBe(true);
  });
});

describe("the lines beside the field (step 2)", () => {
  test("the total counts the patrons", () => {
    expect(totalText(1284)).toBe("Total: 1,284 patrons");
    expect(totalText(1)).toBe("Total: 1 patron");
    expect(totalText(0)).toBe("Total: 0 patrons");
  });

  test("an empty field lists every patron newest first; a text lists them in name order", () => {
    expect(orderLine("")).toBe(
      "Newest first. A red row is a patron whose membership has expired.",
    );
    expect(orderLine("  ")).toBe(
      "Newest first. A red row is a patron whose membership has expired.",
    );
    expect(orderLine("tan")).toBe(
      "In name order. A red row is a patron whose membership has expired.",
    );
  });
});

describe("what the list area shows after an answer", () => {
  test("one page of patrons, in the order of the answer, with the search it answers", () => {
    const view = patronsView(search, {
      ok: true,
      data: { total: 57, patrons: [patron, { ...patron, id: "7" }] },
    });
    expect(view.kind).toBe("list");
    if (view.kind === "list") {
      expect(view.list).toMatchObject({ ...search, total: 57 });
      expect(view.list.rows.map((row) => row.id)).toEqual(["42", "7"]);
    }
  });

  test("shows a 400 answer below the field, without Try again (step 7)", () => {
    const failure = problem(
      400,
      "Invalid search",
      "Type at most 100 characters.",
    );
    expect(patronsView(search, { ok: false, failure })).toEqual({
      kind: "invalid",
      failure,
    });
  });

  test.each<[string, Failure]>([
    ["a masked server failure", { kind: "internal", status: 503 }],
    ["no answer", noAnswer],
    ["a refusal", problem(403, "Request refused", "Not allowed.")],
  ])("shows %s with Try again (step 8)", (_, failure) => {
    expect(patronsView(search, { ok: false, failure })).toEqual({
      kind: "failed",
      failure,
    });
  });

  test("a success that is not a page of patrons counts as no answer", async () => {
    const outcome = await settle(
      () =>
        Promise.resolve({
          data: { total: 1, patrons: [{ ...patron, gender: "M" }] },
          response: new Response(null, { status: 200 }),
        }),
      isPatronSearchResult,
    );
    expect(patronsView(search, outcome)).toEqual({
      kind: "failed",
      failure: noAnswer,
    });
  });
});

describe("while a page loads", () => {
  const listed: PatronsListState = {
    view: patronsView(search, {
      ok: true,
      data: { total: 1, patrons: [patron] },
    }),
    loading: false,
  };

  test("the rows of the last page stay until the new page arrives", () => {
    expect(nextPatronsList(listed, { kind: "load-started" })).toEqual({
      view: listed.view,
      loading: true,
    });
  });

  test("a failure or a message below the field goes when the next request starts", () => {
    for (const failure of [noAnswer, problem(400, "Invalid search")]) {
      const failed = nextPatronsList(listed, {
        kind: "load-ended",
        search,
        outcome: { ok: false, failure },
      });
      expect(nextPatronsList(failed, { kind: "load-started" })).toEqual({
        view: { kind: "waiting" },
        loading: true,
      });
    }
  });
});

describe("Back to the page (step 9)", () => {
  test("shows the last list again only on the history entry where it was shown", () => {
    const view = patronsView(search, {
      ok: true,
      data: { total: 0, patrons: [] },
    });
    const list = view.kind === "list" ? view.list : undefined;
    rememberPatrons({ entry: "first", text: "tan mei", list });

    expect(rememberedPatrons("first")).toEqual({
      entry: "first",
      text: "tan mei",
      list,
    });
    expect(rememberedPatrons("other")).toBeUndefined();
  });
});

test("the page asks for the list 300 milliseconds after the last key (step 3)", () => {
  // The tests run without a DOM, so they cannot type into the page; the page
  // waits exactly this long before it asks.
  expect(typingDelayMs).toBe(300);
});
