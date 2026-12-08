import { createElement, type FunctionComponent } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter, Route, Routes } from "react-router";
import { expect, test } from "vitest";
import { noAnswer } from "@/api/failure";
import type { MemberType } from "@/members/answers";
import { rememberSearch, searchView } from "@/members/memberSearch";
import { AddMemberContent, AddMemberPage } from "./AddMemberPage";
import { FindMemberPage } from "./FindMemberPage";
import { MemberPage } from "./MemberPage";
import { MemberTypesPage, MemberTypesTable } from "./MemberTypesPage";

/**
 * The HTML that a page draws before any answer arrives. The server renderer
 * runs no effect, so no load starts: this is the page's first render.
 */
function firstRender(path: string, pattern: string, page: FunctionComponent) {
  return renderToStaticMarkup(
    createElement(
      MemoryRouter,
      { initialEntries: [path] },
      createElement(
        Routes,
        null,
        createElement(Route, { path: pattern, element: createElement(page) }),
      ),
    ),
  );
}

/** The opening tag of each element named `tag`. */
const openingTags = (html: string, tag: string) =>
  html.match(new RegExp(`<${tag}\\b[^>]*>`, "g")) ?? [];

/** The opening tag of the button whose text is `text`. */
const button = (html: string, text: string) =>
  new RegExp(`(<button\\b[^>]*>)${text}</button>`).exec(html)?.[1] ?? "";

const disabled = (tag: string) => /\sdisabled[=\s>]/.test(tag);

test("the add member page draws the whole form at once, and cannot be sent before the lists arrive", () => {
  const html = firstRender("/members/new", "/members/new", AddMemberPage);

  expect(html).not.toContain("Loading");
  expect(html).toContain("First name");
  const selects = openingTags(html, "select");
  expect(selects).toHaveLength(2);
  expect(selects.every(disabled)).toBe(true);
  expect(html).not.toContain("Enrolment fee");
  expect(disabled(button(html, "Add member"))).toBe(true);
  // The text fields can be typed in meanwhile.
  expect(openingTags(html, "input").some(disabled)).toBe(false);
});

test("when the lists fail to load, the add member form stays, with the failure and Try again above it", () => {
  const html = renderToStaticMarkup(
    createElement(
      MemoryRouter,
      null,
      createElement(AddMemberContent, {
        lists: { kind: "failed", failure: noAnswer },
        onTryAgain: () => undefined,
      }),
    ),
  );

  expect(html.indexOf(">Try again</button>")).toBeGreaterThan(-1);
  expect(html.indexOf(">Try again</button>")).toBeLessThan(
    html.indexOf("<form"),
  );
  expect(html).toContain("First name");
  expect(openingTags(html, "select").every(disabled)).toBe(true);
  expect(disabled(button(html, "Add member"))).toBe(true);
});

test("the member types page draws its button and table headings at once, with no row and no action", () => {
  const html = firstRender("/member-types", "/member-types", MemberTypesPage);

  expect(html).not.toContain("Loading");
  expect(html).not.toContain("No member types yet.");
  expect(html).toContain("Book limit");
  expect(html).not.toContain(">Change</button>");
  expect(disabled(button(html, "Add member type"))).toBe(true);
});

test("the member page draws its heading and every label at once, with no value", () => {
  const html = firstRender("/members/42", "/members/:id", MemberPage);

  expect(html).not.toContain("Loading");
  expect(html).toContain(">Member</h1>");
  expect(openingTags(html, "dt")).toHaveLength(14);
  expect(openingTags(html, "dd").length).toBe(14);
  expect(html).not.toMatch(/<dd\b[^>]*>[^<]/);
});

test("while the member types reload, the Change button of each row is disabled", () => {
  const type: MemberType = {
    id: "ADULT",
    name: "Adult",
    enrolmentFee: 10,
    membershipMonths: 12,
    bookLimit: 5,
    loanDays: 14,
    renewals: 2,
    renewalDays: 14,
    finePerDay: 0.2,
  };
  const html = renderToStaticMarkup(
    createElement(MemberTypesTable, {
      types: [type, { ...type, id: "CHILD", name: "Child" }],
      actions: false,
      onChange: () => undefined,
    }),
  );

  const changes = html.match(/<button\b[^>]*>Change<\/button>/g) ?? [];
  expect(changes).toHaveLength(2);
  expect(changes.every(disabled)).toBe(true);
});

test("the find member page draws the box and an enabled Search button at once, with no result", () => {
  const html = firstRender("/members", "/members", FindMemberPage);

  expect(html).not.toContain("Loading");
  expect(html).toContain("Card number, name, IC, or mobile");
  expect(button(html, "Search")).not.toBe("");
  expect(disabled(button(html, "Search"))).toBe(false);
  expect(openingTags(html, "input")[0]).toMatch(/autofocus/i);
  expect(html).not.toContain("<table");
});

test("Back to the find member page shows the same text and result, and a row opens the member", () => {
  rememberSearch({
    entry: "back",
    text: "tan mei",
    view: searchView({
      ok: true,
      data: {
        total: 51,
        members: [
          {
            id: "42",
            cardNumber: "123",
            firstName: "Mei Ling",
            lastName: "Tan",
            chineseName: null,
            ic: "900101-01-1234",
            mobile: null,
            memberTypeName: "Adult",
            expiryDate: "2025-01-31",
            expired: true,
          },
        ],
      },
    }),
  });
  const html = renderToStaticMarkup(
    createElement(
      MemoryRouter,
      { initialEntries: [{ pathname: "/members", key: "back" }] },
      createElement(
        Routes,
        null,
        createElement(Route, {
          path: "/members",
          element: createElement(FindMemberPage),
        }),
      ),
    ),
  );

  expect(html).toContain('value="tan mei"');
  expect(html).toContain("Showing the first 1 of 51 members.");
  expect(html).toContain('href="/members/42"');
  expect(html).toContain(">0123<");
  expect(html).toMatch(/2025-01-31<span[^>]*>Expired<\/span>/);

  // A new visit to the page starts empty.
  expect(firstRender("/members", "/members", FindMemberPage)).not.toContain(
    "tan mei",
  );
});

test("each history entry of the find member page gets its own page, so that choosing it again in the sidebar starts empty", () => {
  // The test environment has no DOM to click in, so this reads the element the
  // page returns: a page keyed on the history entry is mounted afresh, with an
  // empty box, whenever the entry changes at the same address.
  const keys: (string | null)[] = [];
  function Probe() {
    const element = FindMemberPage();
    keys.push(element.key);
    return element;
  }
  const html = renderToStaticMarkup(
    createElement(
      MemoryRouter,
      { initialEntries: [{ pathname: "/members", key: "sidebar" }] },
      createElement(
        Routes,
        null,
        createElement(Route, {
          path: "/members",
          element: createElement(Probe),
        }),
      ),
    ),
  );

  expect(keys).toEqual(["sidebar"]);
  expect(html).toContain("Card number, name, IC, or mobile");
});
