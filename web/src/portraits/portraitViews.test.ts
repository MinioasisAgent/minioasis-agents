import { createElement, type FunctionComponent } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter, Route, Routes } from "react-router";
import { expect, test } from "vitest";
import { AddPatronPage } from "@/pages/AddPatronPage";
import { PatronPage } from "@/pages/PatronPage";
import {
  portraitNotSavedTitle,
  uploadAgainText,
  withPortraitSaved,
} from "@/patrons/patronAdded";
import type { PhotoChoice } from "@/photos/usePhotoChoice";
import { PortraitField } from "./PortraitField";

/**
 * What the pages draw of a portrait (brief 018, part 2, steps 1, 3, 5, and
 * 6). The server renderer runs no effect, so no load starts and no image
 * shows: these are first renders.
 */

function render(
  path: string,
  pattern: string,
  page: FunctionComponent,
  state?: unknown,
) {
  return renderToStaticMarkup(
    createElement(
      MemoryRouter,
      { initialEntries: [{ pathname: path, state }] },
      createElement(
        Routes,
        null,
        createElement(Route, { path: pattern, element: createElement(page) }),
      ),
    ),
  );
}

const button = (html: string, text: string) =>
  new RegExp(`<button\\b[^>]*>${text}</button>`).test(html);

const field = (choice: PhotoChoice) =>
  renderToStaticMarkup(
    createElement(PortraitField, {
      choice,
      sending: false,
      onFile: () => undefined,
      onRemove: () => undefined,
    }),
  );

test("Add patron shows beside its fields a box with No portrait and Upload portrait (step 1)", () => {
  const html = render("/patrons/new", "/patrons/new", AddPatronPage);

  expect(html).toContain('aria-label="Portrait"');
  expect(html).toContain(">No portrait</span>");
  expect(button(html, "Upload portrait")).toBe(true);
  expect(html).not.toContain(">Optional</p>");
  expect(html).toContain('accept="image/jpeg,image/png,image/webp"');
  // The portrait stands before the fields, in the same form.
  expect(html.indexOf("<form")).toBeLessThan(html.indexOf("No portrait"));
  expect(html.indexOf("No portrait")).toBeLessThan(html.indexOf("First name"));
});

test("a prepared portrait offers Replace portrait and Remove instead of Upload portrait (step 3)", () => {
  const photo = { standard: new Blob(["s"]), thumbnail: new Blob(["t"]) };
  const html = field({ kind: "ready", photo });

  expect(button(html, "Replace portrait")).toBe(true);
  expect(button(html, "Remove")).toBe(true);
  expect(button(html, "Upload portrait")).toBe(false);
});

test("a photo that could not be prepared shows its message and offers Upload portrait again", () => {
  const html = field({
    kind: "failed",
    message: "This photo is too detailed to store. Choose another photo.",
  });

  expect(html).toContain(
    ">This photo is too detailed to store. Choose another photo.</p>",
  );
  expect(button(html, "Upload portrait")).toBe(true);
});

test("the patron's page shows the 180 × 240 portrait box at the left of the summary card, before the patron's details (step 6, and brief 020, steps 1 and 7)", () => {
  const html = render("/patrons/42", "/patrons/:id", PatronPage);

  // While the portrait loads, the box is empty and no button shows.
  const card = html.indexOf('aria-label="Patron summary"');
  const box = html.indexOf('aria-busy="true" class="flex h-60 w-45');
  expect(card).toBeGreaterThan(-1);
  expect(box).toBeGreaterThan(card);
  expect(box).toBeLessThan(html.indexOf(">Status</dt>"));
  expect(html).not.toContain("Upload portrait");
  expect(html).not.toContain(portraitNotSavedTitle);
});

test("after an add whose portrait was not saved, the patron's page shows the panel (step 5)", () => {
  const html = render("/patrons/42", "/patrons/:id", PatronPage, {
    patronAdded: {
      enrolmentFee: 0,
      enrolmentFeePayment: "none",
      deposit: 0,
      stoppedAt: null,
      addedAt: 0,
      portraitNotSaved: true,
    },
  });

  expect(html).toContain(">Patron added<");
  expect(html).toContain(`>${portraitNotSavedTitle}<`);
  expect(html).toContain(`>${uploadAgainText}<`);
});

test("after an add whose portrait was saved, or without one, no portrait panel shows", () => {
  const html = render("/patrons/42", "/patrons/:id", PatronPage, {
    patronAdded: {
      enrolmentFee: 0,
      enrolmentFeePayment: "none",
      deposit: 0,
      stoppedAt: null,
      addedAt: 0,
      portraitNotSaved: false,
    },
  });

  expect(html).toContain(">Patron added<");
  expect(html).not.toContain(portraitNotSavedTitle);
});

test("after a portrait was saved on the page, a reload shows Patron added without the portrait panel", () => {
  const html = render(
    "/patrons/42",
    "/patrons/:id",
    PatronPage,
    withPortraitSaved({
      patronAdded: {
        enrolmentFee: 0,
        enrolmentFeePayment: "none",
        deposit: 0,
        stoppedAt: null,
        addedAt: 0,
        portraitNotSaved: true,
      },
    }),
  );

  expect(html).toContain(">Patron added<");
  expect(html).not.toContain(portraitNotSavedTitle);
});
