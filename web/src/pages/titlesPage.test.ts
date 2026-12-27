import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter, Route, Routes } from "react-router";
import { expect, test } from "vitest";
import { emptySearchQuery } from "@/lib/searchQuery";
import type { TitleListEntry } from "@/titles/answers";
import { countToRun, titleCountMemory } from "@/titles/titleCount";
import { titlesMemory, titlesView } from "@/titles/titlesList";
import { TitlesPage } from "./TitlesPage";

/**
 * The titles list of brief 010, part 2, as it draws before any answer
 * arrives. The server renderer runs no effect, so no load starts; a list that
 * the page remembers for a history entry is drawn as Back shows it.
 */
function titlesPage(entry = "default") {
  return renderToStaticMarkup(
    createElement(
      MemoryRouter,
      { initialEntries: [{ pathname: "/titles", key: entry }] },
      createElement(
        Routes,
        null,
        createElement(Route, {
          path: "/titles",
          element: createElement(TitlesPage),
        }),
      ),
    ),
  );
}

/** The page on the history entry `entry`, with a remembered page of `titles` for `text`. */
function rememberedTitlesPage(
  entry: string,
  text: string,
  page: number,
  hasMore: boolean,
  titles: TitleListEntry[],
) {
  const view = titlesView(
    { text, page, pageSize: 20 },
    { ok: true, data: { hasMore, titles } },
  );
  titlesMemory.remember({
    entry,
    query: {
      ...emptySearchQuery,
      text,
      applied: { text, form: undefined, page },
    },
    list: view.kind === "list" ? view.list : undefined,
  });
  return titlesPage(entry);
}

const button = (html: string, text: string) =>
  new RegExp(`(<button\\b[^>]*>)${text}</button>`).exec(html)?.[1] ?? "";

const disabled = (tag: string) => /\sdisabled[=\s>]/.test(tag);

const prince: TitleListEntry = {
  id: "42",
  title: "The Little Prince",
  author: "Antoine de Saint-Exupéry",
  isbn: "9780156012195",
  materialTypeName: "Book",
  copyCount: 2,
  lastModified: "2026-12-10T14:05:31+08:00",
  checkoutCount: 7,
  lastCheckout: "2026-12-11",
};

test("the titles list draws the field, the order line, Add title, and the table's headings at once, with no row (steps 1, 2, and 4)", () => {
  const html = titlesPage();

  expect(html).toContain(">Titles</h1>");
  expect(html).toMatch(/<a[^>]*href="\/titles\/new"[^>]*>.*Add title<\/a>/);
  expect(html).toContain("Title, author, ISBN, ISSN or barcode</label>");
  expect(html).toMatch(/<input\b[^>]*autofocus/i);
  expect(html).toContain(
    "Newest first, so a title that was just added is at the top.",
  );
  for (const heading of [
    "#",
    "Cover",
    "Title, author and ISBN",
    "Material type",
    "Copies",
    "Checkouts",
    "Last checkout",
    "Last modified",
  ]) {
    expect(html).toMatch(new RegExp(`<th\\b[^>]*>${heading}<`));
  }
  // Brief 027, part 2, step 3: the new columns follow Copies, and "Last
  // modified" takes the place of "Added", the last column.
  expect(html).toMatch(
    />Copies<.*>Checkouts<.*>Last checkout<.*>Last modified</,
  );
  expect(html).not.toMatch(/<th\b[^>]*>Added</);
  expect(html).not.toContain("<td");
  expect(html).not.toMatch(/\sdisabled[=\s>]/);
  // No total before the rows and their count (step 6).
  expect(html).not.toContain("Total:");
});

