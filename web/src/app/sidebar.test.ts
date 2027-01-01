import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter } from "react-router";
import { expect, test } from "vitest";
import {
  AddPatronIcon,
  AddTitleIcon,
  BatchCoversIcon,
  CatalogueListsIcon,
  CheckInIcon,
  HistoryIcon,
  HomeIcon,
  MoneyIcon,
  PatronsIcon,
  PatronTypesIcon,
  ReadyForPickupIcon,
  TelegramIcon,
  TitlesIcon,
} from "@/components/ColourIcons";
import { Sidebar } from "./Sidebar";

/** Brief 015, part 2, step 7: the colour icons of the sidebar. */

const html = renderToStaticMarkup(
  createElement(MemoryRouter, null, createElement(Sidebar)),
);

test("each entry shows its own icon before its words", () => {
  const entries = [
    [HomeIcon, "Home"],
    [PatronsIcon, "Patrons"],
    [AddPatronIcon, "Add patron"],
    [TelegramIcon, "Telegram"],
    [CheckInIcon, "Check in"],
    [ReadyForPickupIcon, "Ready for pickup"],
    [HistoryIcon, "History"],
    [MoneyIcon, "Money"],
    [TitlesIcon, "Titles"],
    [AddTitleIcon, "Add title"],
    [BatchCoversIcon, "Batch upload covers"],
    [PatronTypesIcon, "Patron types"],
    [CatalogueListsIcon, "Catalogue lists"],
  ] as const;

  expect(
    [...html.matchAll(/<a\b[^>]*>(.*?)<\/a>/g)].map((match) => match[1]),
  ).toEqual(
    entries.map(
      ([icon, words]) =>
        renderToStaticMarkup(createElement(icon, { className: "size-5" })) +
        words,
    ),
  );
});

test("a screen reader announces no icon", () => {
  const icons = html.match(/<svg\b[^>]*>/g) ?? [];

  expect(icons).toHaveLength(14);
  expect(icons.every((icon) => icon.includes('aria-hidden="true"'))).toBe(true);
});
