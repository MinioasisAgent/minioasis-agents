import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter, Route, Routes } from "react-router";
import { expect, test } from "vitest";
import { Sidebar } from "@/app/Sidebar";
import { HistoryPage } from "./HistoryPage";

/**
 * The page "History" of brief 034, part 2, as it draws before any answer
 * arrives. The server renderer runs no effect, so no load starts.
 */

const html = () =>
  renderToStaticMarkup(
    createElement(
      MemoryRouter,
      { initialEntries: ["/history"] },
      createElement(
        Routes,
        null,
        createElement(Route, {
          path: "/history",
          element: createElement(HistoryPage),
        }),
      ),
    ),
  );

test("History is the last entry of the group Circulation (step 1)", () => {
  const sidebar = renderToStaticMarkup(
    createElement(MemoryRouter, null, createElement(Sidebar)),
  );

  const ready = sidebar.indexOf('href="/ready-for-pickup"');
  const history = sidebar.search(
    /<a\b[^>]*href="\/history"[^>]*>.*?History<\/a>/,
  );
  const catalogue = sidebar.indexOf(">Catalogue<");
  expect(history).toBeGreaterThan(ready);
  expect(history).toBeLessThan(catalogue);
  expect(sidebar.slice(ready, catalogue).match(/<li\b/g) ?? []).toHaveLength(1);
});

test("the page draws the filters and the table's headings at once (steps 2 and 4)", () => {
  const page = html();

  expect(page).toContain(">History</h1>");
  for (const label of ["Event", "From", "To"]) {
    expect(page).toMatch(new RegExp(`<label\\b[^>]*>${label}</label>`));
  }
  expect(page.match(/<input\b[^>]*type="date"/g)).toHaveLength(2);
  const options = [...page.matchAll(/<option\b[^>]*>([^<]*)<\/option>/g)].map(
    (match) => match[1],
  );
  expect(options[0]).toBe("All events");
  expect(options).toContain("Lost or found");
  expect(options).toHaveLength(9);
  const headings = [...page.matchAll(/<th\b[^>]*>(?:<[^>]*>)*([^<]*)/g)].map(
    (match) => match[1],
  );
  expect(headings).toEqual([
    "#",
    "When",
    "Event",
    "Title",
    "Barcode",
    "Patron",
  ]);
  expect(page).not.toContain("Loading");
  expect(page).not.toContain("Total:");
});
