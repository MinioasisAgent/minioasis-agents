import { createElement, type FunctionComponent, type ReactNode } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter, Route, Routes } from "react-router";
import { expect, test } from "vitest";
import { noAnswer } from "@/api/failure";
import { Dialog } from "@/components/ui/dialog";
import {
  fillInFieldsReason,
  noChangesReason,
  type Problems,
} from "@/lib/saveButton";
import {
  emptyForm,
  formOrder,
  patronFormProblems,
  type PatronField,
} from "@/patrons/addPatronForm";
import type { PatronType } from "@/patrons/answers";
import {
  AddPatronTypeForm,
  ChangePatronTypeForm,
} from "@/patronTypes/PatronTypeForms";
import { PatronFields } from "@/patrons/PatronForm";
import { emptySearchQuery } from "@/lib/searchQuery";
import { patronsMemory, patronsView } from "@/patrons/patronsList";
import {
  AddPatronContent,
  AddPatronPage,
  addPatronKind,
} from "./AddPatronPage";
import { PatronsPage } from "./PatronsPage";
import { expectOnlySaveDisabled } from "@/test/saveButtonHtml";
import { PatronTypesPage, PatronTypesTable } from "./PatronTypesPage";

/**
 * The HTML that a page draws before any answer arrives. The server renderer
 * runs no effect, so no load starts: this is the page's first render.
 */
function firstRender(path: string, pattern: string, page: FunctionComponent) {
  return renderToStaticMarkup(
    createElement(
      MemoryRouter,
      { initialEntries: [path] },
      createElement(
        Routes,
        null,
        createElement(Route, { path: pattern, element: createElement(page) }),
      ),
    ),
  );
}

/** The opening tag of each element named `tag`. */
const openingTags = (html: string, tag: string) =>
  html.match(new RegExp(`<${tag}\\b[^>]*>`, "g")) ?? [];

/** The opening tag of the button whose text is `text`. */
const button = (html: string, text: string) =>
  new RegExp(`(<button\\b[^>]*>)${text}</button>`).exec(html)?.[1] ?? "";

const readOnly = (tag: string) => /\sreadOnly[=\s>]/.test(tag);

const disabled = (tag: string) => /\sdisabled[=\s>]/.test(tag);

/** No control of the page is disabled or greyed out. */
function expectNothingDisabled(html: string) {
  expect(html).not.toMatch(/\sdisabled[=\s>]/);
  expect(html).not.toMatch(/aria-disabled="true"|\sdata-disabled[=\s>]/);
}

test("the add patron page draws the whole form at once, with only its button disabled, before the lists arrive", () => {
  const html = firstRender("/patrons/new", "/patrons/new", AddPatronPage);

  expect(html).not.toContain("Loading");
  expect(html).toContain("First name");
  // Patron type, Group, State, and Country (brief 024, steps 6 and 7).
  const selects = openingTags(html, "select");
  expect(selects).toHaveLength(4);
  // Until the lists arrive, each holds only its placeholder (brief 005, step 5).
  for (const field of ["patronTypeId", "groupId"]) {
    const select =
      new RegExp(`data-patron-field="${field}".*?</select>`).exec(html)?.[0] ??
      "";
    expect(openingTags(select, "option")).toHaveLength(1);
  }
  expect(html).not.toContain("Enrolment fee");
  expectOnlySaveDisabled(html, "Add patron", fillInFieldsReason);
  // No field is read-only, and no field shows a message before staff change it.
  expect(openingTags(html, "input").some(readOnly)).toBe(false);
  expect(html).not.toContain('aria-invalid="true"');
  expect(html).not.toContain("This field is required.");
});

test("when the lists fail to load, the add patron form stays, with the failure and Try again above it", () => {
  const html = renderToStaticMarkup(
    createElement(
      MemoryRouter,
      null,
      createElement(AddPatronContent, {
        lists: { kind: "failed", failure: noAnswer },
        onTryAgain: () => undefined,
      }),
    ),
  );

  expect(html.indexOf(">Try again</button>")).toBeGreaterThan(-1);
  expect(html.indexOf(">Try again</button>")).toBeLessThan(
    html.indexOf("<form"),
  );
  expect(html).toContain("First name");
  expectOnlySaveDisabled(html, "Add patron", fillInFieldsReason);
});

test("the patron types page draws its button and table headings at once, with no row, and nothing disabled", () => {
  const html = firstRender("/patron-types", "/patron-types", PatronTypesPage);

  expect(html).not.toContain("Loading");
  expect(html).not.toContain("No patron types yet.");
  expect(html).toContain("Book limit");
  expect(html).not.toContain(">Change</button>");
  expect(button(html, "Add patron type")).not.toBe("");
  expectNothingDisabled(html);
});

