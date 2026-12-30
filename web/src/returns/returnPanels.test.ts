import { createElement, type ReactElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter } from "react-router";
import { expect, test } from "vitest";
import { CheckInIcon } from "@/components/ColourIcons";
import { pageIconHtml, sectionIconHtml } from "@/test/iconHtml";
import { ReturnBooksPage, ReturnsTable } from "@/pages/ReturnBooksPage";
import { ReturnedAlert, ReturnForm } from "./ReturnForm";
import type { BookReturn, RecentReturn } from "./answers";

/**
 * Brief 044, part 2: what Check in draws for the Damaged box, the panel
 * colours, and late rows; and brief 049, part 2, steps 2 and 3: the patron
 * links to the patron's page.
 */

/** Draws `element` inside a router, as the application does, so that links can draw. */
function draw(element: ReactElement) {
  return renderToStaticMarkup(createElement(MemoryRouter, null, element));
}

const bookReturn: BookReturn = {
  bibliographicRecordId: "12",
  barcode: "30001",
  title: "The Little Prince",
  returnedAt: "2026-12-08T10:15:00+08:00",
  dueDate: "2026-12-20T23:59:00+08:00",
  patron: { id: "42", cardNumber: "43", name: "Mei Ling Tan" },
  reservation: null,
  daysLate: 0,
  damaged: false,
};

const recent: RecentReturn = {
  bibliographicRecordId: "12",
  barcode: "30001",
  title: "The Little Prince",
  returnedAt: "2026-12-08T10:15:00+08:00",
  dueDate: "2026-12-20T23:59:00+08:00",
  patron: { id: "42", cardNumber: "1043", name: "Mei Ling Tan" },
  daysLate: 0,
};

test("the page Check in says check in, not return (brief 046, part 2, items 1 and 5)", () => {
  const html = draw(createElement(ReturnBooksPage));

  expect(html).toContain(`${pageIconHtml(CheckInIcon)}Check in</h1>`);
  expect(html).toMatch(/<form[^>]*aria-label="Check in a book"/);
  expect(html).toContain(
    `${sectionIconHtml(CheckInIcon)}Recent check-ins</h2>`,
  );
  expect(html).toContain(">Checked in<");
  expect(html).not.toMatch(/return/i);
});

test("an unticked Damaged box sits to the right of Check in (step 1)", () => {
  const html = draw(createElement(ReturnBooksPage));

  const button = html.indexOf(">Check in</button>");
  const box = html.search(/<input\b[^>]*type="checkbox"/);
  expect(button).toBeGreaterThan(-1);
  expect(box).toBeGreaterThan(button);
  expect(html).toMatch(/<input\b[^>]*type="checkbox"[^>]*\/>Damaged<\/label>/);
  expect(html).not.toMatch(/<input\b[^>]*type="checkbox"[^>]*checked/);
});

test.each([
  ["patron", true],
  ["home", false],
] as const)(
  "the form in place %s has the home card's field and Damaged box, and takes the focus: %s (brief 017, part 2, step 13)",
  (place, focus) => {
    const html = draw(
      createElement(ReturnForm, { place, onAnswer: () => undefined }),
    );

    const field = /<input\b[^>]*placeholder="Scan a barcode"[^>]*>/.exec(
      html,
    )?.[0];
    expect(field).toContain('aria-label="Barcode"');
    expect(/autofocus/i.test(field ?? "")).toBe(focus);
    expect(html).not.toMatch(/<label\b[^>]*>Barcode<\/label>/);
    expect(html).toContain(">Check in</button>");
    expect(html).toMatch(
      /<input\b[^>]*type="checkbox"[^>]*\/>Damaged<\/label>/,
    );
  },
);

test.each([
  [0, false, "border-success", "Checked in"],
  [0, true, "border-warning", "Checked in"],
  [2, false, "border-destructive", "Checked in late"],
  [2, true, "border-destructive", "Checked in late"],
])(
  "daysLate %i and damaged %s draw the panel with %s and the heading %s (step 3)",
  (daysLate, damaged, border, heading) => {
    const html = draw(
      createElement(ReturnedAlert, {
        bookReturn: { ...bookReturn, daysLate, damaged },
      }),
    );

    expect(html).toContain(border);
    expect(html).toContain(`>${heading}</div>`);
    expect(html.includes("The copy is marked damaged.")).toBe(damaged);
    expect(html.includes("Late by 2 days.")).toBe(daysLate > 0);
    // The panel keeps its close cross (brief 040).
    expect(html).toContain('aria-label="Close message"');
  },
);

