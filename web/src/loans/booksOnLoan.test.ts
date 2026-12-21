import { createElement, type ReactElement } from "react";
import { renderToStaticMarkup as renderStatic } from "react-dom/server";
import { MemoryRouter } from "react-router";
import { expect, test } from "vitest";
import type { Loan } from "./answers";
import { BooksOnLoan } from "./PatronLoans";
import type { LostLoans } from "./LostLoans";
import {
  markingLostLine,
  mayHaveStoppedHalfWayText,
  noLostLoanView,
  noPriceLine,
  type LostLoanView,
} from "./lostLoans";
import type { Renewals } from "./Renewals";
import { noRenewalMessages } from "./renewals";

const loan: Loan = {
  itemId: "232",
  bibliographicRecordId: "233",
  barcode: "MO-0001",
  title: "The Little Prince",
  checkoutDate: "2026-12-09T10:15:00+08:00",
  dueDate: "2026-12-23",
  overdue: false,
  renewals: 1,
  lost: false,
  lostCharge: 50,
};

/** The HTML of `element` inside a router, because a title and a barcode are links (brief 052). */
const renderToStaticMarkup = (element: ReactElement) =>
  renderStatic(createElement(MemoryRouter, null, element));

const renewals: Renewals = {
  busy: { kind: "idle" },
  messages: noRenewalMessages,
  renewRow: () => undefined,
  renewBarcode: () => Promise.resolve(undefined),
  renewAll: () => undefined,
};

const lost: LostLoans = {
  view: noLostLoanView,
  running: false,
  leaveQuestion: undefined,
  asking: undefined,
  held: new Set(),
  press: () => undefined,
  confirm: () => undefined,
  cancel: () => undefined,
};

test("only the row of an overdue loan is light red (brief 024, step 3)", () => {
  const html = renderToStaticMarkup(
    createElement(BooksOnLoan, {
      list: {
        state: "loaded",
        data: {
          loans: [
            { ...loan, itemId: "1", overdue: true },
            { ...loan, itemId: "2", overdue: false },
          ],
          renewalsAllowed: 2,
        },
      },
      onTryAgain: () => undefined,
      renewals,
      lost,
    }),
  );

  const rows = html.match(/<tr\b[^>]*data-slot="table-row"[^>]*>/g) ?? [];
  const bodyRows = rows.slice(-2);
  expect(bodyRows[0]).toContain("bg-destructive/10");
  expect(bodyRows[1]).not.toContain("bg-destructive");
});

test("a lost loan's row stays light red, and its State shows Lost in red in place of Overdue (brief 031, part 2, step 5)", () => {
  const html = renderToStaticMarkup(
    createElement(BooksOnLoan, {
      list: {
        state: "loaded",
        data: {
          loans: [{ ...loan, itemId: "1", overdue: true, lost: true }],
          renewalsAllowed: 2,
        },
      },
      onTryAgain: () => undefined,
      renewals,
      lost,
    }),
  );

  const rows = html.match(/<tr\b[^>]*data-slot="table-row"[^>]*>/g) ?? [];
  expect(rows.at(-1)).toContain("bg-destructive/10");
  expect(html).toMatch(/<span\b[^>]*text-destructive[^>]*>Lost<\/span>/);
  expect(html).not.toContain("Overdue");
});

function render(lostNow: Partial<LostLoans>, loans: Loan[] = [loan]): string {
  return renderToStaticMarkup(
    createElement(BooksOnLoan, {
      list: { state: "loaded", data: { loans, renewalsAllowed: 2 } },
      onTryAgain: () => undefined,
      renewals,
      lost: { ...lost, ...lostNow },
    }),
  );
}

/** The text of the page before and after the table. */
function aroundTable(html: string): { before: string; after: string } {
  const start = html.indexOf("<table");
  const end = html.indexOf("</table>");
  return { before: html.slice(0, start), after: html.slice(end) };
}

const failure = {
  kind: "problem",
  status: 409,
  title: "Reserved",
  detail: "Another patron is waiting.",
  code: "lost.reserved",
} as const;

test("the last column holds Lost after Renew in each row (brief 039, part 2, step 1)", () => {
  const html = render({}, [loan, { ...loan, itemId: "9" }]);

  const lastCells =
    html.match(/<td\b[^>]*>(?:(?!<td\b).)*?<\/td><\/tr>/g) ?? [];
  expect(lastCells).toHaveLength(2);
  for (const cell of lastCells) {
    expect(cell).toMatch(/>Renew<\/button>.*>Lost<\/button>/);
  }
});

test("Lost is hidden only in the row that is held after a failure (step 6)", () => {
  const html = render({ held: new Set(["9"]) }, [
    loan,
    { ...loan, itemId: "9" },
  ]);

  expect(html.match(/>Lost<\/button>/g)).toHaveLength(1);
  expect(html.match(/>Renew<\/button>/g)).toHaveLength(2);
});

test("the success line shows above the table (step 3)", () => {
  const line = "Copy MO-0001 is marked lost. The patron owes 50.00 for it.";
  const { before, after } = aroundTable(
    render({ view: { kind: "marked", line } }),
  );

  expect(before).toContain(line);
  expect(after).not.toContain(line);
});

test.each<[string, LostLoanView, string[]]>([
  ["the no-price line", { kind: "no-price" }, [noPriceLine]],
  [
    "a refusal",
    { kind: "refused", failure },
    ["Reserved", "Another patron is waiting."],
  ],
  [
    "a failure with the sentence of step 6",
    { kind: "failed", failure: { kind: "internal", status: 500 } },
    ["Internal error", mayHaveStoppedHalfWayText],
  ],
])("%s shows under the table (steps 4 to 6)", (_, view, texts) => {
  const { before, after } = aroundTable(render({ view }));

  for (const text of texts) {
    expect(after).toContain(escapeHtml(text));
    expect(before).not.toContain(escapeHtml(text));
  }
});

test("while the request runs, a line under the table says so", () => {
  const { after } = aroundTable(render({ running: true }));

  expect(after).toContain(markingLostLine);
});

function escapeHtml(text: string): string {
  return text.replaceAll("'", "&#x27;");
}