test("Back to the titles list shows the same text, page, and rows, with the page number only and Next while more titles follow (steps 4, 5, and 7)", () => {
  const html = rememberedTitlesPage("back", "prince", 2, true, [prince]);

  expect(html).toContain('value="prince"');
  expect(html).toContain('href="/titles/42"');
  expect(html).toContain(">The Little Prince</a>");
  expect(html).toContain("Antoine de Saint-Exupéry · 9780156012195");
  expect(html).toContain(">Book</td>");
  expect(html).toContain(">7</td>");
  expect(html).toContain(">2026-12-11</td>");
  expect(html).toContain(">2026-12-10</td>");
  // The row is the 21st of the list, on page 2.
  expect(html).toMatch(/>21<\/td>/);
  // Until the count answers, there is no total (step 6).
  expect(html).toContain(">Page 2</p>");
  expect(html).not.toMatch(/Showing|Page 2 of|Total:/);
  expect(disabled(button(html, "Previous"))).toBe(false);
  expect(disabled(button(html, "Next"))).toBe(false);

  // A new visit to the page starts empty.
  expect(titlesPage("new visit")).not.toContain('value="prince"');
});

test("a first page with fewer titles than the page size shows its rows as the total, and Next is disabled (steps 2, 5, and 6)", () => {
  const html = rememberedTitlesPage("last", "", 1, false, [prince]);

  expect(html).toContain(">Total: 1 title</span>");
  expect(html).toContain(">Showing 1 to 1 of 1. Page 1 of 1.</p>");
  expect(disabled(button(html, "Previous"))).toBe(true);
  expect(disabled(button(html, "Next"))).toBe(true);
});

test("Back to a later page shows the counted total beside the field and below the table, and Next follows the total (steps 2, 5, and 8)", () => {
  const search = { text: "prince", page: 2, pageSize: 20 };
  const run = countToRun({ ...search, hasMore: true, rows: [] }, undefined);
  titleCountMemory.remember("counted", {
    search: run?.search ?? "",
    total: 21,
  });
  const html = rememberedTitlesPage("counted", "prince", 2, true, [prince]);

  expect(html).toMatch(
    /<span[^>]*>Total: 21 titles<\/span><span[^>]*>Newest first, so a title that was just added is at the top.<\/span>/,
  );
  expect(html).toContain(">Showing 21 to 21 of 21. Page 2 of 2.</p>");
  expect(disabled(button(html, "Previous"))).toBe(false);
  expect(disabled(button(html, "Next"))).toBe(true);

  // The count of another history entry is not shown.
  const other = rememberedTitlesPage("other", "prince", 2, true, [prince]);
  expect(other).not.toContain("Total:");
});

test("a search that matches no title and a library without titles show different messages in place of the table (step 6)", () => {
  const noMatch = rememberedTitlesPage("no match", "zzz", 1, false, []);
  expect(noMatch).toContain("No title matches this search.");
  expect(noMatch).not.toContain("<table");

  const noTitles = rememberedTitlesPage("no titles", "", 1, false, []);
  expect(noTitles).toContain("No titles yet.");
  expect(noTitles).not.toContain("<table");
});

test("the field has Advanced search beside it (brief 025, step 4)", () => {
  expect(titlesPage()).toMatch(/<button[^>]*>Advanced search<\/button>/);
});

test("Back to the titles list shows the same form, values, and page of an advanced search (brief 025, step 8)", () => {
  const form = { author: "Saint", copyStatus: "lost" };
  const view = titlesView(
    { text: "", form, page: 2, pageSize: 20 },
    { ok: true, data: { hasMore: false, titles: [prince] } },
  );
  titlesMemory.remember({
    entry: "advanced",
    query: {
      text: "",
      advancedOpen: true,
      form: { ...form, title: "little" },
      applied: { text: "", form, page: 2 },
    },
    list: view.kind === "list" ? view.list : undefined,
  });
  const html = titlesPage("advanced");

  // The form replaces the field, with the values that staff typed.
  expect(html).not.toContain("Title, author, ISBN, ISSN or barcode</label>");
  expect(html).toMatch(/<button[^>]*type="submit"[^>]*>Search<\/button>/);
  expect(html).toMatch(/<button[^>]*>Clear<\/button>/);
  expect(html).toMatch(/<button[^>]*>Simple search<\/button>/);
  expect(html).toContain('value="Saint"');
  expect(html).toContain('value="little"');
  expect(html).toMatch(/<option[^>]*value="lost" selected=""/);
  // The page and its rows are those of the last search.
  expect(html).toContain(">The Little Prince</a>");
  expect(html).toMatch(/>21<\/td>/);
  expect(html).toContain(">Page 2</p>");
});
