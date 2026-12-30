import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter, Route, Routes } from "react-router";
import { expect, test, vi } from "vitest";
import { noAnswer } from "@/api/failure";
import { AvailableIcon, CopiesIcon } from "@/components/ColourIcons";
import { iconHtml } from "@/test/iconHtml";
import { typedSearchQuery } from "@/lib/searchQuery";
import type { TitleListEntry } from "@/titles/answers";
import { countToRun, titleCountMemory } from "@/titles/titleCount";
import { useSearchList } from "@/lib/useSearchList";
import {
  titlesMemory,
  titlesPlaceMemory,
  titlesView,
  withNextTitles,
} from "@/titles/titlesList";
import { TitlesPage } from "./TitlesPage";

// The real hook, watched, so that a test sees the page size that the list asks for.
vi.mock("@/lib/useSearchList", { spy: true });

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

/**
 * The page on the history entry `entry`, with the remembered first `titles`
 * for `text`, and `more`, the titles that scrolling added.
 */
function rememberedTitlesPage(
  entry: string,
  text: string,
  hasMore: boolean,
  titles: TitleListEntry[],
  more: TitleListEntry[] = [],
) {
  const view = titlesView(
    { text, page: 1, pageSize: 50 },
    { ok: true, data: { hasMore, titles } },
  );
  const first = view.kind === "list" ? view.list : undefined;
  titlesMemory.remember({ entry, query: typedSearchQuery(text), list: first });
  if (first !== undefined && more.length > 0) {
    const list = withNextTitles(first, {
      ok: true,
      data: { hasMore, titles: more },
    });
    titlesPlaceMemory.remember({ entry, grown: { first, list }, scrollY: 0 });
  }
  return titlesPage(entry);
}

const prince: TitleListEntry = {
  id: "42",
  title: "The Little Prince",
  author: "Antoine de Saint-Exupéry",
  isbn: "9780156012195",
  materialTypeName: "Book",
  copyCount: 2,
  onShelfCount: 1,
  lastModified: "2026-12-10T14:05:31+08:00",
  checkoutCount: 7,
  lastCheckout: "2026-12-11",
};

test("the list first asks for 50 titles, whatever the size of the window (step 5)", () => {
  titlesPage();

  expect(useSearchList).toHaveBeenCalledWith(
    expect.objectContaining({ fixedPageSize: 50 }),
  );
});

test("a title without a copy on the shelf has a grey label, and a title without copies has none (step 4)", () => {
  const lent = { ...prince, onShelfCount: 0 };
  expect(rememberedTitlesPage("lent", "", false, [lent])).toMatch(
    /<span[^>]*bg-muted[^>]*>None on the shelf<\/span>/,
  );

  const bare = { ...lent, copyCount: 0 };
  const html = rememberedTitlesPage("bare", "", false, [bare]);
  expect(html).toMatch(/<span[^>]*>No copies<\/span>/);
  expect(html).not.toContain("on the shelf");
});

test("the titles list draws the field, the order line, and Add title at once, with no card (steps 1, 2, and 4)", () => {
  const html = titlesPage();

  expect(html).toContain(">Titles</h1>");
  expect(html).toMatch(/<a[^>]*href="\/titles\/new"[^>]*>.*Add title<\/a>/);
  expect(html).toContain("Title, author, ISBN, ISSN or barcode</label>");
  expect(html).toMatch(/<input\b[^>]*autofocus/i);
  expect(html).toContain(
    "Newest first, so a title that was just added is at the top.",
  );
  // The list is empty and loading, and it is no longer a table (step 4).
  expect(html).toContain('aria-busy="true"></ul>');
  expect(html).not.toMatch(/<table|<li\b/);
  expect(html).not.toMatch(/\sdisabled[=\s>]/);
  // No total before the rows and their count (step 6).
  expect(html).not.toContain("Total:");
});

