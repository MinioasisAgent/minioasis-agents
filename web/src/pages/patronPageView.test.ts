import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter, Route, Routes } from "react-router";
import { expect, test } from "vitest";
import {
  CheckInIcon,
  CheckOutIcon,
  FinesIcon,
  ReadyForPickupIcon,
  RenewIcon,
} from "@/components/ColourIcons";
import type { PatronDetailsValues, PatronField } from "@/patrons/addPatronForm";
import type { PatronRecord } from "@/patrons/answers";
import { depositNotCollectedWarning } from "@/patrons/display";
import { formValuesOfRecord } from "@/patrons/editPatron";
import { PatronDetailsFields } from "@/patrons/PatronDetails";
import { PatronPage } from "./PatronPage";

/**
 * The patron's page of brief 017, part 2. The server renderer runs no effect,
 * so no load starts: the page test draws the page before any answer arrives,
 * and the details test draws the fields with a record.
 */

const record: PatronRecord = {
  status: {
    state: "active",
    suspendedBecause: null,
    owed: 0,
    deposit: 0,
    terminatedOn: null,
    terminationReason: null,
    terminationExplanation: null,
    donated: null,
  },
  id: "42",
  cardNumber: "123",
  firstName: "Mei Ling",
  lastName: "Tan",
  chineseName: null,
  dateEnrolled: "2026-12-04",
  expiryDate: "2027-06-30",
  patronTypeId: "ADULT",
  gender: "female",
  idNumber: "900101011234",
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
  nextPatronTypeId: null,
  nextPatronTypeFrom: null,
  lastModified: "2026-12-12T09:41:27+08:00",
};

