import { createElement, type ReactElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter, Route, Routes } from "react-router";
import { expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import { changesSavedState } from "@/patrons/editPatron";
import type { TitleRecord } from "@/titles/answers";
import { CopyEditFailure } from "@/titles/CopyListRow";
import { editTitleChoices, titleRemovedState } from "@/titles/editTitle";
import { EditTitleFailure } from "@/titles/EditTitleForm";
import { CopyRemovalPanel, TitleCopies } from "@/titles/TitleCopies";
import { AddTitlePage } from "./AddTitlePage";
import { EditTitleContent } from "./EditTitlePage";
import { fillInFieldsReason, noChangesReason } from "@/lib/saveButton";
import { expectOnlySaveDisabled } from "@/test/saveButtonHtml";
import { RemoveTitleFailure, TitlePage } from "./TitlePage";

/**
 * The pages of brief 014, part 2, as each draws one state. The server
 * renderer runs no effect and no event, so no load or request starts.
 */

const record: TitleRecord = {
  id: "42",
  title: "光之書",
  materialType: { id: "MAP", name: "MAP" },
  isbn: "9789570812343",
  issn: "0376-4583",
  classMark: "851.486",
  author: "羅智成",
  publisher: null,
  series: null,
  subject: null,
  languages: [{ id: "chi", name: "Chinese" }],
  tags: [{ id: "classic", name: "classic", inList: false }],
  binding: "Leather",
  dateAdded: null,
  lastModified: null,
  checkoutCount: 0,
  lastCheckout: null,
  copies: [],
};

function inRouter(element: ReactElement, path = "/", state?: unknown) {
  return renderToStaticMarkup(
    createElement(
      MemoryRouter,
      {
        initialEntries: [
          { pathname: path, ...(state === undefined ? {} : { state }) },
        ],
      },
      element,
    ),
  );
}

function page(
  path: string,
  pattern: string,
  element: ReactElement,
  state?: unknown,
) {
  return inRouter(
    createElement(
      Routes,
      null,
      createElement(Route, { path: pattern, element }),
    ),
    path,
    state,
  );
}

const edit = (state: Parameters<typeof EditTitleContent>[0]["state"]) =>
  inRouter(
    createElement(EditTitleContent, { state, onTryAgain: () => undefined }),
  );

const button = (html: string, text: string) =>
  new RegExp(`(<button\\b[^>]*>)${text}</button>`).exec(html)?.[1] ?? "";

const serverFailures: [Failure, string][] = [
  [{ kind: "internal", status: 500 }, "Internal error"],
  [{ kind: "internal", status: 502 }, "Internal error"],
  [{ kind: "internal", status: 503 }, "Internal error"],
  [noAnswer, "No answer from Minioasis"],
];

test("the edit page shows Loading… and no form until the title and both lists have loaded (step 1)", () => {
  const html = edit({ kind: "loading" });

  expect(html).toContain("Loading…");
  expect(html).not.toContain("<form");
});

test("a missing title shows Title not found without Try again; another failure offers Try again (step 1)", () => {
  const missing = edit({
    kind: "not-found",
    failure: {
      kind: "problem",
      status: 404,
      title: "Title not found",
      detail: "No title was found with identifier 42.",
      code: "titles.not_found",
    },
  });
  expect(missing).toContain("Title not found");
  expect(missing).not.toContain("Try again");

  const failed = edit({ kind: "failed", failure: noAnswer });
  expect(failed).toContain("No answer from Minioasis");
  expect(button(failed, "Try again")).not.toBe("");
});

test("the edit form holds the title's values, selects a value that is not in its list, and has Save changes and Cancel, but no photo or copies (step 1)", () => {
  const html = edit({
    kind: "ready",
    title: record,
    choices: editTitleChoices(
      record,
      [{ id: "BK", name: "Book" }],
      [{ id: "chi", name: "Chinese" }],
    ),
  });

  expect(html).toMatch(/<input\b[^>]*value="光之書"/);
  expect(html).toMatch(/<input\b[^>]*value="851.486"/);
  expect(html).toMatch(
    /<option\b[^>]*value="MAP" selected="">MAP \(not in the list\)<\/option>/,
  );
  expect(html).toMatch(
    /<option\b[^>]*value="Leather" selected="">Leather \(not in the list\)<\/option>/,
  );
  // The chosen languages and tags are labels with a "×" (brief 032,
  // part 2, steps 3, 5, and 7).
  expect(html).toContain('aria-label="Remove Chinese"');
  expect(html).not.toContain("chi (not in the list)");
  expect(html).toContain('aria-label="Remove classic (not in the list)"');
  // The title has an ISBN and an author, so neither tick box is ticked.
  expect(html).toMatch(/<input\b[^>]*value="9789570812343"/);
  // The ISSN is filled in from the title (brief 048, part 2, step 1).
  expect(html).toMatch(/<input\b[^>]*value="0376-4583"/);
  expect(html).not.toMatch(/<input\b[^>]*type="checkbox"[^>]*checked/);
  expect(button(html, "Save changes")).toMatch(/type="submit"/);
  expect(html).toMatch(/<a\b[^>]*href="\/titles\/42"[^>]*>Cancel<\/a>/);
  expect(html).not.toContain("Cover photo");
  expect(html).not.toContain("Copies");
  expect(html).not.toContain("This field is required.");
  // Nothing has changed, so Save changes is disabled (FE-007).
  expectOnlySaveDisabled(html, "Save changes", noChangesReason);
});

test.each([
  ["isbn", "This book has no ISBN"],
  ["author", "This title has no author"],
])(
  "Edit title of a title without its %s opens with '%s' ticked and the field disabled (brief 032, part 2, steps 2 and 9)",
  (field, tickLabel) => {
    const html = edit({
      kind: "ready",
      title: { ...record, [field]: null },
      choices: editTitleChoices(record, [{ id: "BK", name: "Book" }], []),
    });

    expect(html).toMatch(
      new RegExp(
        `<input\\b[^>]*type="checkbox"[^>]*checked=""[^>]*>${tickLabel}`,
      ),
    );
    const emptyField = new RegExp(
      `<input\\b[^>]*id="[^"]*-${field}"[^>]*>`,
    ).exec(html)?.[0];
    expect(emptyField).toMatch(/\sdisabled=""/);
    // The disabled text field is the only other disabled element.
    expectOnlySaveDisabled(
      html.replace(emptyField ?? "", ""),
      "Save changes",
      noChangesReason,
    );
  },
);

test("after a server failure or no usable answer to Save changes, the failure is followed by the line about saving again (step 3)", () => {
  for (const [failure, shown] of serverFailures) {
    const html = renderToStaticMarkup(
      createElement(EditTitleFailure, { failure }),
    );
    expect(html).toContain(shown);
    expect(html).toContain(
      "The changes may not have been saved. Choose Save changes again: saving the same values twice is safe.",
    );
  }

  const refused = renderToStaticMarkup(
    createElement(EditTitleFailure, {
      failure: {
        kind: "problem",
        status: 400,
        title: "Invalid ISBN",
        detail: "The ISBN is not valid. Check each digit against the book.",
        code: "titles.invalid_isbn",
      },
    }),
  );
  expect(refused).toContain("Invalid ISBN");
  expect(refused).not.toContain("may not have been saved");
});

test("the title's page has Edit and Remove title, and shows Changes saved only after a save (steps 1 and 2)", () => {
  const plain = page("/titles/42", "/titles/:id", createElement(TitlePage));
  expect(plain).toMatch(/<a\b[^>]*href="\/titles\/42\/edit"[^>]*>Edit<\/a>/);
  expect(button(plain, "Remove title")).not.toBe("");
  expect(plain).not.toContain("Changes saved");
  // Only the empty form "Add a copy" has its button disabled (FE-007).
  expectOnlySaveDisabled(plain, "Add copy", fillInFieldsReason);

  const saved = page(
    "/titles/42",
    "/titles/:id",
    createElement(TitlePage),
    changesSavedState,
  );
  expect(saved).toContain("Changes saved");
});

test("each copy row has one button, Action, that names the copy (brief 055, step 1)", () => {
  const html = renderToStaticMarkup(
    createElement(TitleCopies, {
      titleId: "42",
      copies: [
        {
          id: "17",
          barcode: "B000123",
          shelfMark: null,
          source: null,
          price: null,
          status: ["available"],
          borrower: null,
          checkoutCount: 0,
          lastCheckout: null,
          dateAdded: null,
          lastModified: null,
        },
        {
          id: "18",
          barcode: "B000124",
          shelfMark: "851.486",
          source: { id: "4", name: "Popular Bookshop", inList: true },
          price: null,
          status: ["available"],
          borrower: null,
          checkoutCount: 0,
          lastCheckout: null,
          dateAdded: null,
          lastModified: null,
        },
      ],
      busy: false,
      reloadFailure: undefined,
      onCopiesChanged: () => undefined,
    }),
  );

  for (const barcode of ["B000123", "B000124"]) {
    expect(html).toMatch(
      new RegExp(
        `<button\\b[^>]*aria-label="Action: copy ${barcode}"[^>]*>Action<`,
      ),
    );
  }
  const rows = html.split(/<tr\b/).slice(-2);
  for (const row of rows) {
    expect(row.match(/<button\b/g)).toHaveLength(1);
  }
  // Only the empty form "Add a copy" has its button disabled (FE-007).
  expectOnlySaveDisabled(html, "Add copy", fillInFieldsReason);
});

test("the copies table shows the column Borrower after Status, with the borrower of a copy on loan as a link to the patron's page and an empty cell otherwise (brief 027, step 4)", () => {
  const copy = {
    shelfMark: null,
    source: null,
    price: null,
    checkoutCount: 1,
    lastCheckout: null,
    dateAdded: null,
    lastModified: null,
  };
  const html = inRouter(
    createElement(TitleCopies, {
      titleId: "42",
      copies: [
        {
          ...copy,
          id: "17",
          barcode: "B000123",
          status: ["checked_out"],
          borrower: { id: "5", cardNumber: "123", name: "Ali bin Ahmad" },
        },
        {
          ...copy,
          id: "18",
          barcode: "B000124",
          status: ["available"],
          borrower: null,
        },
      ],
      busy: false,
      reloadFailure: undefined,
      onCopiesChanged: () => undefined,
    }),
  );

  const headings = [...html.matchAll(/<th\b[^>]*>(.*?)<\/th>/g)].map(
    ([, heading = ""]) => heading.replace(/<[^>]*>/g, ""),
  );
  expect(headings.slice(5, 8)).toEqual(["Status", "Borrower", "Checkouts"]);
  const cells = (row: string) =>
    [...row.matchAll(/<td\b[^>]*>(.*?)<\/td>/g)].map(([, cell]) => cell);
  const [onLoan = [], onShelf = []] = html.split(/<tr\b/).slice(-2).map(cells);
  expect(onLoan[6]).toMatch(
    /^<a\b[^>]*href="\/patrons\/5"[^>]*>Ali bin Ahmad \(0123\)<\/a>$/,
  );
  expect(onShelf[6]).toBe("");
});

test("after a copy's Save, a refusal shows as it is, and a server failure or no usable answer adds 'Choose Save again' (step 4)", () => {
  const refused = renderToStaticMarkup(
    createElement(CopyEditFailure, {
      view: {
        kind: "refused",
        failure: {
          kind: "problem",
          status: 409,
          title: "Barcode already in use",
          code: "titles.barcode_in_use",
        },
      },
    }),
  );
  expect(refused).toContain("Barcode already in use");
  expect(refused).not.toContain("Choose Save again");

  for (const [failure, shown] of serverFailures) {
    const html = renderToStaticMarkup(
      createElement(CopyEditFailure, { view: { kind: "unknown", failure } }),
    );
    expect(html).toContain(shown);
    expect(html).toContain(
      "The change may not have been saved. Choose Save again.",
    );
  }
});

test("above the list, a removal shows Copy removed, a refusal its text, and a server failure the line about removing again (step 5)", () => {
  const draw = (view: Parameters<typeof CopyRemovalPanel>[0]["view"]) =>
    renderToStaticMarkup(createElement(CopyRemovalPanel, { view }));

  expect(draw({ kind: "none" })).toBe("");
  expect(draw({ kind: "removed" })).toContain("Copy removed");

  const onLoan = draw({
    kind: "refused",
    reloads: false,
    failure: {
      kind: "problem",
      status: 409,
      title: "Copy on loan",
      detail: "This copy is on loan. Check it in first.",
      code: "titles.copy_on_loan",
    },
  });
  expect(onLoan).toContain("This copy is on loan. Check it in first.");
  expect(onLoan).not.toContain("may have been removed");

  for (const [failure, shown] of serverFailures) {
    const html = draw({ kind: "unknown", failure });
    expect(html).toContain(shown);
    expect(html).toContain(
      "The copy may have been removed. If it is still in the list, choose Remove again.",
    );
  }
});

test("a title with copies shows Remove its copies first; a server failure or no usable answer adds the line about reloading (step 6)", () => {
  const hasCopies = renderToStaticMarkup(
    createElement(RemoveTitleFailure, {
      failure: {
        kind: "problem",
        status: 409,
        title: "Title has copies",
        detail: "Remove its copies first.",
        code: "titles.has_copies",
      },
    }),
  );
  expect(hasCopies).toContain("Remove its copies first.");
  expect(hasCopies).not.toContain("may have been removed");

  for (const [failure, shown] of serverFailures) {
    const html = renderToStaticMarkup(
      createElement(RemoveTitleFailure, { failure }),
    );
    expect(html).toContain(shown);
    expect(html).toContain(
      "The title may have been removed. Reload the page to see.",
    );
  }
});

test("after a title is removed, the add title page shows Title removed (step 6)", () => {
  const removed = page(
    "/titles/new",
    "/titles/new",
    createElement(AddTitlePage),
    titleRemovedState,
  );
  expect(removed).toContain("Title removed");

  const plain = page("/titles/new", "/titles/new", createElement(AddTitlePage));
  expect(plain).not.toContain("Title removed");
});
