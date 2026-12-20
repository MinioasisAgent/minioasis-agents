import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { expect, test } from "vitest";
import { ReturnBooksPage, ReturnsTable } from "@/pages/ReturnBooksPage";
import { ReturnedAlert } from "./ReturnForm";
import type { BookReturn, RecentReturn } from "./answers";

/** Brief 044, part 2: what Return books draws for the Damaged box, the panel colours, and late rows. */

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

test("an unticked Damaged box sits to the right of Return (step 1)", () => {
  const html = renderToStaticMarkup(createElement(ReturnBooksPage));

  const button = html.indexOf(">Return</button>");
  const box = html.search(/<input\b[^>]*type="checkbox"/);
  expect(button).toBeGreaterThan(-1);
  expect(box).toBeGreaterThan(button);
  expect(html).toMatch(/<input\b[^>]*type="checkbox"[^>]*\/>Damaged<\/label>/);
  expect(html).not.toMatch(/<input\b[^>]*type="checkbox"[^>]*checked/);
});

test.each([
  [0, false, "border-success", "Returned"],
  [0, true, "border-warning", "Returned"],
  [2, false, "border-destructive", "Returned late"],
  [2, true, "border-destructive", "Returned late"],
])(
  "daysLate %i and damaged %s draw the panel with %s and the heading %s (step 3)",
  (daysLate, damaged, border, heading) => {
    const html = renderToStaticMarkup(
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
  const html = renderToStaticMarkup(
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
