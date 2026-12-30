import { createElement, type ReactElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter, Route, Routes } from "react-router";
import { expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import { CopiesIcon } from "@/components/ColourIcons";
import { sectionIconHtml } from "@/test/iconHtml";
import { Sidebar } from "@/app/Sidebar";
import { titleAddedState } from "@/titles/saveTitle";
import { TitleSaveFailure } from "@/titles/TitleForm";
import { AddTitleContent, AddTitlePage } from "./AddTitlePage";
import { TitlePage } from "./TitlePage";
import { fillInFieldsReason } from "@/lib/saveButton";
import { expectOnlySaveDisabled } from "@/test/saveButtonHtml";

/**
 * The pages of brief 013, part 2, as each draws before any answer arrives.
 * The server renderer runs no effect, so no load starts.
 */

function page(
  path: string,
  pattern: string,
  element: ReactElement,
  state?: unknown,
) {
  return renderToStaticMarkup(
    createElement(
      MemoryRouter,
      {
        initialEntries: [
          { pathname: path, ...(state === undefined ? {} : { state }) },
        ],
      },
      createElement(
        Routes,
        null,
        createElement(Route, { path: pattern, element }),
      ),
    ),
  );
}

const openingTags = (html: string, tag: string) =>
  html.match(new RegExp(`<${tag}\\b[^>]*>`, "g")) ?? [];

const button = (html: string, text: string) =>
  new RegExp(`(<button\\b[^>]*>)${text}</button>`).exec(html)?.[1] ?? "";

/**
 * Besides Add title, the add title page disables only "Remove selected"
 * while no row is selected (brief 019, part 2, step 3).
 */
function expectOnlyAddTitleDisabled(html: string) {
  const remove = button(html, "Remove selected");
  expect(remove).toMatch(/\sdisabled[=\s>]/);
  expectOnlySaveDisabled(
    html.replace(`${remove}Remove selected</button>`, ""),
    "Add title",
    fillInFieldsReason,
  );
}

test("the sidebar has the group Catalogue with Titles above Add title, between Circulation and Settings (step 1, and brief 010, step 1)", () => {
  const html = renderToStaticMarkup(
    createElement(MemoryRouter, null, createElement(Sidebar)),
  );

  const circulation = html.indexOf(">Circulation<");
  const catalogue = html.indexOf(">Catalogue<");
  const settings = html.indexOf(">Settings<");
  expect(circulation).toBeGreaterThan(-1);
  expect(catalogue).toBeGreaterThan(circulation);
  expect(settings).toBeGreaterThan(catalogue);
  expect(html).toMatch(/<a\b[^>]*href="\/titles\/new"[^>]*>.*Add title<\/a>/);
  const titles = html.search(/<a\b[^>]*href="\/titles"[^>]*>.*?Titles<\/a>/);
  expect(titles).toBeGreaterThan(catalogue);
  expect(titles).toBeLessThan(html.indexOf('href="/titles/new"'));
});

test("the add title page draws the whole form and one copy row at once, without a list of titles, with only Add title disabled (step 2, and brief 010, step 8)", () => {
  const html = page("/titles/new", "/titles/new", createElement(AddTitlePage));

  expect(html).toContain(">Add title</h1>");
  // The fields in the order of brief 032, part 2, step 1, with ISSN after
  // ISBN (brief 048, part 2, step 1).
  let previous = -1;
  for (const label of [
    "Title",
    "Material type",
    "ISBN",
    "ISSN",
    "Class mark",
    "Author",
    "Publisher",
    "Series",
    "Subject",
    "Languages",
    "Tags",
    "Binding",
  ]) {
    // A required field's label ends with its mark " *" (FE-007).
    const at = html.search(
      new RegExp(`<label\\b[^>]*>${label}(<span[^>]*>\\*</span>)?</label>`),
    );
    expect(at).toBeGreaterThan(previous);
    previous = at;
  }
  // ISBN is required until "This book has no ISBN" is ticked (brief 032,
  // part 2, step 2).
  expect(html).toMatch(/<label\b[^>]*>ISBN<span[^>]*>\*<\/span><\/label>/);
  expect(html).toMatch(
    /<input\b[^>]*type="checkbox"[^>]*>This book has no ISBN<\/label>/,
  );
  // So is Author until "This title has no author" is ticked, and Languages
  // always is (brief 032, part 2, steps 3 and 9).
  expect(html).toMatch(/<label\b[^>]*>Author<span[^>]*>\*<\/span><\/label>/);
  expect(html).toMatch(
    /<input\b[^>]*type="checkbox"[^>]*>This title has no author<\/label>/,
  );
  expect(html).toMatch(/<label\b[^>]*>Languages<span[^>]*>\*<\/span><\/label>/);
  const languagesField = openingTags(html, "input").find((tag) =>
    /id="[^"]*-languageIds"/.test(tag),
  );
  expect(languagesField).toContain('aria-required="true"');
  // ISSN follows the tick box and is not required (brief 048, part 2,
  // step 1).
  expect(html.indexOf("This book has no ISBN</label>")).toBeLessThan(
    html.search(/<label\b[^>]*>ISSN<\/label>/),
  );
  expect(html).toContain("Cover photo");
  expect(button(html, "Add cover photo")).not.toBe("");
  // The bordered section "Copies" with one empty row (brief 019, step 1).
  expect(html).toContain(`${sectionIconHtml(CopiesIcon)}Copies (0)</h2>`);
  expect(html.indexOf(">Remove selected</button>")).toBeLessThan(
    html.indexOf(">Add copy</button>"),
  );
  for (const heading of ["#", "Barcode", "Shelf mark", "Status"]) {
    expect(html).toMatch(new RegExp(`<th\\b[^>]*>${heading}<`));
  }
  expect(
    openingTags(html, "input").filter((tag) =>
      /aria-label="Barcode of copy/.test(tag),
    ),
  ).toHaveLength(1);
  expect(html).toContain('aria-label="Select copy 1"');
  expect(html).toContain('aria-label="Select every copy that is not saved"');
  expect(button(html, "Add title")).toMatch(/type="submit"/);
  // The lists hold only their placeholder until they arrive; Binding is fixed.
  expect(openingTags(html, "option")).toHaveLength(2 + 4);
  expect(html).not.toContain("Recently added titles");
  expect(html).not.toContain("Loading");
  expect(html).not.toContain("This field is required.");
  expectOnlyAddTitleDisabled(html);
});

