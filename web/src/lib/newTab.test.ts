import { createElement, type ReactElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter, Route, Routes } from "react-router";
import { expect, test, vi } from "vitest";
import { Sidebar } from "@/app/Sidebar";
import { LinkedText } from "@/components/LinkedText";
import { HomePage, RecentPatronItem } from "@/pages/HomePage";
import { PatronsPage } from "@/pages/PatronsPage";
import { TitlePage } from "@/pages/TitlePage";
import { patronLink } from "@/patrons/display";
import type { ReadyReservationPage } from "@/reservations/answers";
import type { TitleRecord } from "@/titles/answers";
import { editTitleChoices } from "@/titles/editTitle";
import { EditTitleForm } from "@/titles/EditTitleForm";
import { PartlySavedPanel } from "@/titles/TitleForm";
import { titlePageLink } from "./links";

/**
 * The page of books ready for pickup that the home page's load gives, while a
 * test sets one. The server renderer runs no effect, so no load ever ends;
 * without this, the card "Ready for pickup" draws no "See all".
 */
const ready = vi.hoisted(() => ({
  page: undefined as ReadyReservationPage | undefined,
}));

vi.mock("@/lib/useLoad", async (importOriginal) => {
  const original = await importOriginal<typeof import("@/lib/useLoad")>();
  return {
    ...original,
    useLoad: ((load) =>
      load?.name === "loadReady" && ready.page !== undefined
        ? {
            state: { state: "loaded", data: ready.page },
            reload: () => undefined,
          }
        : original.useLoad(load)) as typeof original.useLoad,
  };
});

/**
 * Brief 052, rule 5: every link to the page of a title or a patron opens in a
 * new tab, and the menu, the home page cards that open a list, and the
 * buttons do not (part 2, step 10, and decision 9).
 */

/** Draws `element` inside a router, as the application does, so that links can draw. */
function draw(element: ReactElement) {
  return renderToStaticMarkup(createElement(MemoryRouter, null, element));
}

/** Draws `element` as the page at `path`, which matches the route `pattern`. */
function drawPage(path: string, pattern: string, element: ReactElement) {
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

/** The opening tag of the one link whose text ends with `text`, after any icon. */
function linkWithText(html: string, text: string) {
  const links = [
    ...html.matchAll(/(<a\b[^>]*>)((?:(?!<\/a>)[\s\S])*?)<\/a>/g),
  ].filter(([, , content = ""]) => content.replace(/<[^>]*>/g, "") === text);
  expect(links).toHaveLength(1);
  return links[0]?.[1] ?? "";
}

/** Checks that the one link with `text` goes to `href` in the same tab. */
function expectSameTabLink(html: string, text: string, href: string) {
  const link = linkWithText(html, text);
  expect(link).toContain(`href="${href}"`);
  expect(link).not.toMatch(newTabPattern);
}

/** The opening tag of each link to `href`. */
const linksTo = (html: string, href: string) =>
  html.match(new RegExp(`<a\\b[^>]*href="${href}"[^>]*>`, "g")) ?? [];

const newTabPattern = /\starget="_blank"/;

/** Checks that each link to `href` in `html` opens a new tab, and that there is one. */
function expectNewTab(html: string, href: string) {
  const links = linksTo(html, href);
  expect(links.length).toBeGreaterThan(0);
  for (const link of links) {
    expect(link).toMatch(newTabPattern);
    expect(link).toContain('rel="noopener noreferrer"');
  }
}

/** Checks that the link to `href` in `html` opens in the same tab, and that there is one. */
function expectSameTab(html: string, href: string) {
  const links = linksTo(html, href);
  expect(links.length).toBeGreaterThan(0);
  for (const link of links) {
    expect(link).not.toMatch(newTabPattern);
  }
}

test("a link to a title's page opens a new tab (step 10)", () => {
  const html = draw(
    createElement(LinkedText, {
      cell: titlePageLink("12", "The Little Prince"),
    }),
  );

  expectNewTab(html, "/titles/12");
});

test("a link to a patron's page opens a new tab (step 10)", () => {
  const html = draw(
    createElement(LinkedText, {
      cell: patronLink({
        id: "42",
        cardNumber: "43",
        name: "Mei Ling Tan",
      }),
    }),
  );

  expectNewTab(html, "/patrons/42");
});

test("a patron of Patrons you opened recently opens a new tab, also from the grey tile (step 10)", () => {
  for (const view of [
    { kind: "patron", name: "Ana Lim", card: "0042" },
    { kind: "unavailable" },
    undefined,
  ] as const) {
    const html = draw(
      createElement(RecentPatronItem, {
        id: "42",
        view,
        onTryAgain: () => undefined,
      }),
    );

    expectNewTab(html, "/patrons/42");
  }
});

test("Open the title's page on Add title opens a new tab (step 10, and brief 013)", () => {
  const html = draw(
    createElement(PartlySavedPanel, {
      title: { titleId: "12", photoNotSaved: false, checkFailed: false },
      saved: 1,
      total: 2,
    }),
  );

  expectNewTab(html, "/titles/12");
});

test("no entry of the left menu opens a new tab (step 10)", () => {
  const html = draw(createElement(Sidebar));

  for (const href of ["/", "/patrons", "/patrons/new", "/titles", "/history"]) {
    expectSameTab(html, href);
  }
  expect(html).not.toMatch(newTabPattern);
});

test("the home page's cards that open a list and its buttons open in the same tab (step 10)", () => {
  const html = draw(createElement(HomePage));

  // The count card "Ready for pickup", and the card link "Open History".
  // "See all" draws only with data, so the next test checks it.
  expectSameTab(html, "/ready-for-pickup");
  expectSameTab(html, "/history");
  // The buttons "Add patron" and "Add title".
  expect(html).toMatch(
    /<a\b[^>]*href="\/patrons\/new"[^>]*>.*?Add patron<\/a>/s,
  );
  expectSameTab(html, "/patrons/new");
  expectSameTab(html, "/titles/new");
});

test("See all on the home card Ready for pickup opens in the same tab (step 10)", () => {
  ready.page = { total: 7, reservations: [] };
  try {
    const html = draw(createElement(HomePage));

    expectSameTabLink(html, "See all 7", "/ready-for-pickup");
  } finally {
    ready.page = undefined;
  }
});

test("Add patron on the Patrons list opens in the same tab (step 10)", () => {
  const html = drawPage("/patrons", "/patrons", createElement(PatronsPage));

  expectSameTabLink(html, "Add patron", "/patrons/new");
});

test("Edit on a title's page opens in the same tab (step 10)", () => {
  const html = drawPage("/titles/12", "/titles/:id", createElement(TitlePage));

  expectSameTabLink(html, "Edit", "/titles/12/edit");
});

test("Cancel on Edit title opens in the same tab (step 10)", () => {
  const title: TitleRecord = {
    id: "12",
    title: "The Little Prince",
    materialType: null,
    isbn: null,
    issn: null,
    classMark: null,
    author: null,
    publisher: null,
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
  const html = draw(
    createElement(EditTitleForm, {
      title,
      choices: editTitleChoices(title, [], []),
    }),
  );

  expectSameTabLink(html, "Cancel", "/titles/12");
});