test("Back to the titles list shows the same text and every loaded card, without paging (steps 4, 5, 6, and 8)", () => {
  const html = rememberedTitlesPage(
    "back",
    "prince",
    true,
    [prince],
    [{ ...prince, id: "7" }],
  );

  expect(html).toContain('value="prince"');
  expect(html).toContain('href="/titles/42"');
  expect(html).toContain('href="/titles/7"');
  expect(html).toContain(">The Little Prince</a>");
  expect(html).toContain("Antoine de Saint-Exupéry · 9780156012195");
  expect(html.match(/<li\b/g)).toHaveLength(2);
  expect(html).toContain(">Book</div>");
  // Both labels have an icon (brief 015, part 2, step 8).
  expect(html).toContain(`${iconHtml(CopiesIcon, "size-4")}2 copies</span>`);
  expect(html).toMatch(
    /<span[^>]*text-success[^>]*><svg.*?<\/svg>1 on the shelf<\/span>/,
  );
  expect(html).toContain(
    `${iconHtml(AvailableIcon, "size-4")}1 on the shelf</span>`,
  );
  expect(html).toContain(">7 checkouts, last 2026-12-11</div>");
  expect(html).toContain(">Last modified 2026-12-10</div>");
  // Until the count answers, there is no total (step 6).
  expect(html).not.toContain("Total:");
  expect(html).not.toMatch(/Showing|Page \d|Previous|Next/);

  // A new visit to the page starts empty.
  expect(titlesPage("new visit")).not.toContain('value="prince"');
});

test("first titles that are the whole list show their number as the total (steps 2 and 6)", () => {
  const html = rememberedTitlesPage("last", "", false, [prince]);

  expect(html).toContain(">Total: 1 title</span>");
});

test("Back shows the counted total beside the field (steps 2, 6, and 8)", () => {
  const search = { text: "prince", page: 1, pageSize: 50 };
  const run = countToRun({ ...search, hasMore: true, rows: [] }, undefined);
  titleCountMemory.remember("counted", {
    search: run?.search ?? "",
    total: 121,
  });
  const html = rememberedTitlesPage("counted", "prince", true, [prince]);

  expect(html).toMatch(
    /<span[^>]*>Total: 121 titles<\/span><span[^>]*>Newest first, so a title that was just added is at the top.<\/span>/,
  );

  // The count of another history entry is not shown.
  const other = rememberedTitlesPage("other", "prince", true, [prince]);
  expect(other).not.toContain("Total:");
});

test("a load of more titles that failed shows the failure below the cards with Try again, and keeps the cards (steps 5 and 8)", () => {
  rememberedTitlesPage("failed", "prince", true, [prince]);
  const first = titlesMemory.recall("failed")?.list;
  if (first === undefined) {
    throw new Error("The page remembers no list.");
  }
  const list = withNextTitles(first, { ok: false, failure: noAnswer });
  titlesPlaceMemory.remember({
    entry: "failed",
    grown: { first, list },
    scrollY: 0,
  });

  expect(titlesPage("failed")).toMatch(
    /The Little Prince<\/a>.*role="alert".*<button[^>]*>Try again<\/button>/,
  );
});

test("a search that matches no title and a library without titles show different messages in place of the cards (step 7)", () => {
  const noMatch = rememberedTitlesPage("no match", "zzz", false, []);
  expect(noMatch).toContain("No title matches this search.");
  expect(noMatch).not.toContain("<ul");

  const noTitles = rememberedTitlesPage("no titles", "", false, []);
  expect(noTitles).toContain("No titles yet.");
  expect(noTitles).not.toContain("<ul");
});

test("the field has Advanced search beside it (brief 025, step 4)", () => {
  expect(titlesPage()).toMatch(/<button[^>]*>Advanced search<\/button>/);
});

test("Back to the titles list shows the same form, values, and cards of an advanced search (brief 025, step 8)", () => {
  const form = { author: "Saint", copyStatus: "lost" };
  const view = titlesView(
    { text: "", form, page: 1, pageSize: 50 },
    { ok: true, data: { hasMore: false, titles: [prince] } },
  );
  titlesMemory.remember({
    entry: "advanced",
    query: {
      text: "",
      advancedOpen: true,
      form: { ...form, title: "little" },
      applied: { text: "", form, page: 1 },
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
  // The cards are those of the last search.
  expect(html).toContain(">The Little Prince</a>");
});