test("no material types shows the message in place of the form; a failed list shows Try again above it (step 4)", () => {
  const draw = (lists: Parameters<typeof AddTitleContent>[0]["lists"]) =>
    renderToStaticMarkup(
      createElement(
        MemoryRouter,
        null,
        createElement(AddTitleContent, {
          lists,
          onTryAgain: () => undefined,
        }),
      ),
    );

  const empty = draw({ kind: "empty" });
  expect(empty).toContain("No material types are set up. Tell the maintainer.");
  expect(empty).not.toContain("<form");

  const failed = draw({ kind: "failed", failure: noAnswer });
  expect(failed).toContain("No answer from Minioasis");
  expect(failed.indexOf(">Try again</button>")).toBeLessThan(
    failed.indexOf("<form"),
  );
  expectOnlyAddTitleDisabled(failed);
});

const mayHaveBeenAdded =
  "The title may have been added. Look for it at the top of Titles. If it is not there, choose Add title again.";

test("after a server failure or no usable answer to the title, the form's failure is followed by the line about Titles (step 9, as brief 010, step 8, changes it)", () => {
  for (const [failure, shown] of [
    [{ kind: "internal", status: 500 }, "Internal error"],
    [{ kind: "internal", status: 502 }, "Internal error"],
    [{ kind: "internal", status: 503 }, "Internal error"],
    [noAnswer, "No answer from Minioasis"],
  ] satisfies [Failure, string][]) {
    const html = renderToStaticMarkup(
      createElement(TitleSaveFailure, { failure }),
    );

    expect(html).toContain(shown);
    expect(html).toContain(mayHaveBeenAdded);
  }
});

test("after a refused title, the form's failure has no line about Titles (step 9)", () => {
  const html = renderToStaticMarkup(
    createElement(TitleSaveFailure, {
      failure: {
        kind: "problem",
        status: 400,
        title: "Invalid ISBN",
        code: "titles.invalid_isbn",
      },
    }),
  );

  expect(html).toContain("Invalid ISBN");
  expect(html).not.toContain("The title may have been added.");
});

test("the title's page draws its labels, cover box, copies, and Add a copy at once, with only Add copy disabled (step 10)", () => {
  const html = page("/titles/42", "/titles/:id", createElement(TitlePage));

  expect(html).toContain(">Title</h1>");
  // Brief 048, part 2, step 3, adds ISSN to the 15 labels.
  expect(openingTags(html, "dt")).toHaveLength(16);
  expect(html).not.toMatch(/<dd\b[^>]*>[^<]/);
  expect(html).toContain(">Copies</h2>");
  expect(html).toMatch(/<th\b[^>]*>#</);
  expect(html).toMatch(/<th\b[^>]*>Barcode</);
  expect(html).toMatch(/<th\b[^>]*>Shelf mark</);
  expect(html).toContain(">Add a copy</h3>");
  // The form "Add a copy" stands above the copies (brief 019, step 11).
  expect(html.indexOf(">Add a copy</h3>")).toBeLessThan(html.indexOf("<table"));
  expect(button(html, "Add copy")).toMatch(/type="submit"/);
  expect(html).not.toContain("Title added");
  expect(html).not.toContain("Loading");
  expectOnlySaveDisabled(html, "Add copy", fillInFieldsReason);
});

test("after an add, the title's page shows Title added (brief 019, step 6)", () => {
  const html = page(
    "/titles/42",
    "/titles/:id",
    createElement(TitlePage),
    titleAddedState(false),
  );

  expect(html).toContain("Title added");
  expect(html).not.toContain("The photo was not saved.");
});

test("after an add whose photo was not saved, Title added says so (brief 019, step 9)", () => {
  const html = page(
    "/titles/42",
    "/titles/:id",
    createElement(TitlePage),
    titleAddedState(true),
  );

  expect(html).toContain(">Title added<");
  expect(html).toContain(
    "The photo was not saved. Add it again on the title&#x27;s page.",
  );
});
