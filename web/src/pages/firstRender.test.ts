import { createElement, type FunctionComponent } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter, Route, Routes } from "react-router";
import { expect, test } from "vitest";
import { AddMemberPage } from "./AddMemberPage";
import { MemberPage } from "./MemberPage";
import { MemberTypesPage } from "./MemberTypesPage";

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