test("only the row of a book returned late is light red (step 7)", () => {
  const html = draw(
    createElement(ReturnsTable, {
      shown: {
        returns: [
          { ...recent, daysLate: 1 },
          { ...recent, barcode: "30002", daysLate: 0 },
        ],
        page: 1,
        pageSize: 10,
        total: 2,
      },
      busy: false,
    }),
  );

  const rows = html.match(/<tr\b[^>]*data-slot="table-row"[^>]*>/g) ?? [];
  const bodyRows = rows.slice(-2);
  expect(bodyRows[0]).toContain("bg-destructive/10");
  expect(bodyRows[1]).not.toContain("bg-destructive");
});

test("the panel's Patron opens the patron's page, and a dash is not a link (brief 049, steps 2 and 3, and rule 5)", () => {
  const html = draw(createElement(ReturnedAlert, { bookReturn }));
  expect(html).toMatch(
    /<dt[^>]*>Patron<\/dt><dd><a\b[^>]*href="\/patrons\/42"[^>]*>Mei Ling Tan \(0043\)<\/a><\/dd>/,
  );

  const none = draw(
    createElement(ReturnedAlert, {
      bookReturn: { ...bookReturn, patron: null },
    }),
  );
  expect(none).toMatch(/<dt[^>]*>Patron<\/dt><dd>—<\/dd>/);
});

test("each Patron of Recent check-ins opens the patron's page, and a dash is not a link (brief 049, step 2, and rule 5)", () => {
  const html = draw(
    createElement(ReturnsTable, {
      shown: {
        returns: [recent, { ...recent, barcode: "30002", patron: null }],
        page: 1,
        pageSize: 10,
        total: 2,
      },
      busy: false,
    }),
  );

  expect(html).toMatch(
    /<a\b[^>]*href="\/patrons\/42"[^>]*>Mei Ling Tan \(1043\)<\/a>/,
  );
  expect(html.match(/href="\/patrons\//g) ?? []).toHaveLength(1);
});

/**
 * A link to a record, with the one style of brief 052, part 2, step 1, on its
 * whole text, which opens in a new tab (step 10).
 */
const link = (href: string, text: string) =>
  `<a class="font-medium text-brand underline-offset-4 hover:underline" rel="noopener noreferrer" href="${href}" target="_blank" data-discover="true">${text}</a>`;

test("the panel's Title and Barcode open the title's page with the link style on the whole text (brief 052, steps 1, 2, and 4)", () => {
  const html = draw(createElement(ReturnedAlert, { bookReturn }));

  expect(html).toContain(
    `<dt class="text-muted-foreground">Title</dt><dd>${link("/titles/12", "The Little Prince")}</dd>`,
  );
  expect(html).toContain(
    `<dt class="text-muted-foreground">Barcode</dt><dd>${link("/titles/12", "30001")}</dd>`,
  );

  // A title that Koha does not hold is a dash, which is never a link (rule 2).
  const none = draw(
    createElement(ReturnedAlert, {
      bookReturn: { ...bookReturn, title: null },
    }),
  );
  expect(none).toMatch(/<dt[^>]*>Title<\/dt><dd>—<\/dd>/);
});

test("Reserved for links the whole name and card number of the reader (brief 052, decision 5)", () => {
  const html = draw(
    createElement(ReturnedAlert, {
      bookReturn: {
        ...bookReturn,
        reservation: {
          setAside: true,
          errorCode: null,
          traceId: null,
          reader: { id: "57", cardNumber: "219", name: "Zhi Hao Wang" },
        },
      },
    }),
  );

  expect(html).toContain(
    `>Reserved for ${link("/patrons/57", "Zhi Hao Wang (0219)")}. Put it on the reservation shelf.</div>`,
  );
});

test("each title and barcode of Recent check-ins opens the title's page, and is plain text without a title id (brief 052, rule 2)", () => {
  const html = draw(
    createElement(ReturnsTable, {
      shown: {
        returns: [
          recent,
          {
            ...recent,
            bibliographicRecordId: null,
            title: "Matilda",
            barcode: "30002",
          },
        ],
        page: 1,
        pageSize: 10,
        total: 2,
      },
      busy: false,
    }),
  );

  expect(html).toContain(link("/titles/12", "The Little Prince"));
  expect(html).toContain(link("/titles/12", "30001"));
  expect(html).toContain(">Matilda</td>");
  expect(html).toContain(">30002</td>");
  expect(html.match(/href="\/titles\//g) ?? []).toHaveLength(2);
});
