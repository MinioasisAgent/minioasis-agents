import { createElement, type FunctionComponent, type ReactNode } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter, Route, Routes } from "react-router";
import { expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import { Dialog } from "@/components/ui/dialog";
import {
  fillInFieldsReason,
  noChangesReason,
  saveBlockedReason,
  type Problems,
} from "@/lib/saveButton";
import {
  emptyForm,
  formOrder,
  patronFormProblems,
  type PatronField,
  type PatronFormValues,
} from "@/patrons/addPatronForm";
import type { PatronType } from "@/patrons/answers";
import {
  AddPatronTypeForm,
  ChangePatronTypeForm,
} from "@/patronTypes/PatronTypeForms";
import { PatronFields, PatronForm, SaveFailure } from "@/patrons/PatronForm";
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

test("the add patron page draws the whole form at once, with only its button disabled, before the list arrives", () => {
  const html = firstRender("/patrons/new", "/patrons/new", AddPatronPage);

  expect(html).not.toContain("Loading");
  expect(html).toContain("First name");
  // Patron type, State, and Country (brief 024, steps 6 and 7, and brief
  // 028, step 5).
  const selects = openingTags(html, "select");
  expect(selects).toHaveLength(3);
  // Until the list arrives, it holds only its placeholder (brief 005, step 5).
  const select =
    /data-patron-field="patronTypeId".*?<\/select>/.exec(html)?.[0] ?? "";
  expect(openingTags(select, "option")).toHaveLength(1);
  expect(html).not.toContain("Enrolment fee");
  expect(html).not.toContain("Membership");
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
  deposit: null,
  id: "ADULT",
  name: "Adult",
  enrolmentFee: 10,
  membershipMonths: 12,
  bookLimit: 5,
  loanDays: 14,
  renewals: 2,
  renewalDays: 14,
  finePerDay: 0.2,
  fineCap: null,
  fineCapToSet: null,
  fineStopsAtPrice: true,
  fineStopsAtPriceToSet: true,
  reservationsAllowed: 5,
  pickupDays: 3,
  newMembershipEnd: "2027-12-11",
};
/** A type whose length in Koha is neither 1 month nor 1 year. */
const quarterly: PatronType = {
  ...adult,
  id: "QUARTER",
  name: "Quarterly",
  membershipMonths: 3,
  newMembershipEnd: null,
};
/** A type whose fine per day is Not set. */
const noFine: PatronType = {
  ...adult,
  id: "NOFINE",
  name: "No fine",
  membershipMonths: 1,
  newMembershipEnd: "2027-01-10",
  finePerDay: null,
};

test("the Membership column shows 1 month, 1 year, or Not usable (brief 028, step 2)", () => {
  const html = renderToStaticMarkup(
    createElement(PatronTypesTable, {
      types: [adult, noFine, quarterly],
      onChange: () => undefined,
    }),
  );

  const headings = [...html.matchAll(/<th\b[^>]*>([^<]*)</g)].map(
    (match) => match[1],
  );
  expect(headings).toContain("Membership");
  expect(html).not.toContain("Membership (months)");
  const rows = html.split("<tr").slice(2);
  expect(rows[0]).toContain(">1 year</td>");
  expect(rows[1]).toContain(">1 month</td>");
  expect(rows[2]).toContain(">Not usable</td>");
});

/** A type whose fine cap in Koha is up to date (brief 051). */
const capped: PatronType = {
  ...adult,
  id: "CAPPED",
  name: "Capped",
  deposit: 60,
  bookLimit: 3,
  fineCap: 20,
  fineCapToSet: 20,
  fineStopsAtPrice: false,
  fineStopsAtPriceToSet: false,
};

test("the Fine cap per book column follows Fine per day, and marks in yellow a cap or a price limit that is not up to date (brief 051, steps 1 and 2)", () => {
  const html = renderToStaticMarkup(
    createElement(PatronTypesTable, {
      types: [
        capped,
        { ...capped, id: "OLD", name: "Old", fineCap: null },
        { ...capped, id: "LOWER", name: "Lower", fineCap: 25 },
        { ...adult, fineCap: 20 },
        adult,
        { ...capped, id: "PRICE", name: "Price", fineStopsAtPrice: true },
        { ...adult, id: "NOPRICE", name: "No price", fineStopsAtPrice: false },
        {
          ...capped,
          id: "BOTH",
          name: "Both",
          fineCap: 25,
          fineStopsAtPrice: true,
        },
      ],
      onChange: () => undefined,
    }),
  );

  const headings = [...html.matchAll(/<th\b[^>]*>([^<]*)</g)].map(
    (match) => match[1],
  );
  expect(headings.indexOf("Fine cap per book")).toBe(
    headings.indexOf("Fine per day") + 1,
  );
  const cells = html
    .split("<tr")
    .slice(2)
    .map((row) => [...row.matchAll(/<td\b[^>]*>(.*?)<\/td>/g)][8]?.[1]);
  const line = (text: string) =>
    `<div class="truncate text-small text-warning">${text}</div>`;
  expect(cells).toEqual([
    '<div class="truncate">20.00</div>',
    `<div class="truncate">None</div>${line("Change and save to set 20.00")}`,
    `<div class="truncate">25.00</div>${line("Change and save to set 20.00")}`,
    `<div class="truncate">20.00</div>${line("Change and save to remove")}`,
    '<div class="truncate">None</div>',
    `<div class="truncate">20.00</div>${line("Change and save to stop fines at the cap")}`,
    `<div class="truncate">None</div>${line("Change and save to stop fines at the book&#x27;s price")}`,
    `<div class="truncate">25.00</div>${line("Change and save to set 20.00")}`,
  ]);
});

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

function addPatronFields(
  sending: boolean,
  problems: Problems<PatronField>,
  values: PatronFormValues = emptyForm(),
) {
  return renderToStaticMarkup(
    createElement(PatronFields, {
      kind: addPatronKind,
      values,
      problems,
      invalidField: undefined,
      blockedReason: saveBlockedReason({ kind: "add" }, problems),
      sending,
      patronTypes: [adult, quarterly],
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
  const problems = patronFormProblems(
    {
      ...emptyForm(),
      idNumber: "!",
      email: "mei@",
      note: "<b>",
    },
    [adult],
  );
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
  // Only Add patron is disabled, because the form has problems.
  expect(html.match(/\sdisabled[=\s>]/g)).toHaveLength(1);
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
  // Ten text fields and Note; Patron type, State, and Country are lists.
  expect(textControls).toHaveLength(11);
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

const searchForTheId =
  "The patron may have been added. Before you choose Add patron again, search for the ID in Patrons. If the patron is listed, the add worked: do not add again, and check the enrolment fee on the patron's Fines tab. If not, choose Add patron again.";

const addPatronFailure = (failure: Failure) =>
  renderToStaticMarkup(
    createElement(SaveFailure, {
      failure,
      afterServerFailure: addPatronKind.afterServerFailure,
    }),
  );

test("after a server failure or no usable answer to Add patron, the failure is followed by the line that says to search for the ID in Patrons (brief 054, part 2)", () => {
  for (const [failure, shown] of [
    [{ kind: "internal", status: 500 }, "Internal error"],
    [noAnswer, "No answer from Minioasis"],
  ] satisfies [Failure, string][]) {
    const html = addPatronFailure(failure);

    expect(html).toContain(shown);
    expect(html).toContain(searchForTheId.replaceAll("'", "&#x27;"));
  }
});

test("after Add patron is refused because another patron has the ID, the failure has no line about Patrons (brief 054, part 3)", () => {
  const html = addPatronFailure({
    kind: "problem",
    status: 409,
    title: "ID already registered",
    detail: "Another patron already has this ID.",
    code: "patrons.id_number_already_registered",
  });

  expect(html).toContain("ID already registered");
  expect(html).toContain("Another patron already has this ID.");
  expect(html).not.toContain("search for the ID in Patrons");
});

test("Add patron has no date and no group, names the address lines as brief 024 does, and starts with State — and Country Malaysia (brief 024, steps 4 to 7, and brief 028, step 5)", () => {
  const html = addPatronFields(false, {});

  const labels = [...html.matchAll(/<label\b[^>]*>([^<]*)</g)].map(
    (match) => match[1],
  );
  expect(labels).toEqual([
    "First name",
    "Last name",
    "Chinese name",
    "Patron type",
    // The labels of the two choices of Gender, which hold their buttons first.
    "",
    "",
    "ID",
    "Mobile",
    "Email",
    "Address 1",
    "Address 2",
    "City",
    "State",
    "Postcode",
    "Country",
    "Note",
  ]);
  expect(html).not.toContain('type="date"');
  expect(html).not.toMatch(/Group|<legend|<fieldset/);
  const chosen = (field: string) =>
    new RegExp(
      `data-patron-field="${field}".*?<option\\b[^>]*selected=""[^>]*>([^<]*)<`,
    ).exec(html)?.[1];
  expect(chosen("state")).toBe("—");
  expect(chosen("country")).toBe("Malaysia");
});

const filledPatron = (patronTypeId: string): PatronFormValues => ({
  ...emptyForm(),
  firstName: "Mei Ling",
  lastName: "Tan",
  patronTypeId,
  gender: "female",
  idNumber: "900101-01-1234",
  mobile: "012-345 6789",
});

/** The add patron form as it opens with `values`. */
function addPatronForm(values: PatronFormValues) {
  return renderToStaticMarkup(
    createElement(PatronForm, {
      kind: addPatronKind,
      initialValues: () => values,
      patronTypes: [adult, quarterly],
      save: () => Promise.resolve({ ok: true as const, data: undefined }),
      onSaved: () => undefined,
    }),
  );
}

test("a chosen patron type shows the membership from the backend's date, in the page's format, and then the enrolment fee (brief 028, step 5)", () => {
  const html = addPatronForm(filledPatron("ADULT"));

  expect(html).toContain(
    '<p class="text-body">Membership: from today to 2027-12-11 (1 year)</p><p class="text-body">Enrolment fee: 10.00</p>',
  );
  expect(disabled(button(html, "Add patron"))).toBe(false);
});

test("a patron type without a usable membership length says so and keeps Add patron disabled (brief 028, step 5)", () => {
  const values = filledPatron("QUARTER");
  const html = addPatronForm(values);

  expect(html).not.toContain("Membership:");
  expect(html).toContain("Enrolment fee: 10.00");
  expectOnlySaveDisabled(html, "Add patron", fillInFieldsReason);

  // Once staff have chosen the type, its line shows below the list.
  const problems = patronFormProblems(values, [adult, quarterly]);
  expect(addPatronFields(false, problems, values)).toMatch(
    /<\/select>.*<p id="[^"]+" class="text-small text-destructive">This patron type has no usable membership length. Tell the maintainer.<\/p>/,
  );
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
  // The six limits; the fine per day is set, so it is not a field.
  const inputs = openingTags(html, "input");
  expect(inputs).toHaveLength(6);
  expect(inputs.every(readOnly)).toBe(true);
  expect(button(html, "Close")).not.toBe("");
  expect(inputs.some(disabled)).toBe(false);
});

test("the Change patron type form opens with Save disabled, because nothing has changed", () => {
  const html = changeForm(false);

  expectOnlySaveDisabled(html, "Save", noChangesReason);
  expect(html).not.toMatch(/\sdata-changed=/);
});

test("the Change patron type form of a type whose fine cap or price limit is not up to date opens with Save enabled, although nothing has changed (brief 051, step 2)", () => {
  for (const type of [
    { ...capped, fineCap: null },
    { ...adult, fineCap: 20 },
    { ...capped, fineStopsAtPrice: true },
    { ...adult, fineStopsAtPrice: false },
  ]) {
    const html = inDialog(
      createElement(ChangePatronTypeForm, { type, ...handlers(false) }),
    );

    expectNothingDisabled(html);
    expect(html).not.toContain(noChangesReason);
    expect(html).not.toMatch(/\sdata-changed=/);
  }
});

test("the Change patron type form of a type whose fine cap and price limit are up to date keeps Save disabled until a field changes", () => {
  const html = inDialog(
    createElement(ChangePatronTypeForm, { type: capped, ...handlers(false) }),
  );

  expectOnlySaveDisabled(html, "Save", noChangesReason);
});

test("the note on the fine cap is below the Add and the Change patron type forms (brief 051, step 3)", () => {
  const note =
    "The fine of each book stops at the deposit divided by the book limit.";
  for (const html of [
    inDialog(createElement(AddPatronTypeForm, handlers(false))),
    changeForm(false),
  ]) {
    expect(html.indexOf(note)).toBeGreaterThan(html.indexOf("</form>"));
  }
});

test("Change patron type shows a fine per day that is set with the values that cannot be changed, and its notes (brief 028, step 4)", () => {
  const html = changeForm(false);

  const facts = [...html.matchAll(/<dt\b[^>]*>([^<]*)<\/dt><dd>([^<]*)</g)].map(
    ([, label, value]) => [label, value],
  );
  expect(facts).toEqual([
    ["Name", "Adult"],
    ["Enrolment fee", "10.00"],
    ["Deposit", "Not set"],
    ["Membership", "1 year"],
    ["Fine per day", "0.20"],
  ]);
  expect(html).not.toContain("cannot be changed here");
  expect(html).not.toMatch(/<label\b[^>]*>Fine per day/);
  expect(html).toContain(
    "A change to the loan days or the renewal days applies to loans and renewals that are made after it. Loans that exist keep their due date.</p>",
  );
  expect(html).not.toContain("A changed fine per day");
});

test("Change patron type of a type whose fine per day is Not set has the field, empty and required (brief 028, step 4)", () => {
  const html = inDialog(
    createElement(ChangePatronTypeForm, { type: noFine, ...handlers(false) }),
  );

  expect(html).not.toMatch(/<dt\b[^>]*>Fine per day/);
  expect(html).toMatch(/<label\b[^>]*>Fine per day/);
  const fine = openingTags(html, "input").find((tag) =>
    tag.includes('name="finePerDay"'),
  );
  expect(fine).toMatch(/value=""/);
  expect(fine).toMatch(/aria-required="true"/);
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
  expect(html).toContain("Card number, name, ID or mobile");
  expect(openingTags(html, "input")[0]).toMatch(/autofocus/i);
  expect(html).toMatch(/<th\b[^>]*>Name, gender and ID</);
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
            state: "suspended",
            id: "42",
            cardNumber: "123",
            firstName: "Mei Ling",
            lastName: "Tan",
            chineseName: null,
            idNumber: "900101-01-1234",
            mobile: null,
            patronTypeName: "Adult",
            expiryDate: "2025-01-31",
            expired: true,
            gender: "female",
            dateEnrolled: "2024-01-31",
            note: "A very long note\nabout this patron.",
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
  // The cell holds the whole note, with its line breaks. The browser cuts it
  // with "…" after six lines, and the table shows it whole on hover (brief
  // 016, step 4).
  expect(html).toMatch(
    /<div class="[^"]*\bline-clamp-6\b[^"]*\bwhitespace-pre-wrap\b[^"]*">A very long note\nabout this patron\.<\/div>/,
  );
  // Nothing covers the row, so the note is under the pointer and the row's
  // text can be selected.
  expect(html).not.toMatch(/\safter:|\sbefore:/);
  expect(html).toContain(">Suspended</span>");
  // Every cell of a suspended patron's row is light yellow (brief 030, step 6).
  expect(
    openingTags(html, "tr").filter((tag) => tag.includes("bg-suspended-row")),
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
  expect(html).toContain("Card number, name, ID or mobile");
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

  expect(html).not.toContain("Card number, name, ID or mobile");
  expect(html).toContain(">Address 1</label>");
  expect(html).toContain('value="Jalan Ipoh"');
  expect(html).toContain('value="2026-01-01"');
  expect(html).toMatch(/<button[^>]*>Simple search<\/button>/);
  expect(html).toContain("Total: 3 patrons");
  expect(html).toContain("In name order.");
});

test("Add patron type offers Membership as a list of 1 month and 1 year, with the note of brief 028, step 3", () => {
  const html = inDialog(createElement(AddPatronTypeForm, handlers(false)));

  expect(html).toMatch(/<label\b[^>]*>Membership<span/);
  const select =
    /<select\b[^>]*name="membershipMonths"[^>]*>.*?<\/select>/.exec(
      html,
    )?.[0] ?? "";
  expect(
    [...select.matchAll(/<option\b[^>]*value="([^"]*)"[^>]*>([^<]*)</g)].map(
      ([, value, text]) => [value, text],
    ),
  ).toEqual([
    ["", "Choose a length"],
    ["1", "1 month"],
    ["12", "1 year"],
  ]);
  expect(html).toContain(
    "The name, the enrolment fee, the deposit, the membership length, and the fine per day cannot be changed later, and a patron type cannot be deleted.",
  );
});
