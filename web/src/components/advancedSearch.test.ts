import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, test } from "vitest";
import type { Failure } from "@/api/failure";
import { listMemory } from "@/lib/searchList";
import {
  emptySearchQuery,
  nextSearchQuery,
  type AdvancedForm,
  type SearchQueryEvent,
} from "@/lib/searchQuery";
import { patronSearchRequest, patronBoxes } from "@/patrons/patronSearch";
import { orderLine, patronsView } from "@/patrons/patronsList";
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
        form: {
          dateAddedFrom: "2026-01-01",
          issn: "0376-4583",
          copyStatus: "",
        },
        page: 1,
        pageSize: 50,
      }),
    ).toEqual({
      text: "",
      page: 1,
      pageSize: 50,
      // Brief 048, part 2, step 5: the ISSN box is sent as advanced.issn.
      advanced: { dateAddedFrom: "2026-01-01", issn: "0376-4583" },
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
      "Gender",
      "Registration date",
      "Expiration date",
      // Brief 042, part 2, step 1.
      "Terminated",
    ]);
  });

  test("Patron type offers the list of Add patron, and Gender offers Male and Female", () => {
    const boxes = patronBoxes({
      patronTypes: [{ id: "AD", name: "Adult" }] as never,
    });
    const choices = (box: string) =>
      boxes.find((entry) => entry.kind === "list" && entry.box === box);

    expect(choices("patronTypeId")).toMatchObject({
      choices: [{ id: "AD", name: "Adult" }],
    });
    expect(choices("gender")).toMatchObject({
      choices: [
        { id: "male", name: "Male" },
        { id: "female", name: "Female" },
      ],
    });
  });

  test("the titles' boxes carry the labels of the title's page, and Copy status offers five statuses", () => {
    const boxes = titleBoxes({
      materialTypes: [{ id: "BK", name: "Book" }],
      languages: [],
    });

    expect(labels(boxes)).toEqual([
      "Title",
      "Author",
      "ISBN",
      // Brief 048, part 2, step 5.
      "ISSN",
      "Publisher",
      // Brief 032, part 2, step 8.
      "Series",
      "Tag",
      // Brief 050, part 2, step 3.
      "Language",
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
    // Material type and Language offer only the empty choice until their
    // lists arrive.
    expect(html).toMatch(/-materialTypeId"><option[^>]*>—<\/option><\/select>/);
    expect(html).toMatch(/-languageId"><option[^>]*>Any<\/option><\/select>/);
  });
});

describe("the checkbox Terminated (brief 042, part 2)", () => {
  const tick: SearchQueryEvent = {
    kind: "box-changed",
    box: "terminated",
    value: "true",
  };
  const untick: SearchQueryEvent = { ...tick, value: "" };
  const run = (events: SearchQueryEvent[]) =>
    events.reduce(nextSearchQuery, emptySearchQuery);
  const request = (form: AdvancedForm, page = 1) =>
    patronSearchRequest({ text: "", form, page, pageSize: 20 });
  const renderForm = (form: AdvancedForm) =>
    renderToStaticMarkup(
      createElement(AdvancedSearchForm, {
        boxes: patronBoxes(undefined),
        form,
        refusal: undefined,
        listsFailure: undefined,
        onListsTryAgain: () => undefined,
        onBoxChange: () => undefined,
        onSearch: () => undefined,
        onClear: () => undefined,
        onSimpleSearch: () => undefined,
      }),
    );
  const checkbox =
    /<label[^>]*><input type="checkbox"[^>]*\/>Terminated<\/label>/;
  const tickedBox =
    /<label[^>]*><input type="checkbox"[^>]*checked=""[^>]*\/>Terminated<\/label>/;

  test("is not ticked when the form opens (step 1)", () => {
    const html = renderForm(run([{ kind: "advanced-opened" }]).form);

    expect(html).toMatch(checkbox);
    expect(html).not.toMatch(tickedBox);
  });

  test("ticked, it is sent as true with the other filled boxes (step 2)", () => {
    const searched = run([
      { kind: "advanced-opened" },
      tick,
      { kind: "box-changed", box: "city", value: " Ipoh " },
      { kind: "submitted" },
    ]);

    expect(request(searched.applied.form ?? {}).advanced).toEqual({
      city: "Ipoh",
      terminated: true,
    });
  });

  test("unticked, it adds no condition (step 3)", () => {
    const searched = run([
      { kind: "advanced-opened" },
      tick,
      { kind: "box-changed", box: "city", value: "Ipoh" },
      untick,
      { kind: "submitted" },
    ]);

    expect(request(searched.applied.form ?? {}).advanced).toEqual({
      city: "Ipoh",
    });
    expect(request({}).advanced).toEqual({});
  });

  test("a search with only the tick is a search for something, in name order (rule 2)", () => {
    const form = run([{ kind: "advanced-opened" }, tick, { kind: "submitted" }])
      .applied.form;

    expect(request(form ?? {}).advanced).toEqual({ terminated: true });
    expect(orderLine({ text: "", form, page: 1, pageSize: 20 })).toMatch(
      /^In name order\./,
    );
  });

  test("Clear removes the tick with the other boxes (step 3)", () => {
    const cleared = run([
      { kind: "advanced-opened" },
      tick,
      { kind: "box-changed", box: "city", value: "Ipoh" },
      { kind: "submitted" },
      { kind: "cleared" },
    ]);

    expect(cleared.form).toEqual({});
    expect(request(cleared.applied.form ?? {}).advanced).toEqual({});
    expect(renderForm(cleared.form)).not.toMatch(tickedBox);
  });

  test("Back from a patron's page shows the same tick and the same page (step 4)", () => {
    const memory = listMemory<never>();
    const query = run([
      { kind: "advanced-opened" },
      tick,
      { kind: "submitted" },
      { kind: "page", page: 2 },
    ]);
    memory.remember({ entry: "first", query, list: undefined });

    const recalled = memory.recall("first")?.query;
    expect(recalled).toEqual(query);
    expect(renderForm(recalled?.form ?? {})).toMatch(tickedBox);
    expect(
      request(recalled?.applied.form ?? {}, recalled?.applied.page),
    ).toMatchObject({ page: 2, advanced: { terminated: true } });
  });
});

describe("the box Language (brief 050, part 2, step 3)", () => {
  const languages = [
    { id: "chi", name: "Chinese" },
    { id: "eng", name: "English" },
    { id: "may", name: "Malay" },
  ];
  const run = (events: SearchQueryEvent[]) =>
    events.reduce(nextSearchQuery, emptySearchQuery);
  const request = (form: AdvancedForm) =>
    titleSearchRequest({ text: "", form, page: 1, pageSize: 20 });
  const renderForm = (form: AdvancedForm) =>
    renderToStaticMarkup(
      createElement(AdvancedSearchForm, {
        boxes: titleBoxes({ materialTypes: [], languages }),
        form,
        refusal: undefined,
        listsFailure: undefined,
        onListsTryAgain: () => undefined,
        onBoxChange: () => undefined,
        onSearch: () => undefined,
        onClear: () => undefined,
        onSimpleSearch: () => undefined,
      }),
    );
  const choose = (id: string): SearchQueryEvent => ({
    kind: "box-changed",
    box: "languageId",
    value: id,
  });

  test("offers Any, then the languages of listLanguages in the backend's order", () => {
    const reversed = [...languages].reverse();
    const box = titleBoxes({ materialTypes: [], languages: reversed }).find(
      (entry) => entry.label === "Language",
    );

    expect(box).toMatchObject({ box: "languageId", choices: reversed });
    expect(renderForm({})).toMatch(
      /-languageId"><option[^>]*value="" selected="">Any<\/option><option[^>]*value="chi">Chinese<\/option><option[^>]*value="eng">English<\/option><option[^>]*value="may">Malay<\/option><\/select>/,
    );
  });

  test("a chosen language is sent as languageId with the other filled boxes", () => {
    const searched = run([
      { kind: "advanced-opened" },
      choose("may"),
      { kind: "box-changed", box: "title", value: "potter" },
      { kind: "submitted" },
    ]);

    expect(request(searched.applied.form ?? {}).advanced).toEqual({
      title: "potter",
      languageId: "may",
    });
  });

  test("Any sends no language, which the contract reads as not filled", () => {
    const searched = run([
      { kind: "advanced-opened" },
      choose("chi"),
      choose(""),
      { kind: "submitted" },
    ]);

    expect(request(searched.applied.form ?? {}).advanced).toEqual({});
  });

  test("Clear sets Language back to Any", () => {
    const cleared = run([
      { kind: "advanced-opened" },
      choose("eng"),
      { kind: "submitted" },
      { kind: "cleared" },
    ]);

    expect(request(cleared.applied.form ?? {}).advanced).toEqual({});
    expect(renderForm(cleared.form)).toMatch(
      /-languageId"><option[^>]*value="" selected="">Any<\/option>/,
    );
  });
});
