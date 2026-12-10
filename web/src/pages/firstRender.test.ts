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
import { rememberSearch, searchView } from "@/patrons/patronSearch";
import {
  AddPatronContent,
  AddPatronPage,
  addPatronKind,
} from "./AddPatronPage";
import { FindPatronPage } from "./FindPatronPage";
import { PatronPage } from "./PatronPage";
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
  const selects = openingTags(html, "select");
  expect(selects).toHaveLength(2);
  // Until the lists arrive, each holds only its placeholder (brief 005, step 5).
  expect(openingTags(html, "option")).toHaveLength(2);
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

test("the patron page draws its heading and every label at once, with no value", () => {
  const html = firstRender("/patrons/42", "/patrons/:id", PatronPage);

  expect(html).not.toContain("Loading");
  expect(html).toContain(">Patron</h1>");
  expect(openingTags(html, "dt")).toHaveLength(14);
  expect(openingTags(html, "dd").length).toBe(14);
  expect(html).not.toMatch(/<dd\b[^>]*>[^<]/);
});

test("the patron page draws Check out and Books on loan at once, with nothing disabled", () => {
  const html = firstRender("/patrons/42", "/patrons/:id", PatronPage);

  // Brief 007, part 2, steps 1, 2, and 8.
  expect(html).toContain(">Check out</h2>");
  expect(html).toMatch(/<label\b[^>]*>Barcode<\/label>/);
  expect(openingTags(html, "input").some((tag) => /autofocus/i.test(tag))).toBe(
    true,
  );
  expect(button(html, "Check out")).not.toBe("");
  expect(html).toContain(">Books on loan</h2>");
  for (const heading of [
    "#",
    "Title",
    "Barcode",
    "Checkout date",
    "Due date",
    "State",
  ]) {
    expect(html).toMatch(new RegExp(`<th\\b[^>]*>${heading}</th>`));
  }
  expect(html).not.toContain("No books on loan.");
  expect(html).not.toContain("Loading");
  expectNothingDisabled(html);
  expect(openingTags(html, "input").some(readOnly)).toBe(false);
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
      changed: new Set<PatronField>(),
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
  expect(textControls.length).toBeGreaterThanOrEqual(14);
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
  expect(inputs).toHaveLength(5);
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
  expect(inputs).toHaveLength(8);
  expect(inputs.some(readOnly)).toBe(false);
  expect(html).not.toContain("This field is required.");
  expect(html).not.toContain('aria-invalid="true"');
  expectOnlySaveDisabled(html, "Add", fillInFieldsReason);
});

test("the find patron page draws the box and an enabled Search button at once, with no result", () => {
  const html = firstRender("/patrons", "/patrons", FindPatronPage);

  expect(html).not.toContain("Loading");
  expect(html).toContain("Card number, name, IC, or mobile");
  expect(button(html, "Search")).not.toBe("");
  expect(button(html, "Search")).not.toMatch(/\sdisabled[=\s>]/);
  expect(openingTags(html, "input")[0]).toMatch(/autofocus/i);
  expect(html).not.toContain("<table");
});

test("Back to the find patron page shows the same text and result, and a row opens the patron", () => {
  rememberSearch({
    entry: "back",
    text: "tan mei",
    view: searchView({
      ok: true,
      data: {
        total: 51,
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
          },
        ],
      },
    }),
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
          element: createElement(FindPatronPage),
        }),
      ),
    ),
  );

  expect(html).toContain('value="tan mei"');
  expect(html).toContain("Showing the first 1 of 51 patrons.");
  expect(html).toContain('href="/patrons/42"');
  expect(html).toContain(">0123<");
  expect(html).toMatch(/2025-01-31<span[^>]*>Expired<\/span>/);

  // A new visit to the page starts empty.
  expect(firstRender("/patrons", "/patrons", FindPatronPage)).not.toContain(
    "tan mei",
  );
});

test("each history entry of the find patron page gets its own page, so that choosing it again in the sidebar starts empty", () => {
  // The test environment has no DOM to click in, so this reads the element the
  // page returns: a page keyed on the history entry is mounted afresh, with an
  // empty box, whenever the entry changes at the same address.
  const keys: (string | null)[] = [];
  function Probe() {
    const element = FindPatronPage();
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
  expect(html).toContain("Card number, name, IC, or mobile");
});
