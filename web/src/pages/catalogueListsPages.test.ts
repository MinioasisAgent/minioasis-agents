import { createElement, type ReactElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter, Route, Routes } from "react-router";
import { expect, test } from "vitest";
import { Sidebar } from "@/app/Sidebar";
import {
  PublishersIcon,
  SeriesIcon,
  SourcesIcon,
  TagsIcon,
} from "@/components/ColourIcons";
import { iconHtml } from "@/test/iconHtml";
import type { TitleRecord } from "@/titles/answers";
import { editTitleChoices } from "@/titles/editTitle";
import { TitleCopies } from "@/titles/TitleCopies";
import { fillInFieldsReason } from "@/lib/saveButton";
import { AddTitlePage } from "./AddTitlePage";
import { CatalogueListsPage } from "./CatalogueListsPage";
import { catalogueTabMemory } from "@/catalogueLists/catalogueLists";
import { EditTitleContent } from "./EditTitlePage";
import { TitlePage } from "./TitlePage";

/**
 * The screens of brief 026, part 2, as each draws before any answer arrives.
 * The server renderer runs no effect, so no search starts.
 */

function page(path: string, pattern: string, element: ReactElement) {
  return renderToStaticMarkup(
    createElement(
      MemoryRouter,
      { initialEntries: [path] },
      createElement(
        Routes,
        null,
        createElement(Route, { path: pattern, element }),
      ),
    ),
  );
}

/** The opening tag of the input that the label `label` names. */
function labelledInput(html: string, label: string) {
  const id = new RegExp(
    `<label\\b[^>]*for="([^"]+)"[^>]*>${label}</label>`,
  ).exec(html)?.[1];
  expect(id).toBeDefined();
  return new RegExp(`<input\\b[^>]*id="${id ?? ""}"[^>]*>`).exec(html)?.[0];
}

const headings = (html: string) =>
  [...html.matchAll(/<th\b[^>]*>(?:<[^>]*>)*([^<]*)</g)].map(
    (match) => match[1],
  );

test("the group Settings has Catalogue lists below Patron types (step 1)", () => {
  const html = renderToStaticMarkup(
    createElement(MemoryRouter, null, createElement(Sidebar)),
  );

  const settings = html.indexOf(">Settings<");
  const patronTypes = html.indexOf('href="/patron-types"');
  const catalogueLists = html.search(
    /<a\b[^>]*href="\/catalogue-lists"[^>]*>.*?Catalogue lists<\/a>/,
  );
  expect(patronTypes).toBeGreaterThan(settings);
  expect(catalogueLists).toBeGreaterThan(patronTypes);
});

test("the page shows the tabs Publishers, Sources, Series, and Tags, with only Publishers' list: Name, an add field, and the table #, Name, and Actions, with Add disabled (brief 026, steps 1 to 3, brief 033, step 1, brief 035, step 4, and brief 015, step 8)", () => {
  const html = page(
    "/catalogue-lists",
    "/catalogue-lists",
    createElement(CatalogueListsPage),
  );

  expect(html).toContain(">Catalogue lists</h1>");
  const tabs = [
    ...html.matchAll(
      /<button\b[^>]*role="tab"[^>]*aria-selected="(true|false)"[^>]*><span[^>]*>(<svg.*?<\/svg>)([^<]*)<\/span><\/button>/g,
    ),
  ].map((match) => [match[2], match[3], match[1]]);
  expect(tabs).toEqual([
    [iconHtml(PublishersIcon), "Publishers", "true"],
    [iconHtml(SourcesIcon), "Sources", "false"],
    [iconHtml(SeriesIcon), "Series", "false"],
    [iconHtml(TagsIcon), "Tags", "false"],
  ]);
  // The tab names the list, so the list has no heading of its own.
  expect(html).not.toContain("<h2");
  const panel = html.slice(html.indexOf('role="tabpanel"'));
  expect(panel).toMatch(/<section\b[^>]*aria-label="Publishers"/);
  expect(panel).toMatch(/<label\b[^>]*>Name<\/label>/);
  // The search field, then the field and "Add", then the table.
  expect(panel.indexOf(">Name</label>")).toBeLessThan(
    panel.indexOf(">Add</button>"),
  );
  expect(panel.indexOf(">Add</button>")).toBeLessThan(panel.indexOf("<table"));
  expect(headings(panel)).toEqual(["#", "Name", "Actions"]);
  // "Add" is disabled while the name is empty, and the line says why (FE-007).
  expect(panel).toMatch(/<button\b[^>]*\sdisabled=""[^>]*>Add<\/button>/);
  expect(panel).toContain(fillInFieldsReason);
  expect(panel).not.toContain("This field is required.");
  expect(panel).toMatch(/<label\b[^>]*>New publisher<span[^>]*>\*<\/span>/);
  for (const other of ["New source", "New series", "New tag"]) {
    expect(html).not.toContain(other);
  }
  expect(html.match(/\sdisabled=""/g)).toHaveLength(1);
  expect(html).not.toContain("Loading");
});

