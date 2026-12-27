import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { PatronSummary } from "./answers";
import { dash } from "./display";
import { orderLine, patronRow, patronsView, totalText } from "./patronsList";

const patron: PatronSummary = {
  state: "active",
  id: "42",
  cardNumber: "123",
  firstName: "Mei Ling",
  lastName: "Tan",
  chineseName: "陈美玲",
  idNumber: "900101-01-1234",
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
      name: { link: "/patrons/42", text: "Tan, Mei Ling 陈美玲 (0123)" },
      portraitHeading: "Tan, Mei Ling 陈美玲",
      genderAndIdNumber: "Female · 900101-01-1234",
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
      cardNumber: null,
      firstName: null,
      lastName: "",
      chineseName: null,
      idNumber: null,
      mobile: "",
      gender: null,
      dateEnrolled: null,
      expiryDate: null,
      note: null,
    });
    expect(row).toMatchObject({
      // A dash is never a link (brief 052, rule 2).
      name: { link: undefined, text: dash },
      portraitHeading: dash,
      genderAndIdNumber: `${dash} · ${dash}`,
      mobile: dash,
      membership: `${dash} to ${dash}`,
      note: undefined,
    });
  });

  test("shows the parts of the name that Koha holds, without a stray comma", () => {
    const name = (changes: Partial<PatronSummary>) =>
      patronRow({ ...patron, cardNumber: null, ...changes }).name.text;
    expect(name({ firstName: null })).toBe("Tan 陈美玲");
    expect(name({ chineseName: null })).toBe("Tan, Mei Ling");
    expect(name({ lastName: null, chineseName: "" })).toBe("Mei Ling");
  });

  test("writes the card number with at least four digits after the name, and no brackets without one (brief 052, step 5, and rule 3)", () => {
    const name = (changes: Partial<PatronSummary>) =>
      patronRow({ ...patron, ...changes }).name;
    expect(name({})).toEqual({
      link: "/patrons/42",
      text: "Tan, Mei Ling 陈美玲 (0123)",
    });
    expect(name({ cardNumber: "12345" }).text).toBe(
      "Tan, Mei Ling 陈美玲 (12345)",
    );
    expect(name({ cardNumber: null }).text).toBe("Tan, Mei Ling 陈美玲");
    expect(name({ cardNumber: "" }).text).toBe("Tan, Mei Ling 陈美玲");
    // Without a name, the card number alone, which still opens the page.
    expect(
      name({ firstName: null, lastName: null, chineseName: null }),
    ).toEqual({ link: "/patrons/42", text: "0123" });
  });

  test("the enlarged portrait's heading is the patron's name without the card number, as on the patron's page (brief 018, part 2, step 10)", () => {
    const heading = (changes: Partial<PatronSummary>) =>
      patronRow({ ...patron, ...changes }).portraitHeading;
    expect(heading({})).toBe("Tan, Mei Ling 陈美玲");
    expect(heading({ chineseName: null })).toBe("Tan, Mei Ling");
    // Without a name, a dash, as on the patron's page; never the card number.
    expect(
      heading({ firstName: null, lastName: null, chineseName: null }),
    ).toBe(dash);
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
});
