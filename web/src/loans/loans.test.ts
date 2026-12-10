import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import { dash } from "@/patrons/display";
import { isLoan, isPatronLoans, type Loan } from "./answers";
import {
  isEmptyBarcode,
  keepsBarcode,
  checkOutView,
  checkedOutLine,
  loadingLoans,
  loanRows,
  loansCount,
  loansHeading,
  nextLoans,
  reloadsLoans,
  type LoansList,
} from "./loans";

const loan: Loan = {
  itemId: "232",
  bibliographicRecordId: "233",
  barcode: "MO-0001",
  title: "The Little Prince",
  checkoutDate: "2026-12-09",
  dueDate: "2026-12-23",
  overdue: false,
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
  const loaded = (loans: Loan[]): LoansList => ({ state: "loaded", loans });

  test("shows the heading without a count before the first list arrives", () => {
    expect(loansHeading(loadingLoans)).toBe("Books on loan");
  });

  test("counts the loans in the heading", () => {
    expect(loansHeading(loaded([]))).toBe("Books on loan (0)");
    expect(loansHeading(loaded([loan, { ...loan, itemId: "9" }]))).toBe(
      "Books on loan (2)",
    );
  });

  test("the top of the patron's page counts the books on loan once a list has arrived (brief 017, step 1)", () => {
    expect(loansCount(loadingLoans)).toBeUndefined();
    expect(loansCount(loaded([]))).toBe("0 books on loan");
    expect(loansCount(loaded([loan]))).toBe("1 book on loan");
    expect(loansCount(loaded([loan, { ...loan, itemId: "9" }]))).toBe(
      "2 books on loan",
    );
    expect(loansCount({ state: "failed", failure: noAnswer })).toBeUndefined();
  });

  test("keeps the last list while it loads again, so that the table does not flicker", () => {
    const list = nextLoans(loaded([loan]), { kind: "load-started" });

    expect(list).toEqual({ state: "loading", loans: [loan] });
    expect(loansHeading(list)).toBe("Books on loan (1)");
  });

  test("shows the failure in place of the list, and starts empty on Try again", () => {
    const failed = nextLoans(loaded([loan]), {
      kind: "load-ended",
      outcome: { ok: false, failure: noAnswer },
    });

    expect(failed).toEqual({ state: "failed", failure: noAnswer });
    expect(loansHeading(failed)).toBe("Books on loan");
    expect(nextLoans(failed, { kind: "load-started" })).toEqual(loadingLoans);
  });

  test("numbers the rows from 1 in the order of the answer, with dates as the API gives them", () => {
    const later = {
      ...loan,
      itemId: "7",
      bibliographicRecordId: null,
      title: "Animal Farm",
      barcode: "MO-0002",
      checkoutDate: "2026-11-01",
      dueDate: "2026-11-15",
      overdue: true,
    };

    expect(loanRows([loan, later])).toEqual([
      {
        key: "232",
        titleId: "233",
        number: 1,
        title: "The Little Prince",
        barcode: "MO-0001",
        checkoutDate: "2026-12-09",
        dueDate: "2026-12-23",
        overdue: false,
        state: "On loan",
      },
      {
        key: "7",
        titleId: null,
        number: 2,
        title: "Animal Farm",
        barcode: "MO-0002",
        checkoutDate: "2026-11-01",
        dueDate: "2026-11-15",
        overdue: true,
        state: "Overdue",
      },
    ]);
  });

  test("shows a dash for a title or barcode that Koha does not hold", () => {
    expect(loanRows([{ ...loan, title: null, barcode: "" }])[0]).toMatchObject({
      title: dash,
      barcode: dash,
    });
  });

  test("takes the state from the API's overdue flag, whatever the dates say", () => {
    const [row] = loanRows([
      { ...loan, dueDate: "2000-01-01", overdue: false },
    ]);
    expect(row?.state).toBe("On loan");
  });
});

describe("the answers of the contract", () => {
  test("a list of loans and a new loan are usable answers", () => {
    expect(isPatronLoans({ loans: [loan, { ...loan, title: null }] })).toBe(
      true,
    );
    expect(isPatronLoans({ loans: [] })).toBe(true);
    expect(isLoan({ ...loan, bibliographicRecordId: null })).toBe(true);
  });
});
