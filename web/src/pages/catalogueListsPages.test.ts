import { createElement, type ReactElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter, Route, Routes } from "react-router";
import { expect, test } from "vitest";
import { Sidebar } from "@/app/Sidebar";
import type { TitleRecord } from "@/titles/answers";
import { editTitleChoices } from "@/titles/editTitle";
import { TitleCopies } from "@/titles/TitleCopies";
import { fillInFieldsReason } from "@/lib/saveButton";
import { AddTitlePage } from "./AddTitlePage";
import { CatalogueListsPage } from "./CatalogueListsPage";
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

test("the page shows Publishers and Sources, then Series and Tags, each with Name, an add field, and the table #, Name, and Actions, with only Add disabled (brief 026, steps 1 to 3, and brief 033, step 1)", () => {
  const html = page(
    "/catalogue-lists",
    "/catalogue-lists",
    createElement(CatalogueListsPage),
  );

  expect(html).toContain(">Catalogue lists</h1>");
  const order = [
    ">Publishers</h2>",
    ">Sources</h2>",
    ">Series</h2>",
    ">Tags</h2>",
  ].map((heading) => html.indexOf(heading));
  expect(order[0]).toBeGreaterThan(-1);
  expect([...order].sort((a, b) => a - b)).toEqual(order);
  // Two rows: the first row ends between Sources and Series.
  const rows = html.split(/<div class="flex items-start gap-8">/).slice(1);
  expect(rows).toHaveLength(2);
  expect(rows[0]).toContain(">Publishers</h2>");
  expect(rows[0]).toContain(">Sources</h2>");
  expect(rows[1]).toContain(">Series</h2>");
  expect(rows[1]).toContain(">Tags</h2>");

  const sections = order.map((start, index) =>
    html.slice(start, order[index + 1]),
  );
  for (const section of sections) {
    expect(section).toMatch(/<label\b[^>]*>Name<\/label>/);
    // The search field, then the field and "Add", then the table.
    expect(section.indexOf(">Name</label>")).toBeLessThan(
      section.indexOf(">Add</button>"),
    );
    expect(section.indexOf(">Add</button>")).toBeLessThan(
      section.indexOf("<table"),
    );
    expect(headings(section)).toEqual(["#", "Name", "Actions"]);
    // "Add" is disabled while the name is empty, and the line says why (FE-007).
    expect(section).toMatch(/<button\b[^>]*\sdisabled=""[^>]*>Add<\/button>/);
    expect(section).toContain(fillInFieldsReason);
    expect(section).not.toContain("This field is required.");
  }
  for (const label of [
    "New publisher",
    "New source",
    "New series",
    "New tag",
  ]) {
    expect(html).toMatch(
      new RegExp(`<label\\b[^>]*>${label}<span[^>]*>\\*</span>`),
    );
  }
  expect(html.match(/\sdisabled=""/g)).toHaveLength(4);
  expect(html).not.toContain("Loading");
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

  const publisherId = /<label\b[^>]*for="([^"]+)"[^>]*>Publisher<\/label>/.exec(
    html,
  )?.[1];
  expect(publisherId).toBeDefined();
  const input = new RegExp(
    `<input\\b[^>]*id="${publisherId ?? ""}"[^>]*>`,
  ).exec(html)?.[0];
  expect(input).toContain('role="combobox"');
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

test("Edit title shows the title's publisher in the Publisher box, with the mark when it is not in the list (brief 032, step 7)", () => {
  const record: TitleRecord = {
    id: "42",
    title: "光之書",
    materialType: { id: "BK", name: "Book" },
    isbn: null,
    classMark: null,
    author: null,
    publisher: { id: "Linking", name: "Linking", inList: false },
    series: null,
    subject: null,
    languages: [],
    tags: [],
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
});