const adult: PatronType = {
  id: "ADULT",
  name: "Adult",
  enrolmentFee: 10,
  membershipMonths: 12,
  bookLimit: 5,
  loanDays: 14,
  renewals: 2,
  renewalDays: 14,
  finePerDay: 0.2,
  reservationsAllowed: 5,
  pickupDays: 3,
};

test("the Change button of each row is never disabled, also while the list loads again", () => {
  const html = renderToStaticMarkup(
    createElement(PatronTypesTable, {
      types: [adult, { ...adult, id: "CHILD", name: "Child" }],
      onChange: () => undefined,
    }),
  );

  const changes = html.match(/<button\b[^>]*>Change<\/button>/g) ?? [];
  expect(changes).toHaveLength(2);
  expectNothingDisabled(html);
});

function addPatronFields(sending: boolean, problems: Problems<PatronField>) {
  return renderToStaticMarkup(
    createElement(PatronFields, {
      kind: addPatronKind,
      values: emptyForm("2026-12-08"),
      problems,
      invalidField: undefined,
      blockedReason: undefined,
      sending,
      patronTypes: [adult],
      groups: [{ id: "FAMILY", name: "Family" }],
      onChange: () => undefined,
      register: () => () => undefined,
    }),
  );
}

/** The opening tag of each field control: input, select, textarea, and the gender group. */
const controls = (html: string) => [
  ...openingTags(html, "input"),
  ...openingTags(html, "select"),
  ...openingTags(html, "textarea"),
  ...openingTags(html, "div").filter((tag) =>
    tag.includes('role="radiogroup"'),
  ),
];

test("every message shows directly below its field, all at once, and marks the field as invalid", () => {
  const problems = patronFormProblems({
    ...emptyForm("2026-12-08"),
    ic: "!",
    email: "mei@",
    note: "<b>",
  });
  const html = addPatronFields(false, problems);

  const messages = [
    ...html.matchAll(
      /<p id="([^"]+)" class="[^"]*text-destructive[^"]*">([^<]*)<\/p>/g,
    ),
  ];
  // In the order of the form, each field's own message.
  expect(
    messages.map(([, id = "", text = ""]) => [
      id.split("-").at(-2),
      text.replaceAll("&lt;", "<").replaceAll("&gt;", ">"),
    ]),
  ).toEqual(
    formOrder
      .filter((field) => problems[field] !== undefined)
      .map((field) => [field, problems[field]]),
  );
  for (const [, id = ""] of messages) {
    const control = controls(html).find((tag) =>
      new RegExp(`aria-describedby="[^"]*\\b${id}\\b`).test(tag),
    );
    expect(control).toMatch(/aria-invalid="true"/);
    // Directly below: no other field begins between the control and its message.
    const between = html.slice(
      html.indexOf(control ?? "") + (control ?? "").length,
      html.indexOf(`<p id="${id}"`),
    );
    expect(between).not.toMatch(/data-patron-field=|<fieldset/);
  }
  expectNothingDisabled(html);
});

test("while the add waits for its answer, every field is read-only with its normal look, and the button is not disabled", () => {
  const html = addPatronFields(true, {});

  const textControls = [
    ...openingTags(html, "input").filter(
      (tag) =>
        !tag.includes('type="radio"') && !tag.includes('aria-hidden="true"'),
    ),
    ...openingTags(html, "textarea"),
  ];
  // Twelve text and date fields and Note; State and Country are lists.
  expect(textControls.length).toBeGreaterThanOrEqual(13);
  expect(textControls.every(readOnly)).toBe(true);
  expect(
    openingTags(html, "select").every((tag) =>
      tag.includes('aria-readonly="true"'),
    ),
  ).toBe(true);
  expect(html).toMatch(/role="radiogroup"[^>]*aria-readonly="true"/);
  expect(html).toContain("Adding the patron…");
  expect(button(html, "Add patron")).not.toBe("");
  expectNothingDisabled(html);
});

test("before staff choose Add patron, the form is not read-only and says nothing", () => {
  const html = addPatronFields(false, {});

  expect(controls(html).some(readOnly)).toBe(false);
  expect(html).not.toContain("aria-readonly");
  expect(html).not.toContain("Adding the patron…");
});

