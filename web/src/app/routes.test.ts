import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter, Routes } from "react-router";
import { expect, test } from "vitest";
import { pageRoutes } from "@/App";

/** The page that an address shows, without the app shell. */
function pageAt(path: string): string {
  return renderToStaticMarkup(
    createElement(
      MemoryRouter,
      { initialEntries: [path] },
      createElement(Routes, null, pageRoutes),
    ),
  );
}

test.each([
  ["/patrons", ">Patrons</h1>"],
  ["/patrons/new", ">Add patron</h1>"],
  ["/patrons/42", ">Patron</h1>"],
  ["/telegram", ">Telegram</h1>"],
  ["/patron-types", ">Patron types</h1>"],
  ["/catalogue-lists", ">Catalogue lists</h1>"],
  ["/titles", ">Titles</h1>"],
  ["/batch-covers", ">Batch upload covers</h1>"],
  ["/ready-for-pickup", ">Ready for pickup</h1>"],
  ["/history", ">History</h1>"],
  ["/money", ">Money</h1>"],
])("%s shows its page (brief 015, part 2, step 5)", (path, heading) => {
  expect(pageAt(path)).toContain(heading);
});

test.each([
  "/members",
  "/members/new",
  "/members/42",
  "/members/42/edit",
  "/member-types",
  "/patrons/42/edit",
])("the old address %s shows Page not found", (path) => {
  expect(pageAt(path)).toContain(">Page not found</h1>");
});