function firstRender(state?: unknown) {
  return renderToStaticMarkup(
    createElement(
      MemoryRouter,
      { initialEntries: [{ pathname: "/patrons/42", state }] },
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
  saved = record,
  values = formValuesOfRecord(saved),
}: {
  changed?: ReadonlySet<PatronField>;
  problems?: Partial<Record<PatronField, string>>;
  invalidField?: PatronField;
  /** The record that the dialog opened with. */
  saved?: PatronRecord;
  /** What the fields hold now. */
  values?: PatronDetailsValues;
} = {}) {
  return renderToStaticMarkup(
    createElement(PatronDetailsFields, {
      values,
      problems,
      invalidField,
      changed,
      stored: formValuesOfRecord(saved),
      readOnly: false,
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

test("before the record arrives, the summary card shows its labels without values, without Group, Edit, Upgrade, and Renew membership are disabled, and no Loading… shows (step 5, brief 028, step 6, brief 029, step 1)", () => {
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
    "Registration date",
    "Expiration date",
    "Last modified",
    "Patron type",
    "Owes",
  ]);
  expect(card).not.toMatch(/<dd\b[^>]*>[^<]/);
  expect(card).toMatch(/>Note<\/span><p\b[^>]*><\/p>/);
  expect(disabled(button(card, "<svg[^>]*>.*?</svg>Edit"))).toBe(true);
  // Upgrade and Renew membership sit beside the expiration date, disabled
  // until the record arrives (brief 029, part 2, step 1).
  const expiry =
    /Expiration date<\/dt><dd\b[^>]*>(.*?)<\/dd>/.exec(card)?.[1] ?? "";
  expect(disabled(button(expiry, "Upgrade"))).toBe(true);
  expect(disabled(button(expiry, "Renew membership"))).toBe(true);
  // The details are edited in the dialog, which is not open.
  expect(html).not.toContain("Edit patron");
  expect(
    openingTags(html, "input").filter((tag) => !tag.includes("hidden")),
  ).toHaveLength(1);
});

test("after an add whose deposit could not be recorded, the panel shows only the text of brief 060, part 5, as its warning", () => {
  const html = firstRender({
    patronAdded: {
      enrolmentFee: 30,
      enrolmentFeePayment: "not_confirmed",
      deposit: 50,
      stoppedAt: "deposit",
      addedAt: 0,
      portraitNotSaved: false,
    },
  });

  expect(html).toContain(">Patron added<");
  expect(html).toContain(">Enrolment fee: 30.00<");
  expect(html).toContain(">Deposit: 50.00, collected.<");
  expect(html).toContain(`>${depositNotCollectedWarning}<`);
  expect(html).not.toContain("could not be confirmed");
});

test("the page has no Edit link, and only the barcode is a form (brief 017, steps 3 and 12)", () => {
  const html = firstRender();

  expect(html).not.toContain("/edit");
  expect(openingTags(html, "form")).toHaveLength(1);
});

test("the tab Check out is chosen and holds the barcode form, Check in, Renew, Fines, and Reservations follow it, and Books on loan follows with its columns (steps 10, 11, and 13, briefs 021, 022, and 023)", () => {
  // Each tab holds an icon before its words, which a test below checks.
  const html = firstRender().replace(/<svg\b.*?<\/svg>/g, "");

  expect(html).toMatch(
    /<button[^>]*role="tab"[^>]*aria-selected="true"[^>]*><span[^>]*>Check out<\/span><\/button><button[^>]*role="tab"[^>]*aria-selected="false"[^>]*><span[^>]*>Check in<\/span><\/button><button[^>]*role="tab"[^>]*aria-selected="false"[^>]*><span[^>]*>Renew<\/span><\/button><button[^>]*role="tab"[^>]*aria-selected="false"[^>]*><span[^>]*>Fines<\/span><\/button>/,
  );
  expect(html).toMatch(
    /<button[^>]*role="tab"[^>]*aria-selected="false"[^>]*><span[^>]*>Reservations<\/span><\/button>/,
  );
  expect(
    [...html.matchAll(/<button[^>]*role="tab"[^>]*><span[^>]*>([^<]*)</g)].map(
      (match) => match[1],
    ),
  ).toEqual(["Check out", "Check in", "Renew", "Fines", "Reservations"]);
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

test("each tab shows its own icon before its words (brief 015, part 2, step 7)", () => {
  const html = firstRender();

  for (const [icon, words] of [
    [CheckOutIcon, "Check out"],
    [CheckInIcon, "Check in"],
    [RenewIcon, "Renew"],
    [FinesIcon, "Fines"],
    [ReadyForPickupIcon, "Reservations"],
  ] as const) {
    const drawing = renderToStaticMarkup(
      createElement(icon, { className: "size-5" }),
    );
    expect(html).toContain(`${drawing}${words}</span></button>`);
  }
});

test("the details hold the fields of brief 009 in the order of step 2, with no card number field, and without the patron type, the group, and the dates (brief 028, step 6)", () => {
  const html = details();

  const labels = [
    ...html.matchAll(
      /<(?:label|span)\b[^>]*>([A-Z][A-Za-z]*(?: [a-z]+| [0-9])?)/g,
    ),
  ].map((match) => match[1]);
  expect(labels).toEqual([
    "First name",
    "Last name",
    "Chinese name",
    "Gender",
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
  expect(html).not.toContain("Card");
  expect(html).not.toContain('"0123"');
  expect(html).toContain('value="Mei Ling"');
  expect(html).toContain('value="1 Jalan Satu"');
  expect(html).not.toMatch(/Patron type|Group|date/);
  expect(html).not.toContain('type="date"');
  expect(html).not.toContain("Enrolment fee");
});

test("the address lines and Note span two columns", () => {
  const html = details();

  const wide = openingTags(html, "div").filter((tag) =>
    /class="[^"]*\bcol-span-2\b/.test(tag),
  );
  expect(wide).toHaveLength(3);
  expect(wide[0]).toContain('data-patron-field="addressLine1"');
  expect(wide[1]).toContain('data-patron-field="addressLine2"');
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
    problems: { idNumber: "Another patron already has this ID." },
    invalidField: "idNumber",
  });

  expect(html).toMatch(
    /aria-invalid="true"[^>]*value="900101011234"|value="900101011234"[^>]*aria-invalid="true"/,
  );
  expect(html).toMatch(
    /value="900101011234"[^>]*\/?>\s*<p id="[^"]+" class="text-small text-destructive">Another patron already has this ID.<\/p>/,
  );
});

/** The texts of the options of a field's list, in order, and the chosen one. */
function options(html: string, field: PatronField) {
  const select =
    new RegExp(`data-patron-field="${field}".*?</select>`).exec(html)?.[0] ??
    "";
  const all = [...select.matchAll(/<option\b([^>]*)>([^<]*)</g)];
  return {
    texts: all.map((match) => match[2]),
    chosen: all.find((match) => match[1]?.includes("selected"))?.[2],
  };
}

test("State and Country are lists that start with the empty choice and show the stored value (brief 024, steps 6 and 7)", () => {
  const html = details({
    saved: { ...record, state: "Perak", country: "Malaysia" },
  });

  const state = options(html, "state");
  expect(state.texts).toHaveLength(17);
  expect(state.texts.slice(0, 3)).toEqual(["—", "Johor", "Kedah"]);
  expect(state.chosen).toBe("Perak");
  expect(options(html, "country")).toEqual({
    texts: ["—", "Malaysia"],
    chosen: "Malaysia",
  });
  expect(options(details(), "country").chosen).toBe("—");
});

test("a stored state or country outside the list is chosen as an extra choice after —, and stays after staff choose another (brief 024, step 8)", () => {
  const migrated = {
    ...record,
    state: "Selangor Darul Ehsan",
    country: "Singapore",
  };

  const opened = details({ saved: migrated });
  expect(options(opened, "state").texts.slice(0, 3)).toEqual([
    "—",
    "Selangor Darul Ehsan",
    "Johor",
  ]);
  expect(options(opened, "state").chosen).toBe("Selangor Darul Ehsan");
  expect(options(opened, "country")).toEqual({
    texts: ["—", "Singapore", "Malaysia"],
    chosen: "Singapore",
  });

  const changed = details({
    saved: migrated,
    values: {
      ...formValuesOfRecord(migrated),
      state: "Selangor",
      country: "Malaysia",
    },
    changed: new Set(["state", "country"] as const),
  });
  expect(options(changed, "state").texts[1]).toBe("Selangor Darul Ehsan");
  expect(options(changed, "state").chosen).toBe("Selangor");
  expect(options(changed, "country")).toEqual({
    texts: ["—", "Singapore", "Malaysia"],
    chosen: "Malaysia",
  });
  // A changed list is tinted like every other field (step 9).
  expect(
    openingTags(changed, "select").filter((tag) =>
      tag.includes('data-changed="true"'),
    ),
  ).toHaveLength(2);
});
