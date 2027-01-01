import { createElement, type ReactElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter, Route, Routes } from "react-router";
import { expect, test, vi } from "vitest";
import { CatalogueListSection } from "@/catalogueLists/CatalogueListSection";
import { TitleCover } from "@/covers/TitleCover";
import type { ConfirmedAction } from "@/fines/fines";
import { ConfirmDialog } from "@/fines/PatronFines";
import { TitlePage } from "@/pages/TitlePage";
import { PatronPortrait } from "@/portraits/PatronPortrait";
import { PatronReservations } from "@/reservations/PatronReservations";
import { TitleCopies } from "@/titles/TitleCopies";
import { Dialog } from "@/components/ui/dialog";
import {
  canCarryOut,
  ConfirmByTyping,
  confirmWordLine,
  isConfirmWord,
} from "./ConfirmByTyping";

/**
 * Brief 014, part 2, step 7: the actions that staff confirm by typing
 * "confirm", and the questions that keep their two buttons.
 *
 * The server renderer draws no portal, so the dialog's content is drawn in
 * place, in a <dialog-content> element, and is drawn even while the dialog is
 * closed. The renderer runs no effect, so no load starts.
 */
vi.mock("@/components/ui/dialog", async (importActual) => {
  const actual = await importActual<typeof import("@/components/ui/dialog")>();
  const { createElement: create } = await import("react");
  return {
    ...actual,
    DialogContent: ({ children }: { children?: unknown }) =>
      create("dialog-content", null, children as never),
  };
});

/** The content of each dialog in `html`. */
function dialogs(html: string): string[] {
  return [...html.matchAll(/<dialog-content>(.*?)<\/dialog-content>/gs)].map(
    (match) => match[1] ?? "",
  );
}

/** The opening tag of the button with the text `label`, or undefined. */
function buttonTag(html: string, label: string): string | undefined {
  return new RegExp(`(<button\\b[^>]*>)${label}</button>`).exec(html)?.[1];
}

/** The dialogs that ask staff to type "confirm", by their action button. */
function typedActions(html: string): string[] {
  return dialogs(html)
    .filter((dialog) => dialog.includes(confirmWordLine))
    .map(
      (dialog) =>
        /<button\b[^>]*type="submit"[^>]*>([^<]*)<\/button>/.exec(
          dialog,
        )?.[1] ?? "",
    );
}

