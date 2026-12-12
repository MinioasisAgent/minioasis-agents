import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, test } from "vitest";
import type { Failure } from "@/api/failure";
import { patronSearchRequest, patronBoxes } from "@/patrons/patronSearch";
import { patronsView } from "@/patrons/patronsList";
import { titleSearchRequest, titleBoxes } from "@/titles/titleSearch";
import { titlesView } from "@/titles/titlesList";
import { AdvancedSearchForm, type AdvancedBox } from "./AdvancedSearchForm";

/** The advanced search of brief 025, part 2, steps 4 to 7. */

const labels = (boxes: AdvancedBox[]) => boxes.map((box) => box.label);

describe("the request (brief 025, part 3)", () => {
  test("a simple search sends its text and no advanced search", () => {
    const search = { text: "tan", page: 2, pageSize: 20 };

    expect(patronSearchRequest(search)).toEqual(search);
    expect(titleSearchRequest(search)).toEqual(search);
  });

  test("an advanced search sends its filled boxes, trimmed, and no text", () => {
    expect(
      patronSearchRequest({
        text: "",
        form: { city: " Ipoh ", lastName: "", gender: "female" },
        page: 1,
        pageSize: 20,
      }),
    ).toEqual({
      text: "",
      page: 1,
      pageSize: 20,
      advanced: { city: "Ipoh", gender: "female" },
    });
    expect(
      titleSearchRequest({
        text: "",
        form: { dateAddedFrom: "2026-01-01", copyStatus: "" },
        page: 1,
        pageSize: 50,
      }),
    ).toEqual({
      text: "",
      page: 1,
      pageSize: 50,
      advanced: { dateAddedFrom: "2026-01-01" },
    });
  });

  test("an advanced search with no filled box sends an empty one, which lists every record", () => {
    expect(
      titleSearchRequest({ text: "", form: {}, page: 1, pageSize: 20 }),
    ).toMatchObject({ text: "", advanced: {} });
  });
});

describe("the boxes (step 6)", () => {
  test("the patrons' boxes carry the labels of the patron's page, in the brief's order", () => {
    expect(labels(patronBoxes(undefined))).toEqual([
      "Card",
      "First name",
      "Last name",
      "Chinese name",
      "IC",
      "Mobile",
      "Email",
      "Address 1",
      "Address 2",
      "City",
      "State",
      "Postcode",
      "Country",
      "Note",
      "Patron type",
      "Group",
      "Gender",
      "Registration date",
      "Expiration date",
    ]);
  });

  test("Patron type and Group offer the lists of Add patron, and Gender offers Male and Female", () => {
    const boxes = patronBoxes({
      patronTypes: [{ id: "AD", name: "Adult" }] as never,
      groups: [{ id: "G1", name: "Staff family" }] as never,
    });
    const choices = (box: string) =>
      boxes.find((entry) => entry.kind === "list" && entry.box === box);

    expect(choices("patronTypeId")).toMatchObject({
      choices: [{ id: "AD", name: "Adult" }],
    });
    expect(choices("groupId")).toMatchObject({
      choices: [{ id: "G1", name: "Staff family" }],
    });
    expect(choices("gender")).toMatchObject({
      choices: [
        { id: "male", name: "Male" },
        { id: "female", name: "Female" },
      ],
    });
  });

  test("the titles' boxes carry the labels of the title's page, and Copy status offers five statuses", () => {
    const boxes = titleBoxes([{ id: "BK", name: "Book" }]);

    expect(labels(boxes)).toEqual([
      "Title",
      "Author",
      "ISBN",
      "Publisher",
      "Material type",
      "Date added",
      "Copy barcode",
      "Copy shelf mark",
      "Copy source",
      "Copy status",
    ]);
    expect(boxes.find((box) => box.label === "Copy status")).toMatchObject({
      choices: [
        { id: "checked_out", name: "Checked out" },
        { id: "lost", name: "Lost" },
        { id: "withdrawn", name: "Withdrawn" },
        { id: "damaged", name: "Damaged" },
        { id: "not_for_loan", name: "Not for loan" },
      ],
    });
  });
});

describe("a refusal and a failure (step 7)", () => {
  const search = {
    text: "",
    form: { dateEnrolledFrom: "2026-02-01", dateEnrolledTo: "2026-01-01" },
    page: 1,
    pageSize: 20,
  };
  const refusal = {
    kind: "problem",
    status: 400,
    title: "Invalid search",
    detail: "The first date must not be after the second.",
  } as const;

  test("a 'from' date after its 'to' date is shown below the form with its title and detail", () => {
    const view = patronsView(search, { ok: false, failure: refusal });
    expect(view).toEqual({ kind: "invalid", failure: refusal });

    const html = renderToStaticMarkup(
      createElement(AdvancedSearchForm, {
        boxes: patronBoxes(undefined),
        form: search.form,
        refusal: view.kind === "invalid" ? view.failure : undefined,
        listsFailure: undefined,
        onListsTryAgain: () => undefined,
        onBoxChange: () => undefined,
        onSearch: () => undefined,
        onClear: () => undefined,
        onSimpleSearch: () => undefined,
      }),
    );
    expect(html).toMatch(
      /<\/button><\/div><\/div><p[^>]*>.*Invalid search<\/span> The first date must not be after the second\.<\/p><\/form>/,
    );
    expect(html).toContain('value="2026-02-01"');
    expect(html).toContain('aria-label="Registration date from"');
    expect(html).toContain('aria-label="Registration date to"');
  });

  test("a server failure is shown with Try again, as for the simple search", () => {
    const failure: Failure = { kind: "internal", status: 502 };

    expect(titlesView(search, { ok: false, failure })).toEqual({
      kind: "failed",
      failure,
    });
  });

  test("a failure to load the lists is shown in the form with Try again, and the boxes stay", () => {
    const html = renderToStaticMarkup(
      createElement(AdvancedSearchForm, {
        boxes: titleBoxes(undefined),
        form: {},
        refusal: undefined,
        listsFailure: { kind: "internal", status: 503 },
        onListsTryAgain: () => undefined,
        onBoxChange: () => undefined,
        onSearch: () => undefined,
        onClear: () => undefined,
        onSimpleSearch: () => undefined,
      }),
    );

    expect(html).toMatch(/<button[^>]*>Try again<\/button>/);
    expect(html).toContain(">Copy barcode</label>");
    // Material type offers only the empty choice until its list arrives.
    expect(html).toMatch(/-materialTypeId"><option[^>]*>—<\/option><\/select>/);
  });
});
