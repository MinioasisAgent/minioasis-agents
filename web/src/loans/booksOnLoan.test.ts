import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { expect, test } from "vitest";
import type { Loan } from "./answers";
import { BooksOnLoan } from "./PatronLoans";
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
};

const renewals: Renewals = {
  busy: { kind: "idle" },
  messages: noRenewalMessages,
  renewRow: () => undefined,
  renewBarcode: () => Promise.resolve(undefined),
  renewAll: () => undefined,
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
    }),
  );

  const rows = html.match(/<tr\b[^>]*data-slot="table-row"[^>]*>/g) ?? [];
  expect(rows.at(-1)).toContain("bg-destructive/10");
  expect(html).toMatch(/<span\b[^>]*text-destructive[^>]*>Lost<\/span>/);
  expect(html).not.toContain("Overdue");
});