test("Add patron names the dates and address lines as brief 024 does, and starts with State — and Country Malaysia (steps 4 to 7)", () => {
  const html = addPatronFields(false, {});

  const labels = [...html.matchAll(/<label\b[^>]*>([^<]*)</g)].map(
    (match) => match[1],
  );
  expect(labels).toEqual(
    expect.arrayContaining([
      "Registration date",
      "Expiration date",
      "Address 1",
      "Address 2",
      "State",
      "Country",
    ]),
  );
  expect(html).not.toMatch(/Date enrolled|Expiry date|<legend|<fieldset/);
  const chosen = (field: string) =>
    new RegExp(
      `data-patron-field="${field}".*?<option\\b[^>]*selected=""[^>]*>([^<]*)<`,
    ).exec(html)?.[1];
  expect(chosen("state")).toBe("—");
  expect(chosen("country")).toBe("Malaysia");
});

/**
 * The form's dialog parts need the dialog's root; the root alone draws them in
 * place, without the portal that the page uses.
 */
function inDialog(form: ReactNode) {
  return renderToStaticMarkup(createElement(Dialog, { open: true }, form));
}

const handlers = (busy: boolean) => ({
  busy,
  onBusyChange: () => undefined,
  onSent: () => undefined,
  onSaved: () => undefined,
});

const changeForm = (busy: boolean) =>
  inDialog(
    createElement(ChangePatronTypeForm, { type: adult, ...handlers(busy) }),
  );

test("while the patron type form waits for its answer, it says Saving…, and its fields are read-only", () => {
  const html = changeForm(true);

  expect(html).toContain("Saving…");
  const inputs = openingTags(html, "input");
  expect(inputs).toHaveLength(7);
  expect(inputs.every(readOnly)).toBe(true);
  expect(button(html, "Close")).not.toBe("");
  expect(inputs.some(disabled)).toBe(false);
});

test("the Change patron type form opens with Save disabled, because nothing has changed", () => {
  const html = changeForm(false);

  expectOnlySaveDisabled(html, "Save", noChangesReason);
  expect(html).not.toMatch(/\sdata-changed=/);
});

test("the empty Add patron type form is not read-only, shows no message, and its Add button is disabled", () => {
  const html = inDialog(createElement(AddPatronTypeForm, handlers(false)));

  expect(html).not.toContain("Saving…");
  const inputs = openingTags(html, "input");
  expect(inputs).toHaveLength(10);
  expect(inputs.some(readOnly)).toBe(false);
  expect(html).not.toContain("This field is required.");
  expect(html).not.toContain('aria-invalid="true"');
  expectOnlySaveDisabled(html, "Add", fillInFieldsReason);
});

test("the patrons list draws the field, Add patron, and the table's headings at once, with no row", () => {
  const html = firstRender("/patrons", "/patrons", PatronsPage);

  expect(html).not.toContain("Loading");
  expect(html).toContain(">Patrons</h1>");
  expect(html).toMatch(/<a[^>]*href="\/patrons\/new"[^>]*>.*Add patron<\/a>/);
  expect(html).toContain("Card number, name, IC or mobile");
  expect(openingTags(html, "input")[0]).toMatch(/autofocus/i);
  expect(html).toMatch(/<th\b[^>]*>Name, gender and IC</);
  expect(openingTags(html, "tbody")).toHaveLength(1);
  expect(html).not.toContain("<td");
  expect(html).not.toContain("Total:");
  expectNothingDisabled(html);
});

test("Back to the patrons list shows the same text, page, and rows, and the name opens the patron", () => {
  const view = patronsView(
    { text: "tan", page: 2, pageSize: 20 },
    {
      ok: true,
      data: {
        total: 41,
        patrons: [
          {
            id: "42",
            cardNumber: "123",
            firstName: "Mei Ling",
            lastName: "Tan",
            chineseName: null,
            ic: "900101-01-1234",
            mobile: null,
            patronTypeName: "Adult",
            expiryDate: "2025-01-31",
            expired: true,
            gender: "female",
            dateEnrolled: "2024-01-31",
            note: "A very long note about this patron.",
          },
        ],
      },
    },
  );
  patronsMemory.remember({
    entry: "back",
    query: {
      ...emptySearchQuery,
      text: "tan",
      applied: { text: "tan", form: undefined, page: 2 },
    },
    list: view.kind === "list" ? view.list : undefined,
  });
  const html = renderToStaticMarkup(
    createElement(
      MemoryRouter,
      { initialEntries: [{ pathname: "/patrons", key: "back" }] },
      createElement(
        Routes,
        null,
        createElement(Route, {
          path: "/patrons",
          element: createElement(PatronsPage),
        }),
      ),
    ),
  );

  expect(html).toContain('value="tan"');
  expect(html).toContain("Total: 41 patrons");
  expect(html).toContain("In name order.");
  expect(html).toContain('href="/patrons/42"');
  // The row is the 21st of the list, on page 2 of 3.
  expect(html).toMatch(/>21<\/td>/);
  expect(html).toContain("Showing 21 to 21 of 41. Page 2 of 3.");
  expect(html).toContain("Female · 900101-01-1234");
  expect(html).toContain("2024-01-31 to 2025-01-31");
  // The cell holds the whole note, which the browser cuts with "…" and the
  // table shows whole on hover (brief 020, step 9).
  expect(html).toMatch(
    /<td\b[^>]*text-ellipsis[^>]*>A very long note about this patron.<\/td>/,
  );
  // Nothing covers the row, so the note is under the pointer and the row's
  // text can be selected.
  expect(html).not.toMatch(/\safter:|\sbefore:/);
  expect(html).toContain(">Expired</span>");
  // Every cell of an expired patron's row is light red.
  expect(
    openingTags(html, "tr").filter((tag) => tag.includes("bg-destructive/10")),
  ).toHaveLength(1);
  expect(button(html, "Previous")).not.toMatch(/\sdisabled[=\s>]/);
  expect(button(html, "Next")).not.toMatch(/\sdisabled[=\s>]/);

  // A new visit to the page starts empty.
  expect(firstRender("/patrons", "/patrons", PatronsPage)).not.toContain(
    'value="tan"',
  );
});