test("the page shows again the tab that staff last chose on the same history entry, and Publishers on a new one (brief 035, step 5)", () => {
  const memory = catalogueTabMemory();
  expect(memory.recall("a")).toBe("publishers");
  memory.remember("a", "series");
  expect(memory.recall("a")).toBe("series");
  expect(memory.recall("b")).toBe("publishers");
});

test("Add title shows the cover photo in its own column at the left of the title's fields, with its box and its button (step 9)", () => {
  const html = page("/titles/new", "/titles/new", createElement(AddTitlePage));

  const cover = html.indexOf('aria-label="Cover photo"');
  expect(cover).toBeGreaterThan(-1);
  expect(cover).toBeLessThan(html.indexOf(">Title<"));
  const column = html.slice(cover, html.indexOf(">Title<"));
  expect(column).toContain("No cover photo");
  expect(column).toContain(">Add cover photo</button>");
  // The copies section stays below the fields.
  expect(html.indexOf(">Binding<")).toBeLessThan(html.indexOf(">Copies (0)<"));
});

test("Add title has the Publisher box, and its copies table has Source between Shelf mark and Status (steps 5 and 7)", () => {
  const html = page("/titles/new", "/titles/new", createElement(AddTitlePage));

  const input = labelledInput(html, "Publisher");
  expect(input).toContain('role="combobox"');
  // An empty box says that staff can search or add (brief 035, step 6).
  expect(input).toContain('placeholder="Search or add one"');
  expect(labelledInput(html, "Tags")).toContain(
    'placeholder="Search or add one"',
  );
  // Brief 031, part 2, step 1, adds Price after Source.
  expect(headings(html).slice(-5)).toEqual([
    "Barcode",
    "Shelf mark",
    "Source",
    "Price",
    "Status",
  ]);
  expect(html).toMatch(/<input\b[^>]*aria-label="Source of copy 1"/);
});

test("the title's page has Source after Shelf mark, and Add a copy has the Source box (step 8)", () => {
  const html = page("/titles/42", "/titles/:id", createElement(TitlePage));

  expect(headings(html)).toEqual([
    "#",
    "Barcode",
    "Shelf mark",
    "Source",
    // Brief 031, part 2, step 1.
    "Price",
    "Status",
    // Brief 027, part 2, step 4.
    "Borrower",
    "Checkouts",
    "Last checkout",
    // Brief 034, part 2, step 6.
    "Added",
    "Last modified",
    "Actions",
  ]);
  const form = html.slice(
    html.indexOf(">Add a copy</h3>"),
    html.indexOf("<table"),
  );
  expect(form).toMatch(/<label\b[^>]*>Source<\/label>/);
  expect(form).toMatch(/<input\b[^>]*role="combobox"/);
});

test("each copy row shows its source, and a dash for none (step 8)", () => {
  const html = renderToStaticMarkup(
    createElement(TitleCopies, {
      titleId: "42",
      copies: [
        {
          id: "17",
          barcode: "B1",
          shelfMark: null,
          source: { id: "3", name: "Donation", inList: true },
          price: 45.9,
          status: ["available"],
          borrower: null,
          checkoutCount: 0,
          lastCheckout: null,
          dateAdded: "2026-12-01",
          lastModified: "2026-12-11T16:20:05+08:00",
        },
        {
          id: "18",
          barcode: "B2",
          shelfMark: null,
          source: null,
          price: 45.9,
          status: ["available"],
          borrower: null,
          checkoutCount: 0,
          lastCheckout: null,
          dateAdded: "2026-12-01",
          lastModified: "2026-12-11T16:20:05+08:00",
        },
      ],
      busy: false,
      reloadFailure: undefined,
      onCopiesChanged: () => undefined,
    }),
  );

  expect(html).toMatch(/<td\b[^>]*>Donation<\/td>/);
  // Two shelf marks and one source are dashes; both copies have a price.
  expect(html.match(/<td\b[^>]*>—<\/td>/g)).toHaveLength(3);
});

test("Edit title shows the title's publisher in the Publisher box, with the mark when it is not in the list, and no grey text in Tags while a tag is chosen (brief 032, step 7, and brief 035, step 6)", () => {
  const record: TitleRecord = {
    id: "42",
    title: "光之書",
    materialType: { id: "BK", name: "Book" },
    isbn: null,
    issn: null,
    classMark: null,
    author: null,
    publisher: { id: "Linking", name: "Linking", inList: false },
    series: null,
    subject: null,
    languages: [],
    tags: [{ id: "12", name: "Poetry", inList: true }],
    binding: null,
    dateAdded: null,
    lastModified: null,
    checkoutCount: 0,
    lastCheckout: null,
    copies: [],
  };
  const html = renderToStaticMarkup(
    createElement(
      MemoryRouter,
      null,
      createElement(EditTitleContent, {
        state: {
          kind: "ready",
          title: record,
          choices: editTitleChoices(record, [{ id: "BK", name: "Book" }], []),
        },
        onTryAgain: () => undefined,
      }),
    ),
  );

  expect(html).toMatch(/<input\b[^>]*role="combobox"[^>]*value="Linking"/);
  expect(html).toContain("(not in the list)");
  expect(html).toContain("Poetry");
  expect(labelledInput(html, "Tags")).not.toContain("placeholder=");
});
