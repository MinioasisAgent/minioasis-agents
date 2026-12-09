import { createElement, type ComponentProps } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter } from "react-router";
import { expect, test, vi } from "vitest";
import { TitleForm } from "./TitleForm";

/**
 * Enter in the add title form (brief 013, part 2, step 5). A barcode scanner
 * sends Enter after each scan, so Enter in a copy row must not save the
 * title. The server renderer runs no event, so the test records the props
 * that the form gives each field and calls its key handler itself.
 */

const fields = vi.hoisted(() => [] as ComponentProps<"input">[]);

vi.mock("@/components/ui/input", async (importOriginal) => {
  const original =
    await importOriginal<typeof import("@/components/ui/input")>();
  return {
    Input: (props: ComponentProps<"input">) => {
      fields.push(props);
      return createElement(original.Input, props);
    },
  };
});

function drawForm() {
  fields.length = 0;
  renderToStaticMarkup(
    createElement(
      MemoryRouter,
      null,
      createElement(TitleForm, {
        materialTypes: [],
        languages: [],
        onTitleMayHaveBeenAdded: () => undefined,
      }),
    ),
  );
}

function field(matches: (props: ComponentProps<"input">) => boolean) {
  const found = fields.find(matches);
  expect(found).toBeDefined();
  return found ?? {};
}

/** Presses a key in the field, and says whether the browser's own action (for Enter, saving the form) still runs. */
function press(props: ComponentProps<"input">, key: string): boolean {
  let prevented = false;
  props.onKeyDown?.({
    key,
    preventDefault: () => {
      prevented = true;
    },
  } as Parameters<NonNullable<typeof props.onKeyDown>>[0]);
  return !prevented;
}

test("Enter in a copy's Barcode or Shelf mark does not save the title", () => {
  drawForm();

  for (const label of ["Barcode of copy 1", "Shelf mark of copy 1"]) {
    const copyField = field((props) => props["aria-label"] === label);
    expect(press(copyField, "Enter")).toBe(false);
    expect(press(copyField, "A")).toBe(true);
  }
});

test("Enter in the other fields still saves the title", () => {
  drawForm();

  const title = field((props) => props.id?.endsWith("-title") === true);
  expect(press(title, "Enter")).toBe(true);
});