function page(path: string, pattern: string, element: ReactElement) {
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

test.each([
  ["confirm", true],
  ["Confirm", true],
  ["CONFIRM", true],
  ["  confirm  ", true],
  ["\tConFirm ", true],
  ["", false],
  ["confir", false],
  ["confirmed", false],
  ["con firm", false],
  ["confirm.", false],
  ["yes", false],
])("the text %j is the word confirm: %s", (text, expected) => {
  expect(isConfirmWord(text)).toBe(expected);
});

test("the action needs the word, and no other field that still blocks it (brief 022, part 2, step 5)", () => {
  expect(canCarryOut("confirm", undefined)).toBe(true);
  expect(canCarryOut("confirm", "reason-line")).toBe(false);
  expect(canCarryOut("", undefined)).toBe(false);
});

test("the dialog opens with an empty field below the line, and the action button disabled", () => {
  const html = renderToStaticMarkup(
    createElement(
      Dialog,
      { open: true },
      createElement(ConfirmByTyping, {
        actionLabel: "Remove",
        destructive: true,
        onConfirm: () => undefined,
      }),
    ),
  );

  const line = /<label\b[^>]*id="([^"]+)"[^>]*for="([^"]+)"[^>]*>([^<]*)</.exec(
    html,
  );
  expect(line?.[3]).toBe("Type confirm to continue.");
  const field = new RegExp(`<input\\b[^>]*id="${line?.[2] ?? ""}"[^>]*>`).exec(
    html,
  )?.[0];
  expect(field).toContain('value=""');
  expect(html.indexOf(line?.[0] ?? "")).toBeLessThan(
    html.indexOf(field ?? "-"),
  );

  // The action button is the form's submit button, so Enter in the field
  // presses it once it is enabled, and the line says why it is disabled.
  const remove = buttonTag(html, "Remove") ?? "";
  expect(remove).toContain('type="submit"');
  expect(remove).toMatch(/\sdisabled[=\s>]/);
  expect(remove).toContain(`aria-describedby="${line?.[1] ?? ""}"`);
  const cancel = buttonTag(html, "Cancel") ?? "";
  expect(cancel).toContain('type="button"');
  expect(cancel).not.toMatch(/\sdisabled[=\s>]/);
});

test("removing a cover photo asks staff to type confirm (brief 012, part 2, step 6)", () => {
  const html = renderToStaticMarkup(
    createElement(TitleCover, { titleId: "1", title: "The Hobbit" }),
  );

  expect(typedActions(html)).toEqual(["Remove"]);
});

test("removing a patron's portrait asks staff to type confirm (brief 018, part 2, step 6)", () => {
  const html = renderToStaticMarkup(
    createElement(PatronPortrait, {
      patronId: "1",
      name: "Lim, Ah Kow",
      onSaved: () => undefined,
    }),
  );

  expect(typedActions(html)).toEqual(["Remove"]);
});

test("removing a title asks staff to type confirm (brief 014, part 2, step 6)", () => {
  const html = page("/titles/42", "/titles/:id", createElement(TitlePage));

  // The page also holds the cover's and the copies' dialogs.
  const title = dialogs(html).filter((dialog) =>
    dialog.includes("Remove this title from the catalogue?"),
  );
  expect(title).toHaveLength(1);
  expect(title[0]).toContain(confirmWordLine);
  expect(buttonTag(title[0] ?? "", "Remove")).toMatch(/\sdisabled[=\s>]/);
});

test("removing a copy asks staff to type confirm, and Mark lost, Found, Withdraw, and Put back do not (brief 014, part 2, step 5)", () => {
  const html = renderToStaticMarkup(
    createElement(TitleCopies, {
      titleId: "42",
      copies: [],
      busy: false,
      reloadFailure: undefined,
      onCopiesChanged: () => undefined,
    }),
  );

  expect(typedActions(html)).toEqual(["Remove"]);
  const plain = dialogs(html).filter(
    (dialog) => !dialog.includes(confirmWordLine),
  );
  for (const label of ["Mark lost", "Found", "Withdraw", "Put back"]) {
    const dialog = plain.find((one) => buttonTag(one, label) !== undefined);
    expect(dialog, label).toBeDefined();
    expect(buttonTag(dialog ?? "", label)).not.toMatch(/\sdisabled[=\s>]/);
    expect(dialog).not.toContain("<input");
  }
});

test("removing an entry from a catalogue list asks staff to type confirm (brief 033, step 3)", () => {
  const html = page(
    "/catalogue-lists",
    "/catalogue-lists",
    createElement(CatalogueListSection, { list: "publishers", entry: "e" }),
  );

  expect(typedActions(html)).toEqual(["Remove"]);
});

test("cancelling a reservation asks staff to type confirm, with Keep to close (brief 023, part 2, step 4)", () => {
  const html = page(
    "/patrons/1",
    "/patrons/:id",
    createElement(PatronReservations, { patronId: "1" }),
  );

  expect(typedActions(html)).toEqual(["Cancel reservation"]);
  expect(buttonTag(dialogs(html)[0] ?? "", "Keep")).toBeDefined();
});

test("waiving a charge and correcting an entry ask staff to type confirm, and taking a payment and settling the deposit do not (brief 022, part 2, step 5, brief 060, part 2, step 2, and brief 061, part 2, step 7)", () => {
  const dialog = (action: ConfirmedAction) =>
    renderToStaticMarkup(
      createElement(ConfirmDialog, {
        title: "Title",
        question: "Question?",
        action,
        running: false,
        onConfirm: () => undefined,
        onCancel: () => undefined,
      }),
    );

  const waiver = dialog({ kind: "waiver", amount: 2.5, chargeId: "71" });
  expect(typedActions(waiver)).toEqual(["Waive"]);
  // The empty field "Reason" comes first, with its line, which also says why
  // the button is disabled.
  const line = /<p\b[^>]*id="([^"]+)"[^>]*>Type the reason\.<\/p>/.exec(waiver);
  expect(line).not.toBeNull();
  expect(line?.index).toBeLessThan(waiver.indexOf(confirmWordLine));
  const waive = buttonTag(waiver, "Waive") ?? "";
  expect(waive).toMatch(/\sdisabled[=\s>]/);
  expect(waive).toContain(line?.[1] ?? "-");
  const correction = dialog({
    kind: "correction",
    entry: { id: "80", kind: "waiver", correctable: 5, waitsForCredit: false },
  });
  expect(typedActions(correction)).toEqual(["Correct"]);
  expect(correction).toContain("Type the reason.");
  const payment = dialog({ kind: "payment", amount: 5 });
  expect(payment).not.toContain(confirmWordLine);
  expect(payment).not.toContain("Type the reason.");
  expect(buttonTag(payment, "Record payment")).not.toMatch(/\sdisabled[=\s>]/);
  const settlement = dialog({ kind: "settlement", difference: 20 });
  expect(settlement).not.toContain(confirmWordLine);
  expect(settlement).not.toContain("Type the reason.");
  expect(buttonTag(settlement, "Record")).not.toMatch(/\sdisabled[=\s>]/);
  expect(buttonTag(settlement, "Cancel")).toBeDefined();
});
