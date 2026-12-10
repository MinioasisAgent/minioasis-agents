import { isServerFailureOrNoAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { dash } from "@/patrons/display";
import type { Loan, PatronLoans } from "./answers";

/**
 * What the two sections "Check out" and "Books on loan" of the patron's page
 * show (brief 007, part 2). This is presentation only: whether a book may be
 * checked out, the order of the loans, their dates, and whether a loan is overdue
 * are all the backend's.
 */

export const emptyBarcodeMessage = "Scan or type a barcode.";

export const mayHaveBeenCheckedOutSentence =
  "The book may have been checked out. Check Books on loan below, or scan it again: if it was checked out, Minioasis says so.";

export const noLoansMessage = "No books on loan.";

/** Whether the field holds nothing to check out, so that the page sends nothing (step 3). */
export function isEmptyBarcode(barcode: string): boolean {
  return barcode.trim() === "";
}

/**
 * What "Check out" shows below its field:
 * - `none`: nothing, before the first press and while a request runs.
 * - `empty`: the field was empty; nothing was sent (step 3).
 * - `checked-out`: the line about the new loan (step 5).
 * - `refused`: a Problem Details answer that says nothing was checked out, such as
 *   the 400, 404, and 409 answers of part 3, shown with its title and detail
 *   (step 6).
 * - `failed`: a server failure or no usable answer, after which the book may
 *   have been checked out; shown with `mayHaveBeenCheckedOutSentence` (step 7).
 */
export type CheckOutView =
  | { kind: "none" }
  | { kind: "empty" }
  | { kind: "checked-out"; line: string }
  | { kind: "refused"; failure: Failure }
  | { kind: "failed"; failure: Failure };

export function checkOutView(outcome: Outcome<Loan>): CheckOutView {
  if (outcome.ok) {
    return { kind: "checked-out", line: checkedOutLine(outcome.data) };
  }
  const { failure } = outcome;
  return isServerFailureOrNoAnswer(failure)
    ? { kind: "failed", failure }
    : { kind: "refused", failure };
}

/** "Checked out: {title} ({barcode}), due {due date}." A value that Koha does not hold is a dash. */
export function checkedOutLine(loan: Loan): string {
  return `Checked out: ${shown(loan.title)} (${shown(loan.barcode)}), due ${loan.dueDate}.`;
}

/** Whether the field keeps the barcode, selected, so that the next scan replaces it (step 6), or is cleared (step 5). */
export function keepsBarcode(view: CheckOutView): boolean {
  return view.kind === "refused" || view.kind === "failed";
}

/** Whether "Books on loan" loads again after a press: after a loan, and when the book may have been checked out (steps 5 and 7). */
export function reloadsLoans(view: CheckOutView): boolean {
  return view.kind === "checked-out" || view.kind === "failed";
}

/**
 * The state of "Books on loan". While a load runs, the table keeps the loans
 * of the last list that was loaded, so that it does not flicker after each
 * loan; `loans` is undefined before the first list arrives, and after a
 * failure.
 */
export type LoansList =
  | { state: "loading"; loans: Loan[] | undefined }
  | { state: "loaded"; loans: Loan[] }
  | { state: "failed"; failure: Failure };

export type LoansEvent =
  | { kind: "load-started" }
  | { kind: "load-ended"; outcome: Outcome<PatronLoans> };

export const loadingLoans: LoansList = { state: "loading", loans: undefined };

export function nextLoans(list: LoansList, event: LoansEvent): LoansList {
  if (event.kind === "load-started") {
    return {
      state: "loading",
      loans: list.state === "failed" ? undefined : list.loans,
    };
  }
  return event.outcome.ok
    ? { state: "loaded", loans: event.outcome.data.loans }
    : { state: "failed", failure: event.outcome.failure };
}

/** "Books on loan (N)" once a list has been loaded; "Books on loan" before that, and after a failure. */
export function loansHeading(list: LoansList): string {
  return list.state === "failed" || list.loans === undefined
    ? "Books on loan"
    : `Books on loan (${String(list.loans.length)})`;
}

/**
 * "{N} books on loan", for the line at the top of the patron's page (brief
 * 017, part 2, step 1), once a list has been loaded; `undefined` before that,
 * and after a failure, when "Books on loan" shows the failure.
 */
export function loansCount(list: LoansList): string | undefined {
  if (list.state === "failed" || list.loans === undefined) {
    return undefined;
  }
  const count = list.loans.length;
  return count === 1 ? "1 book on loan" : `${String(count)} books on loan`;
}

/** One row of the table, with every value as staff see it. */
export interface LoanRow {
  key: string;
  /** The title's Koha number, for the cover cell (brief 012). */
  titleId: string | null;
  number: number;
  title: string;
  barcode: string;
  checkoutDate: string;
  dueDate: string;
  overdue: boolean;
  state: "Overdue" | "On loan";
}

/** The rows in the order of the answer, numbered from 1 (step 8). The dates are shown as the API gives them. */
export function loanRows(loans: Loan[]): LoanRow[] {
  return loans.map((loan, index) => ({
    key: loan.itemId,
    titleId: loan.bibliographicRecordId,
    number: index + 1,
    title: shown(loan.title),
    barcode: shown(loan.barcode),
    checkoutDate: loan.checkoutDate,
    dueDate: loan.dueDate,
    overdue: loan.overdue,
    state: loan.overdue ? "Overdue" : "On loan",
  }));
}

function shown(value: string | null): string {
  return value === null || value === "" ? dash : value;
}
