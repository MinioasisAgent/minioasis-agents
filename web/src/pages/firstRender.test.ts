import { createElement, type FunctionComponent } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter, Route, Routes } from "react-router";
import { expect, test } from "vitest";
import { noAnswer } from "@/api/failure";
import type { MemberType } from "@/members/answers";
import { AddMemberContent, AddMemberPage } from "./AddMemberPage";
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