test("each history entry of the patrons list gets its own page, so that choosing it again in the sidebar starts empty", () => {
  // The test environment has no DOM to click in, so this reads the element the
  // page returns: a page keyed on the history entry is mounted afresh, with an
  // empty box, whenever the entry changes at the same address.
  const keys: (string | null)[] = [];
  function Probe() {
    const element = PatronsPage();
    keys.push(element.key);
    return element;
  }
  const html = renderToStaticMarkup(
    createElement(
      MemoryRouter,
      { initialEntries: [{ pathname: "/patrons", key: "sidebar" }] },
      createElement(
        Routes,
        null,
        createElement(Route, {
          path: "/patrons",
          element: createElement(Probe),
        }),
      ),
    ),
  );

  expect(keys).toEqual(["sidebar"]);
  expect(html).toContain("Card number, name, IC or mobile");
});

/** The patrons page, shown again with a remembered list of no patrons for `text`. */
function emptyPatronsList(text: string) {
  const entry = `empty-${text}`;
  const view = patronsView(
    { text, page: 1, pageSize: 20 },
    { ok: true, data: { total: 0, patrons: [] } },
  );
  patronsMemory.remember({
    entry,
    query: {
      ...emptySearchQuery,
      text,
      applied: { text, form: undefined, page: 1 },
    },
    list: view.kind === "list" ? view.list : undefined,
  });
  return renderToStaticMarkup(
    createElement(
      MemoryRouter,
      { initialEntries: [{ pathname: "/patrons", key: entry }] },
      createElement(
        Routes,
        null,
        createElement(Route, {
          path: "/patrons",
          element: createElement(PatronsPage),
        }),
      ),
    ),
  );
}

test("a search that matches no patron and a library without patrons show different messages in place of the table (step 6)", () => {
  const noMatch = emptyPatronsList("zzz");
  expect(noMatch).toContain("No patron matches this search.");
  expect(noMatch).not.toContain("No patrons yet.");
  expect(noMatch).not.toContain("<table");

  const noPatrons = emptyPatronsList("");
  expect(noPatrons).toContain("No patrons yet.");
  expect(noPatrons).not.toContain("No patron matches this search.");
  expect(noPatrons).not.toContain("<table");
});

test("Back to the patrons list shows the same advanced search: its form, values, total, and order (brief 025, steps 5 and 8)", () => {
  const form = { addressLine1: "Jalan Ipoh", dateEnrolledFrom: "2026-01-01" };
  const view = patronsView(
    { text: "", form, page: 1, pageSize: 20 },
    { ok: true, data: { total: 3, patrons: [] } },
  );
  patronsMemory.remember({
    entry: "advanced",
    query: {
      text: "",
      advancedOpen: true,
      form,
      applied: { text: "", form, page: 1 },
    },
    list: view.kind === "list" ? view.list : undefined,
  });
  const html = renderToStaticMarkup(
    createElement(
      MemoryRouter,
      { initialEntries: [{ pathname: "/patrons", key: "advanced" }] },
      createElement(
        Routes,
        null,
        createElement(Route, {
          path: "/patrons",
          element: createElement(PatronsPage),
        }),
      ),
    ),
  );

  expect(html).not.toContain("Card number, name, IC or mobile");
  expect(html).toContain(">Address 1</label>");
  expect(html).toContain('value="Jalan Ipoh"');
  expect(html).toContain('value="2026-01-01"');
  expect(html).toMatch(/<button[^>]*>Simple search<\/button>/);
  expect(html).toContain("Total: 3 patrons");
  expect(html).toContain("In name order.");
});
