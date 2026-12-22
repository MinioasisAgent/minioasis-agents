import { isServerFailureOrNoAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { shownData, type Loaded } from "@/lib/load";
import { dateTimeText } from "@/lib/dateTime";
import { titlePageLink, type LinkCell } from "@/lib/links";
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
 * One request of "Check out": the barcode as it was sent, and whether it was
 * sent by "Check out anyway" (brief 045, part 2).
 */
export interface CheckOutRequest {
  barcode: string;
  checkOutAnyway: boolean;
}

/**
 * What "Check out" shows below its field:
 * - `none`: nothing, before the first press and while a request of the field runs.
 * - `empty`: the field was empty; nothing was sent (step 3).
 * - `checked-out`: the line about the new loan (step 5).
 * - `refused`: a Problem Details answer that says nothing was checked out, such as
 *   the 400, 404, and 409 answers of part 3, shown with its title and detail
 *   (step 6). `anywayBarcode` is set when the panel shows "Check out anyway":
 *   it is the barcode that was refused, which that button sends (brief 045,
 *   part 2, steps 1 and 4).
 * - `failed`: a server failure or no usable answer, after which the book may
 *   have been checked out; shown with `mayHaveBeenCheckedOutSentence` (step 7).
 */
export type CheckOutView =
  | { kind: "none" }
  | { kind: "empty" }
  | { kind: "checked-out"; line: string }
  | { kind: "refused"; failure: Failure; anywayBarcode?: string }
  | { kind: "failed"; failure: Failure };

/** The code of the refusal that "Check out anyway" can override (brief 045, part 2, step 1). */
const reservedCode = "loans.reserved";

export function checkOutView(
  outcome: Outcome<Loan>,
  request: CheckOutRequest,
): CheckOutView {
  if (outcome.ok) {
    return { kind: "checked-out", line: checkedOutLine(outcome.data) };
  }
  const { failure } = outcome;
  if (isServerFailureOrNoAnswer(failure)) {
    return { kind: "failed", failure };
  }
  // A refusal of "Check out anyway" itself offers the button no more (brief 045, part 2, step 4).
  const offersAnyway =
    failure.kind === "problem" &&
    failure.code === reservedCode &&
    !request.checkOutAnyway;
  return offersAnyway
    ? { kind: "refused", failure, anywayBarcode: request.barcode }
    : { kind: "refused", failure };
}

/** The question that "Check out anyway" asks (brief 045, part 2, step 2). */
export function checkOutAnywayQuestion(patronName: string): string {
  return `This book is reserved for another patron. Check it out to ${patronName} anyway? The other patron stays first in the queue. If the other patron was told that the book is ready, tell them that it is not.`;
}

/** The text of "Check out anyway", which reads "Checking out…" while its request runs (brief 045, part 2, step 3). */
export function checkOutAnywayButtonText(running: boolean): string {
  return running ? "Checking out…" : "Check out anyway";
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
 * loan.
 */
export type LoansList = Loaded<PatronLoans>;

/** "Books on loan (N)" once a list has been loaded; "Books on loan" before that, and after a failure. */
export function loansHeading(list: LoansList): string {
  const loans = shownData(list)?.loans;
  return loans === undefined
    ? "Books on loan"
    : `Books on loan (${String(loans.length)})`;
}

/** One row of the table, with every value as staff see it. */
export interface LoanRow {
  key: string;
  /** The title's Koha number, for the cover cell (brief 012). */
  titleId: string | null;
  number: number;
  /** The title and the barcode, which open the title's page (brief 052, part 2, step 2). */
  title: LinkCell;
  barcode: LinkCell;
  checkoutDate: string;
  dueDate: string;
  /** How often the loan has been renewed, and of how many renewals (brief 021, step 1). */
  renewals: string;
  /**
   * "Lost" for a late copy that counts as lost (brief 031, part 2, step 5),
   * "Overdue" for another late loan, and "On loan". A row whose state is not
   * "On loan" is red (brief 024, step 3).
   */
  state: "Lost" | "Overdue" | "On loan";
  /** The loan itself, for the row's "Renew" button (brief 021, step 2). */
  loan: Loan;
}

/**
 * The rows in the order of the answer, numbered from 1 (step 8). The due date
 * is shown as the API gives it, and the checkout date with its time in the
 * library's time (brief 034, part 2, step 6). `renewalsAllowed` is the patron type's limit
 * of renewals, or null when Koha holds none.
 */
export function loanRows(
  loans: Loan[],
  renewalsAllowed: number | null,
): LoanRow[] {
  return loans.map((loan, index) => ({
    key: loan.itemId,
    titleId: loan.bibliographicRecordId,
    number: index + 1,
    title: titlePageLink(loan.bibliographicRecordId, shown(loan.title)),
    barcode: titlePageLink(loan.bibliographicRecordId, shown(loan.barcode)),
    checkoutDate: dateTimeText(loan.checkoutDate),
    dueDate: loan.dueDate,
    renewals: renewalsCell(loan.renewals, renewalsAllowed),
    state: loanState(loan),
    loan,
  }));
}

function loanState(loan: Loan): LoanRow["state"] {
  if (loan.lost) {
    return "Lost";
  }
  return loan.overdue ? "Overdue" : "On loan";
}

/** The cell of the column "Renewals": "1 of 2", or "1" when Koha holds no limit (brief 021, step 1). */
export function renewalsCell(
  renewals: number,
  renewalsAllowed: number | null,
): string {
  return renewalsAllowed === null
    ? String(renewals)
    : `${String(renewals)} of ${String(renewalsAllowed)}`;
}

/** A value that Koha does not hold is shown as a dash. */
export function shown(value: string | null): string {
  return value === null || value === "" ? dash : value;
}
