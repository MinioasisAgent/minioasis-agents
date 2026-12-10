import { createElement, type ReactElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter, Route, Routes, type To } from "react-router";
import { expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import { valuesAfterChange, type PatronField } from "@/patrons/addPatronForm";
import { formValuesOfRecord, changesSavedState } from "@/patrons/editPatron";
import type { EditPageState } from "@/patrons/editPatron";
import type { PatronGroup, PatronRecord, PatronType } from "@/patrons/answers";
import { PatronFields, SaveFailure } from "@/patrons/PatronForm";
import { addPatronKind } from "./AddPatronPage";
import {
  EditPatronContent,
  EditPatronPage,
  editPatronKind,
} from "./EditPatronPage";
import { PatronPage } from "./PatronPage";
import { noChangesReason } from "@/lib/saveButton";
import { expectOnlySaveDisabled } from "@/test/saveButtonHtml";

/**
 * The edit patron page of brief 009, part 2. The server renderer runs no
 * effect, so no load starts: each test draws one state of the page.
 */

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
const family: PatronGroup = { id: "FAMILY", name: "Family" };

const record: PatronRecord = {
  id: "42",
  cardNumber: "123",
  firstName: "Mei Ling",
  lastName: "Tan",
  chineseName: null,
  dateEnrolled: "2026-12-04",
  expiryDate: "2027-06-30",
  patronTypeId: "ADULT",
  groupId: "FAMILY",
  gender: "female",
  ic: "900101011234",
  mobile: "0123456789",
  email: null,
  addressLine1: null,
  addressLine2: null,
  city: "Ipoh",
  state: null,
  postcode: null,
  country: null,
  note: null,
};

function inRouter(element: ReactElement, entry: To = "/") {
  return renderToStaticMarkup(
    createElement(MemoryRouter, { initialEntries: [entry] }, element),
  );
}

function page(
  path: string,
  pattern: string,
  element: ReactElement,
  state?: unknown,
) {
  return inRouter(
    createElement(
      Routes,
      null,
      createElement(Route, { path: pattern, element }),
    ),
    { pathname: path, ...(state === undefined ? {} : { state }) },
  );
}

function content(state: EditPageState) {
  return inRouter(
    createElement(EditPatronContent, {
      id: "42",
      state,
      onTryAgain: () => undefined,
    }),
  );
}

const openingTags = (html: string, tag: string) =>
  html.match(new RegExp(`<${tag}\\b[^>]*>`, "g")) ?? [];

const button = (html: string, text: string) =>
  new RegExp(`(<button\\b[^>]*>)${text}</button>`).exec(html)?.[1] ?? "";

const readOnly = (tag: string) => /\sreadOnly[=\s>]/.test(tag);

function expectNothingDisabled(html: string) {
  expect(html).not.toMatch(/\sdisabled[=\s>]/);
  expect(html).not.toMatch(/aria-disabled="true"|\sdata-disabled[=\s>]/);
}

const ready: EditPageState = {
  kind: "ready",
  record,
  patronTypes: [adult],
  groups: [family],
};

test("the patron's page has an Edit button that opens /patrons/{id}/edit (step 1)", () => {
  const html = page("/patrons/42", "/patrons/:id", createElement(PatronPage));

  expect(html).toMatch(/<a\b[^>]*href="\/patrons\/42\/edit"[^>]*>Edit<\/a>/);
  expect(html).not.toContain("Changes saved");
});

test("after a save, the patron's page shows the panel Changes saved (step 5)", () => {
  const html = page(
    "/patrons/42",
    "/patrons/:id",
    createElement(PatronPage),
    changesSavedState,
  );

  expect(html).toMatch(/role="status"[^>]*>.*Changes saved/);
  expect(html).not.toContain("Patron added");
});

test("the edit page shows its title and Loading… until the record and both lists have loaded, with no form (step 3)", () => {
  const html = page(
    "/patrons/42/edit",
    "/patrons/:id/edit",
    createElement(EditPatronPage),
  );

  expect(html).toContain(">Edit patron</h1>");
  expect(html).toContain("Loading…");
  expect(html).not.toContain("<form");
  expect(html).not.toContain("Save changes");
});

test("the loaded edit page shows the card number, the filled form, Save changes, and Cancel (step 2)", () => {
  const html = content(ready);

  expect(html).toMatch(/Card number<\/dt><dd>0123<\/dd>/);
  // The card number is text, not a field of the form.
  expect(openingTags(html, "input").some((tag) => tag.includes('"0123"'))).toBe(
    false,
  );
  expect(html).toContain('aria-label="Edit patron"');
  expect(html).toContain('value="Mei Ling"');
  expect(html).toContain('value="2027-06-30"');
  expect(html).toContain('value="900101011234"');
  expect(html).toContain('value="Ipoh"');
  expect(html).toMatch(/<option\b[^>]*value="ADULT" selected="">Adult</);
  expect(html).toMatch(/<option\b[^>]*value="FAMILY" selected="">Family</);
  expect(html).toMatch(/<input type="radio"[^>]*checked=""[^>]*value="female"/);
  // No enrolment fee lines, although the patron type has a fee.
  expect(html).not.toContain("Enrolment fee");
  expect(html).not.toContain("Collect this fee");
  expect(button(html, "Add patron")).toBe("");
  expect(html).toMatch(/<a\b[^>]*href="\/patrons\/42"[^>]*>Cancel<\/a>/);
  // Nothing has changed: no message, no tint, and Save changes is disabled (FE-007).
  expect(html).not.toContain('aria-invalid="true"');
  expect(html).not.toMatch(/\sdata-changed=/);
  expect(html).not.toContain("Saving…");
  expectOnlySaveDisabled(html, "Save changes", noChangesReason);
});

test("the edit form tints each field that differs from the saved record (FE-007)", () => {
  const html = inRouter(
    createElement(PatronFields, {
      kind: editPatronKind,
      cancelTo: "/patrons/42",
      values: {
        ...formValuesOfRecord(record, [adult], [family]),
        firstName: "Mei",
        gender: "male",
      },
      problems: {},
      invalidField: undefined,
      changed: new Set(["firstName", "gender"] as const),
      blockedReason: undefined,
      sending: false,
      patronTypes: [adult],
      groups: [family],
      onChange: () => undefined,
      register: () => () => undefined,
    }),
  );

  const tinted = openingTags(html, "(?:input|div)").filter((tag) =>
    /\sdata-changed="true"/.test(tag),
  );
  expect(tinted).toHaveLength(2);
  expect(tinted[0]).toContain('value="Mei"');
  expect(tinted[1]).toContain('role="radiogroup"');
  expect(button(html, "Save changes")).not.toMatch(/\sdisabled[=\s>]/);
});

test("on the edit form, choosing a patron type does not change Expiry date (step 2)", () => {
  const values = formValuesOfRecord(record, [adult], [family]);

  const after = valuesAfterChange(values, "patronTypeId", "ADULT", [adult], {
    sending: false,
    patronTypeSetsExpiry: editPatronKind.patronTypeSetsExpiry,
  });

  expect(after.expiryDate).toBe("2027-06-30");
});

test("a card number that Koha does not hold shows a dash", () => {
  const html = content({ ...ready, record: { ...record, cardNumber: null } });

  expect(html).toMatch(/Card number<\/dt><dd>—<\/dd>/);
});

test("a patron that Koha does not have shows Patron not found, without Try again or form (step 3)", () => {
  const notFound: Failure = {
    kind: "problem",
    status: 404,
    title: "Patron not found",
    detail: "No patron was found with identifier 42.",
    code: "patrons.not_found",
  };
  const html = content({ kind: "not-found", failure: notFound });

  expect(html).toContain("Patron not found");
  expect(html).toContain("No patron was found with identifier 42.");
  expect(button(html, "Try again")).toBe("");
  expect(html).not.toContain("<form");
});

test("a load failure shows the failure and Try again, with no form (step 3)", () => {
  const html = content({ kind: "failed", failure: noAnswer });

  expect(html).toContain("No answer from Minioasis");
  expect(button(html, "Try again")).not.toBe("");
  expect(html).not.toContain("<form");
  expectNothingDisabled(html);
});

test("an empty list shows its message in place of the form (step 3)", () => {
  const html = content({
    kind: "empty",
    message: "No groups are set up in Koha. Ask the maintainer.",
  });

  expect(html).toContain("No groups are set up in Koha. Ask the maintainer.");
  expect(html).not.toContain("<form");
});

test("while the save waits for its answer, Saving… shows, every field is read-only, and nothing is disabled (step 4)", () => {
  const html = inRouter(
    createElement(PatronFields, {
      kind: editPatronKind,
      cancelTo: "/patrons/42",
      values: formValuesOfRecord(record, [adult], [family]),
      problems: {},
      invalidField: undefined,
      changed: new Set(["firstName"] as const),
      blockedReason: undefined,
      sending: true,
      patronTypes: [adult],
      groups: [family],
      onChange: () => undefined,
      register: () => () => undefined,
    }),
  );

  expect(html).toContain("Saving…");
  expect(html).not.toContain("Adding the patron…");
  const textControls = [
    ...openingTags(html, "input").filter(
      (tag) =>
        !tag.includes('type="radio"') && !tag.includes('aria-hidden="true"'),
    ),
    ...openingTags(html, "textarea"),
  ];
  expect(textControls.length).toBeGreaterThanOrEqual(14);
  expect(textControls.every(readOnly)).toBe(true);
  expect(button(html, "Save changes")).not.toBe("");
  expectNothingDisabled(html);
});

const mayNotHaveBeenSaved =
  "The changes may not have been saved. Choose Save changes again: saving the same values twice is safe.";

test.each<[string, Failure]>([
  ["a server failure", { kind: "internal", status: 503, traceId: "t-503" }],
  ["no answer", noAnswer],
])(
  "after %s, the panel shows the failure followed by the line on saving again (step 8)",
  (_, failure) => {
    const html = renderToStaticMarkup(
      createElement(SaveFailure, {
        failure,
        afterServerFailure: editPatronKind.afterServerFailure,
      }),
    );

    const title =
      failure.kind === "internal"
        ? "Internal error"
        : "No answer from Minioasis";
    expect(html).toContain(title);
    expect(html).toContain(mayNotHaveBeenSaved);
    expect(html.indexOf(title)).toBeLessThan(html.indexOf(mayNotHaveBeenSaved));
    expect(html).not.toContain("The patron may have been added.");
  },
);

test.each<[string, Failure]>([
  [
    "an IC already used",
    {
      kind: "problem",
      status: 409,
      title: "IC already registered",
      code: "patrons.ic_already_registered",
    },
  ],
  [
    "a deleted patron",
    {
      kind: "problem",
      status: 404,
      title: "Patron not found",
      code: "patrons.not_found",
    },
  ],
])(
  "after %s, the panel shows the answer only (steps 6 and 7)",
  (_, failure) => {
    const html = renderToStaticMarkup(
      createElement(SaveFailure, {
        failure,
        afterServerFailure: editPatronKind.afterServerFailure,
      }),
    );

    expect(html).toContain(failure.kind === "problem" ? failure.title : "");
    expect(html).not.toContain(mayNotHaveBeenSaved);
  },
);

test("the add patron form keeps its own texts and its enrolment fee lines", () => {
  const html = renderToStaticMarkup(
    createElement(PatronFields, {
      kind: addPatronKind,
      values: { ...formValuesOfRecord(record, [adult], [family]) },
      problems: {},
      invalidField: undefined,
      changed: new Set<PatronField>(),
      blockedReason: undefined,
      sending: true,
      patronTypes: [adult],
      groups: [family],
      onChange: () => undefined,
      register: () => () => undefined,
    }),
  );

  expect(html).toContain("Enrolment fee: 10.00");
  expect(button(html, "Add patron")).not.toBe("");
  expect(html).toContain("Adding the patron…");
  expect(html).not.toContain(">Cancel<");
});
