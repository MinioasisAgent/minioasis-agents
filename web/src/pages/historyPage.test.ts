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

test("the page draws the filters and the table's headings at once (brief 034, steps 2 and 4, brief 035, steps 7 and 8, and brief 053, step 1)", () => {
  const page = html();

  expect(page).toContain(">History</h1>");
  const labels = [...page.matchAll(/<label\b[^>]*>([^<]*)<\/label>/g)].map(
    (match) => match[1],
  );
  expect(labels).toEqual([
    "Event",
    "Order",
    "From",
    "To",
    "Card number",
    "Title",
    "Barcode",
  ]);
  const input = (label: string) => {
    const id = new RegExp(
      `<label\\b[^>]*for="([^"]+)"[^>]*>${label}</label>`,
    ).exec(page)?.[1];
    return new RegExp(`<input\\b[^>]*id="${id ?? ""}"[^>]*>`).exec(page)?.[0];
  };
  // "Card number", "Title", and "Barcode" are the last filters, empty, each
  // with its line under it (brief 049, step 6, and brief 053, step 1).
  expect(input("Card number")).toContain('value=""');
  expect(page).toContain(
    ">Shows only this patron&#x27;s checkouts, returns, and renewals.</p>",
  );
  expect(input("Title")).toContain('value=""');
  expect(input("Title")).toContain('maxLength="100"');
  expect(page).toContain(">Every word must be in the title.</p>");
  expect(input("Barcode")).toContain('value=""');
  expect(input("Barcode")).toContain('maxLength="32"');
  expect(page).toContain(">The barcode of one copy.</p>");
  expect(page.match(/<input\b[^>]*type="date"/g)).toHaveLength(2);
  // "Event" is a box that shows "All events" in grey while no event is chosen.
  const eventId = /<label\b[^>]*for="([^"]+)"[^>]*>Event<\/label>/.exec(
    page,
  )?.[1];
  const eventInput = new RegExp(
    `<input\\b[^>]*id="${eventId ?? ""}"[^>]*>`,
  ).exec(page)?.[0];
  expect(eventInput).toContain('role="combobox"');
  expect(eventInput).toContain('placeholder="All events"');
  // "Order" is a list with "Newest first" chosen.
  const options = [...page.matchAll(/<option\b([^>]*)>([^<]*)<\/option>/g)].map(
    (match) => match[2],
  );
  expect(options).toEqual(["Newest first", "Oldest first"]);
  expect(page).toMatch(
    /<select\b[^>]*>.*<option\b[^>]*selected=""[^>]*>Newest first</,
  );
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
