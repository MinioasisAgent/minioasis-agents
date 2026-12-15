import {
  failureText,
  isServerFailureOrNoAnswer,
  type Failure,
} from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { Loan } from "./answers";
import { shown } from "./loans";

/**
 * What the three ways to renew show above "Books on loan" (brief 021,
 * part 2). This is presentation only: whether a loan may be renewed, its new
 * due date, and the renewal limit are all the backend's (FE-002).
 */

export const mayHaveBeenRenewedSentence =
  "The book may have been renewed. Check its due date below before you renew it again.";

/** "Renewed: {title} ({barcode}), due {due date}." (step 5). */
export function renewedLine(loan: Loan): string {
  return `Renewed: ${shown(loan.title)} (${shown(loan.barcode)}), due ${loan.dueDate}.`;
}

/**
 * The messages of the latest renewal, above "Books on loan":
 * - `none`: nothing, before the first renewal and while one runs.
 * - `renewed`: the line of step 5.
 * - `refused`: a Problem Details answer, such as the 400, 404, and 409
 *   answers of part 3, shown with its title and detail (step 6).
 * - `failed`: a server failure or no usable answer, after which the book may
 *   have been renewed; shown with `mayHaveBeenRenewedSentence` (step 7).
 * - `all-ended`: the end of "Renew all" (step 3), with the failure that
 *   stopped it after a server failure or no usable answer (step 8).
 */
export type RenewalMessages =
  | { kind: "none" }
  | { kind: "renewed"; line: string }
  | { kind: "refused"; failure: Failure }
  | { kind: "failed"; failure: Failure }
  | {
      kind: "all-ended";
      line: string;
      notRenewed: string[];
      failure?: Failure;
    };

export const noRenewalMessages: RenewalMessages = { kind: "none" };

/** The messages after one renewal by a row's button or by the tab (steps 5 to 7). */
export function renewalMessages(outcome: Outcome<Loan>): RenewalMessages {
  if (outcome.ok) {
    return { kind: "renewed", line: renewedLine(outcome.data) };
  }
  const { failure } = outcome;
  return isServerFailureOrNoAnswer(failure)
    ? { kind: "failed", failure }
    : { kind: "refused", failure };
}

/** Whether the tab's field keeps the barcode, selected, so that the next scan replaces it, or is cleared (steps 4 and 5). */
export function keepsRenewalBarcode(messages: RenewalMessages): boolean {
  return messages.kind !== "renewed";
}

/** The codes after which every further book of the patron would get the same answer (step 8). */
const stopCodes: ReadonlySet<string> = new Set([
  "patrons.not_found",
  "renewals.patron_expired",
  "patrons.terminated",
  "patrons.owes_deposit",
  "patrons.late_books_reach_deposit",
]);

/**
 * Whether "Renew all" stops after this failure (step 8): after a server
 * failure or no usable answer, after `patrons.not_found`,
 * `renewals.patron_expired`, the two refusals of the patron of brief 030,
 * rule 3, and `patrons.late_books_reach_deposit` of brief 036, rule 3, and
 * when the sign-in has expired (401, FE-004).
 */
export function stopsRenewAll(failure: Failure): boolean {
  if (isServerFailureOrNoAnswer(failure)) {
    return true;
  }
  return (
    failure.kind === "problem" &&
    (failure.status === 401 ||
      (failure.code !== undefined && stopCodes.has(failure.code)))
  );
}

/** Which renewal runs: none, one row's, the tab's, or "Renew all" at book `n` of `total`. */
export type RenewalBusy =
  | { kind: "idle" }
  | { kind: "row"; itemId: string }
  | { kind: "tab" }
  | { kind: "all"; n: number; total: number };

/** The text of a row's button (step 2). */
export function rowButtonText(busy: RenewalBusy, itemId: string): string {
  return busy.kind === "row" && busy.itemId === itemId ? "Renewing…" : "Renew";
}

/** The text of "Renew all" (step 3). */
export function renewAllButtonText(busy: RenewalBusy): string {
  return busy.kind === "all"
    ? `Renewing ${String(busy.n)} of ${String(busy.total)}…`
    : "Renew all";
}

/** One book that "Renew all" did not renew, with the answer it got. */
export interface NotRenewed {
  loan: Loan;
  failure: Failure;
}

/** What "Renew all" did. `renewed` counts the books renewed; `stopped` is set when step 8 stopped it. */
export interface RenewAllResult {
  total: number;
  renewed: number;
  notRenewed: NotRenewed[];
  stopped: boolean;
}

/**
 * Renews the loans one after another, in the order given, which is the order
 * of the table (step 3). `renew` sends one renewal. `progress` is told the
 * number of each book before its request. The sequence stops after a failure
 * that step 8 names, and before the next book when `cancelled` says so,
 * because staff left the page (brief 021, decision 2).
 */
export async function renewAll(
  loans: readonly Loan[],
  renew: (loan: Loan) => Promise<Outcome<Loan>>,
  progress: (n: number) => void,
  cancelled: () => boolean,
): Promise<RenewAllResult> {
  const result: RenewAllResult = {
    total: loans.length,
    renewed: 0,
    notRenewed: [],
    stopped: false,
  };
  for (const [index, loan] of loans.entries()) {
    if (cancelled()) {
      result.stopped = true;
      break;
    }
    progress(index + 1);
    const outcome = await renew(loan);
    if (outcome.ok) {
      result.renewed += 1;
      continue;
    }
    result.notRenewed.push({ loan, failure: outcome.failure });
    if (stopsRenewAll(outcome.failure)) {
      result.stopped = true;
      break;
    }
  }
  return result;
}

/**
 * The messages at the end of "Renew all" (step 3): "Renewed {k} of {N}
 * books." and one line "{title} ({barcode}): {detail}" for each book that got
 * a refusal or a failure. After a server failure or no usable answer, that
 * book's detail is `mayHaveBeenRenewedSentence`, and the failure itself is
 * shown too, as step 7 says.
 */
export function renewAllMessages(result: RenewAllResult): RenewalMessages {
  let failure: Failure | undefined;
  const notRenewed = result.notRenewed.map((book) => {
    let detail: string;
    if (isServerFailureOrNoAnswer(book.failure)) {
      failure = book.failure;
      detail = mayHaveBeenRenewedSentence;
    } else {
      const text = failureText(book.failure);
      detail = text.detail ?? text.title;
    }
    return `${shown(book.loan.title)} (${shown(book.loan.barcode)}): ${detail}`;
  });
  return {
    kind: "all-ended",
    line: `Renewed ${String(result.renewed)} of ${String(result.total)} books.`,
    notRenewed,
    ...(failure === undefined ? {} : { failure }),
  };
}
