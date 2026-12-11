import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter, Route, Routes } from "react-router";
import { expect, test } from "vitest";
import type { PatronField } from "@/patrons/addPatronForm";
import type { PatronGroup, PatronRecord, PatronType } from "@/patrons/answers";
import { formValuesOfRecord } from "@/patrons/editPatron";
import { PatronDetailsFields } from "@/patrons/PatronDetails";
import { PatronPage } from "./PatronPage";

/**
 * The patron's page of brief 017, part 2. The server renderer runs no effect,
 * so no load starts: the page test draws the page before any answer arrives,
 * and the details test draws the fields with a record.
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
  reservationsAllowed: 5,
  pickupDays: 3,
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
  addressLine1: "1 Jalan Satu",
  addressLine2: null,
  city: "Ipoh",
  state: null,
  postcode: null,
  country: null,
  note: null,
  expired: false,
};

function firstRender() {
  return renderToStaticMarkup(
    createElement(
      MemoryRouter,
      { initialEntries: ["/patrons/42"] },
      createElement(
        Routes,
        null,
        createElement(Route, {
          path: "/patrons/:id",
          element: createElement(PatronPage),
        }),
      ),
    ),
  );
}

function details({
  changed = new Set<PatronField>(),
  problems = {},
  invalidField,
}: {
  changed?: ReadonlySet<PatronField>;
  problems?: Partial<Record<PatronField, string>>;
  invalidField?: PatronField;
} = {}) {
  return renderToStaticMarkup(
    createElement(PatronDetailsFields, {
      values: formValuesOfRecord(record, [adult], [family]),
      problems,
      invalidField,
      changed,
      readOnly: false,
      patronTypes: [adult],
      groups: [family],
      onChange: () => undefined,
      register: () => () => undefined,
    }),
  );
}

const openingTags = (html: string, tag: string) =>
  html.match(new RegExp(`<${tag}\\b[^>]*>`, "g")) ?? [];

const button = (html: string, text: string) =>
  new RegExp(`(<button\\b[^>]*>)${text}</button>`).exec(html)?.[1] ?? "";

const disabled = (tag: string) => /\sdisabled[=\s>]/.test(tag);

test("before the record arrives, the summary card shows its labels without values, Edit is disabled, and no Loading… shows (step 5)", () => {
  const html = firstRender();

  expect(html).toContain(">Patron</h1>");
  expect(html).not.toContain("Loading");
  const card =
    /aria-label="Patron summary"[^>]*>(.*?)<\/section>/.exec(html)?.[1] ?? "";
  const labels = [...card.matchAll(/<dt\b[^>]*>([^<]*)<\/dt>/g)].map(
    (match) => match[1],
  );
  expect(labels).toEqual([
    "Status",
    "Card",
    "Name",
    "Membership",
    "Patron type",
    "Group",
    "Owes",
    "Late books",
  ]);
  expect(card).not.toMatch(/<dd\b[^>]*>[^<]/);
  expect(card).toMatch(/>Note<\/span><p\b[^>]*><\/p>/);
  expect(disabled(button(card, "<svg[^>]*>.*?</svg>Edit"))).toBe(true);
  // The details are edited in the dialog, which is not open.
  expect(html).not.toContain("Edit patron");
  expect(
    openingTags(html, "input").filter((tag) => !tag.includes("hidden")),
  ).toHaveLength(1);
});

test("the page has no Edit link, and only the barcode is a form (brief 017, steps 3 and 12)", () => {
  const html = firstRender();

  expect(html).not.toContain("/edit");
  expect(openingTags(html, "form")).toHaveLength(1);
});

test("the tab Check out is chosen and holds the barcode form, Renew, Fines, and Reservations follow it, and Books on loan follows with its columns (steps 10 and 11, briefs 021, 022, and 023)", () => {
  const html = firstRender();

  expect(html).toMatch(
    /<button[^>]*role="tab"[^>]*aria-selected="true"[^>]*>Check out<\/button><button[^>]*role="tab"[^>]*aria-selected="false"[^>]*>Renew<\/button><button[^>]*role="tab"[^>]*aria-selected="false"[^>]*>Fines<\/button>/,
  );
  expect(html).toMatch(
    /<button[^>]*role="tab"[^>]*aria-selected="false"[^>]*>Reservations<\/button>/,
  );
  expect(
    [...html.matchAll(/<button[^>]*role="tab"[^>]*>([^<]*)</g)].map(
      (match) => match[1],
    ),
  ).toEqual(["Check out", "Renew", "Fines", "Reservations"]);
  const panel = /role="tabpanel"[^>]*>(.*?)<\/form>/.exec(html)?.[1] ?? "";
  expect(panel).toMatch(/<label\b[^>]*>Barcode<\/label>/);
  expect(
    openingTags(panel, "input").some((tag) => /autofocus/i.test(tag)),
  ).toBe(true);
  // The barcode form keeps an enabled button (FE-007).
  expect(disabled(button(html, "Check out"))).toBe(false);

  expect(html.indexOf('role="tabpanel"')).toBeLessThan(
    html.indexOf(">Books on loan</h2>"),
  );
  const headings = [...html.matchAll(/<th\b[^>]*>([^<]*)</g)].map(
    (match) => match[1],
  );
  expect(headings).toEqual([
    "#",
    "Cover",
    "Title",
    "Barcode",
    "Checkout date",
    "Due date",
    "Renewals",
    "State",
    "",
  ]);
});

test("the details hold the fields of brief 009 in the order of step 2, with no card number field", () => {
  const html = details();

  const labels = [
    ...html.matchAll(/<(?:label|span)\b[^>]*>([A-Z][A-Za-z]*(?: [a-z]+)?)/g),
  ].map((match) => match[1]);
  expect(labels).toEqual([
    "First name",
    "Last name",
    "Chinese name",
    "Gender",
    "IC",
    "Mobile",
    "Email",
    "Patron type",
    "Group",
    "Date enrolled",
    "Expiry date",
    "Address",
    "City",
    "State",
    "Postcode",
    "Country",
    "Note",
  ]);
  expect(html).not.toContain("Card");
  expect(html).not.toContain('"0123"');
  expect(html).toContain('value="Mei Ling"');
  expect(html).toContain('value="1 Jalan Satu"');
  expect(html).toMatch(/<option\b[^>]*value="ADULT" selected="">Adult</);
  // No enrolment fee lines, although the patron type has a fee.
  expect(html).not.toContain("Enrolment fee");
});

test("the address lines and Note span two columns", () => {
  const html = details();

  const wide = openingTags(html, "div").filter((tag) =>
    /class="[^"]*\bcol-span-2\b/.test(tag),
  );
  expect(wide).toHaveLength(3);
  expect(
    /col-span-2[^>]*>(?:(?!col-span-2).)*aria-label="Address line 1"/.test(
      html,
    ),
  ).toBe(true);
  expect(
    /col-span-2[^>]*>(?:(?!col-span-2).)*aria-label="Address line 2"/.test(
      html,
    ),
  ).toBe(true);
  expect(wide[2]).toContain('data-patron-field="note"');
});

test("a changed field is tinted, and only it (step 3)", () => {
  const html = details({ changed: new Set(["mobile", "gender"] as const) });

  const tinted = openingTags(html, "(?:input|div)").filter((tag) =>
    /\sdata-changed="true"/.test(tag),
  );
  expect(tinted).toHaveLength(2);
  expect(tinted[0]).toContain('role="radiogroup"');
  expect(tinted[1]).toContain('value="0123456789"');
});

test("the backend's message for a field shows directly below it, and marks it invalid (step 7)", () => {
  const html = details({
    problems: { ic: "Another patron already has this IC." },
    invalidField: "ic",
  });

  expect(html).toMatch(
    /aria-invalid="true"[^>]*value="900101011234"|value="900101011234"[^>]*aria-invalid="true"/,
  );
  expect(html).toMatch(
    /value="900101011234"[^>]*\/?>\s*<p id="[^"]+" class="text-small text-destructive">Another patron already has this IC.<\/p>/,
  );
});
