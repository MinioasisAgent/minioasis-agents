import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter } from "react-router";
import { expect, test } from "vitest";
import { Sidebar } from "./Sidebar";

const markup = renderToStaticMarkup(
  createElement(MemoryRouter, null, createElement(Sidebar)),
);

/** The links of the list that the element with this heading text names. */
function linksOfGroup(heading: string): string[] {
  const headingMatch = new RegExp(
    `<div id="([^"]+)"[^>]*>${heading}</div>`,
  ).exec(markup);
  expect(headingMatch, `no heading "${heading}"`).not.toBeNull();
  const id = headingMatch?.[1] ?? "";

  const listMatch = new RegExp(
    `<ul aria-labelledby="${id}"[^>]*>(.*?)</ul>`,
  ).exec(markup);
  expect(listMatch, `no list labelled by "${heading}"`).not.toBeNull();

  return [...(listMatch?.[1] ?? "").matchAll(/href="([^"]+)"/g)].map(
    (match) => match[1] ?? "",
  );
}

test("Home stands alone, outside every group", () => {
  expect(markup).toMatch(/<a [^>]*href="\/"/);
  expect(markup).not.toMatch(/<ul [^>]*>(?:(?!<\/ul>).)*href="\/"/);
});

test("the Members group holds Add member", () => {
  expect(linksOfGroup("Members")).toEqual(["/members/new"]);
});

test("the Settings group holds Member types", () => {
  expect(linksOfGroup("Settings")).toEqual(["/member-types"]);
});
