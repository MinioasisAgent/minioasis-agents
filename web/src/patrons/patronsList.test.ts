import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import { settle } from "@/api/settle";
import { isPatronSearchResult, type PatronSummary } from "./answers";
import { dash } from "./display";
import { orderLine, patronRow, patronsView, totalText } from "./patronsList";

const patron: PatronSummary = {
  state: "active",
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
      state: "active",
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

  test("keeps the backend's state, which colours the row (brief 030, step 6)", () => {
    expect(patronRow({ ...patron, state: "suspended" }).state).toBe(
      "suspended",
    );
    expect(patronRow({ ...patron, state: "terminated" }).state).toBe(
      "terminated",
    );
  });
});

describe("the lines beside the field (step 2)", () => {
  test("the total counts the patrons", () => {
    expect(totalText(1284)).toBe("Total: 1,284 patrons");
    expect(totalText(1)).toBe("Total: 1 patron");
    expect(totalText(0)).toBe("Total: 0 patrons");
  });

  test("an empty field lists every patron newest first; a text lists them in name order", () => {
    expect(orderLine({ text: "", page: 1, pageSize: 20 })).toBe(
      "Newest first. A yellow row is a suspended patron. A red row is a terminated patron.",
    );
    expect(orderLine({ text: "  ", page: 1, pageSize: 20 })).toBe(
      "Newest first. A yellow row is a suspended patron. A red row is a terminated patron.",
    );
    expect(orderLine({ text: "tan", page: 1, pageSize: 20 })).toBe(
      "In name order. A yellow row is a suspended patron. A red row is a terminated patron.",
    );
  });

  test("an advanced search lists the patrons in name order, and one with no box filled lists every patron newest first (brief 025, step 5)", () => {
    const advanced = (form: Record<string, string>) =>
      orderLine({ text: "", form, page: 1, pageSize: 20 });

    expect(advanced({ city: "Ipoh" })).toBe(
      "In name order. A yellow row is a suspended patron. A red row is a terminated patron.",
    );
    expect(advanced({ city: " ", gender: "" })).toBe(
      "Newest first. A yellow row is a suspended patron. A red row is a terminated patron.",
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

  test("a patron without a known state counts as no answer (brief 030)", async () => {
    const outcome = await settle(
      () =>
        Promise.resolve({
          data: { total: 1, patrons: [{ ...patron, state: "expired" }] },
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
