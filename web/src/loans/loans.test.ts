import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import { notLoaded } from "@/lib/load";
import { dash } from "@/patrons/display";
import type { Loan } from "./answers";
import {
  isEmptyBarcode,
  keepsBarcode,
  checkOutView,
  checkedOutLine,
  loanRows,
  loansHeading,
  reloadsLoans,
  type LoansList,
} from "./loans";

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

const problem = (status: number, code: string): Failure => ({
  kind: "problem",
  status,
  title: "Title",
  detail: "Detail.",
  code,
});

describe("the barcode field", () => {
  test.each(["", " ", "\t \n"])("%j is empty, so nothing is sent", (text) => {
    expect(isEmptyBarcode(text)).toBe(true);
  });

  test.each(["MO-0001", " MO-0001 ", "0"])("%j is sent", (text) => {
    expect(isEmptyBarcode(text)).toBe(false);
  });
});

describe("the answer to Check out", () => {
  test("a loan shows its line, clears the field, and reloads the table", () => {
    const view = checkOutView({ ok: true, data: loan });

    expect(view).toEqual({
      kind: "checked-out",
      line: "Checked out: The Little Prince (MO-0001), due 2026-12-23.",
    });
    expect(keepsBarcode(view)).toBe(false);
    expect(reloadsLoans(view)).toBe(true);
  });

  test("the line shows a dash for a title or barcode that Koha does not hold", () => {
    expect(checkedOutLine({ ...loan, title: null, barcode: null })).toBe(
      `Checked out: ${dash} (${dash}), due 2026-12-23.`,
    );
  });

  test.each([
    [400, "loans.invalid_barcode"],
    [400, "patrons.invalid_identifier"],
    [404, "loans.item_not_found"],
    [404, "patrons.not_found"],
    [409, "loans.already_on_loan"],
    [409, "loans.refused"],
  ])(
    "a %i %s is shown as it is, keeps the barcode, and does not reload the table",
    (status, code) => {
      const failure = problem(status, code);
      const view = checkOutView({ ok: false, failure });

      expect(view).toEqual({ kind: "refused", failure });
      expect(keepsBarcode(view)).toBe(true);
      expect(reloadsLoans(view)).toBe(false);
    },
  );

  test.each<[string, Failure]>([
    [
      "a masked server failure",
      { kind: "internal", status: 502, traceId: "t" },
    ],
    ["no answer", noAnswer],
  ])(
    "after %s the book may have been checked out, so the table reloads and the barcode stays",
    (_, failure) => {
      const view = checkOutView({ ok: false, failure });

      expect(view).toEqual({ kind: "failed", failure });
      expect(keepsBarcode(view)).toBe(true);
      expect(reloadsLoans(view)).toBe(true);
    },
  );
});

describe("Books on loan", () => {
  test("the column Renewals shows the count of the limit, or the count alone when Koha holds no limit (brief 021, step 1)", () => {
    expect(loanRows([loan], 2)[0]?.renewals).toBe("1 of 2");
    expect(loanRows([{ ...loan, renewals: 0 }], 0)[0]?.renewals).toBe("0 of 0");
    expect(loanRows([loan], null)[0]?.renewals).toBe("1");
  });

  const loaded = (
    loans: Loan[],
    renewalsAllowed: number | null = 2,
  ): LoansList => ({ state: "loaded", data: { loans, renewalsAllowed } });

  test("shows the heading without a count before the first list arrives, and after a failure", () => {
    expect(loansHeading(notLoaded)).toBe("Books on loan");
    expect(loansHeading({ state: "failed", failure: noAnswer })).toBe(
      "Books on loan",
    );
  });

  test("counts the loans in the heading, also while the list loads again", () => {
    expect(loansHeading(loaded([]))).toBe("Books on loan (0)");
    expect(loansHeading(loaded([loan, { ...loan, itemId: "9" }]))).toBe(
      "Books on loan (2)",
    );
    expect(
      loansHeading({
        state: "loading",
        data: { loans: [loan], renewalsAllowed: 2 },
      }),
    ).toBe("Books on loan (1)");
  });

  test("numbers the rows from 1 in the order of the answer, with the due date as the API gives it and the checkout date with its time in Koha's offset (brief 034, step 6)", () => {
    const later = {
      ...loan,
      itemId: "7",
      bibliographicRecordId: null,
      title: "Animal Farm",
      barcode: "MO-0002",
      checkoutDate: "2026-11-01T23:30:00+08:00",
      dueDate: "2026-11-15",
      overdue: true,
      renewals: 0,
      lost: false,
    };

    expect(loanRows([loan, later], 2)).toEqual([
      {
        key: "232",
        titleId: "233",
        number: 1,
        title: { link: "/titles/233", text: "The Little Prince" },
        barcode: { link: "/titles/233", text: "MO-0001" },
        checkoutDate: "2026-12-09 10:15",
        dueDate: "2026-12-23",
        renewals: "1 of 2",
        state: "On loan",
        loan,
      },
      {
        key: "7",
        titleId: null,
        number: 2,
        // Without a title id, the title and the barcode are plain text (brief 052, rule 2).
        title: { link: undefined, text: "Animal Farm" },
        barcode: { link: undefined, text: "MO-0002" },
        checkoutDate: "2026-11-01 23:30",
        dueDate: "2026-11-15",
        renewals: "0 of 2",
        state: "Overdue",
        loan: later,
      },
    ]);
  });

  test("shows a dash for a title or barcode that Koha does not hold, and a dash is never a link (brief 052, rule 2)", () => {
    expect(
      loanRows([{ ...loan, title: null, barcode: "" }], 2)[0],
    ).toMatchObject({
      title: { link: undefined, text: dash },
      barcode: { link: undefined, text: dash },
    });
  });

  test("a late loan whose copy counts as lost shows Lost in place of Overdue (brief 031, part 2, step 5)", () => {
    const [row] = loanRows([{ ...loan, overdue: true, lost: true }], 2);
    expect(row?.state).toBe("Lost");
  });

  test("takes the state from the API's overdue flag, whatever the dates say", () => {
    const [row] = loanRows(
      [{ ...loan, dueDate: "2000-01-01", overdue: false }],
      2,
    );
    expect(row?.state).toBe("On loan");
  });
});
