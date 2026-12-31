import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter } from "react-router";
import { expect, test } from "vitest";
import type { PatronFines } from "./answers";
import { FinesTab } from "./PatronFines";

/**
 * The money part of the Fines tab (brief 060, part 2, step 2), above its
 * tables. The server renderer runs no effect, so the tables stay empty. When
 * each button shows is tested in full in `fines.test.ts`.
 */

const settled = { held: 50, due: 50, unpaid: 0, unfinished: false };

function tab(
  deposit: Partial<PatronFines["deposit"]>,
  {
    amounts = { owed: 25, payable: 25 },
    held = false,
    finishing = false,
    terminated = false,
  }: {
    amounts?: Pick<PatronFines, "owed" | "payable">;
    held?: boolean;
    finishing?: boolean;
    terminated?: boolean;
  } = {},
): string {
  return renderToStaticMarkup(
    createElement(
      MemoryRouter,
      null,
      createElement(FinesTab, {
        patronId: "42",
        payer: "Mei Ling Tan",
        terminated,
        state: {
          fines: {
            state: "loaded",
            data: {
              ...amounts,
              unappliedCredit: 0,
              deposit: { ...settled, ...deposit },
            },
          },
          reload: () => undefined,
          answer: undefined,
          held,
          tables: 0,
          answered: () => undefined,
          changed: () => undefined,
          finishing,
          finish: () => Promise.resolve(),
        },
      }),
    ),
  );
}

/** The texts of the buttons that write, in the order of the tab. */
const buttons = (html: string) =>
  [
    ...html.matchAll(
      /<button\b[^>]*>((?:Finish|Pay|Collect|Hand back)[^<]*)<\/button>/g,
    ),
  ].map((match) => match[1]);

test("the deposit held shows below Owes, with the deposit due and Collect when they differ", () => {
  const html = tab({ held: 50, due: 70 });

  expect(html.indexOf("Owes: 25.00")).toBeGreaterThan(-1);
  expect(html.indexOf("Owes: 25.00")).toBeLessThan(
    html.indexOf("Deposit held: 50.00"),
  );
  expect(html).toContain(">The deposit due is 70.00.<");
  expect(buttons(html)).toEqual(["Pay 25.00", "Collect 20.00"]);
});

test("a deposit held that is the deposit due shows alone", () => {
  const html = tab({});

  expect(html).toContain("Deposit held: 50.00");
  expect(html).not.toContain("The deposit due is");
  expect(buttons(html)).toEqual(["Pay 25.00"]);
});

test("a terminated patron has neither the deposit due nor Hand back", () => {
  const html = tab({ held: 50, due: 0 }, { terminated: true });

  expect(html).not.toContain("The deposit due is");
  expect(buttons(html)).toEqual(["Pay 25.00"]);
});

test("an unfinished movement shows the warning with Finish as the only button that writes", () => {
  const html = tab({ held: 70, unfinished: true });

  expect(html).toContain(
    ">A deposit movement was not finished. Press Finish before you take payment or hand back money.<",
  );
  expect(buttons(html)).toEqual(["Finish"]);
  expect(html).not.toContain("Finishing…");
  expect(tab({ held: 70, unfinished: true }, { finishing: true })).toContain(
    ">Finishing…<",
  );
});

test("for the minute after a failure, no button that writes shows (step 6)", () => {
  expect(buttons(tab({ held: 70 }, { held: true }))).toEqual([]);
  expect(buttons(tab({ held: 70, unfinished: true }, { held: true }))).toEqual(
    [],
  );
});

test("Charges has the column Note after Book (step 3)", () => {
  const headings = [...tab({}).matchAll(/<th\b[^>]*>([^<]*)</g)].map(
    (match) => match[1],
  );

  expect(headings.slice(0, 10)).toEqual([
    "Date",
    "Charge",
    "Book",
    "Note",
    "Checked out",
    "Due",
    "Checked in",
    "Amount",
    "Owed",
    "",
  ]);
});
