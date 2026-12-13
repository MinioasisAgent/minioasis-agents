import { isServerFailureOrNoAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { formatCount } from "@/lib/paging";
import { dash, sumOfAmounts } from "@/patrons/display";
import type { Charge, Credit, LateBook, PatronFines } from "./answers";

/**
 * What the patron's page shows about money (brief 022, part 2). This is
 * presentation only: the amounts, the estimate, the order of the lists, and
 * every check of a payment or a waiver are the backend's.
 */

/** An amount with two decimal places and no currency sign. */
export function formatAmount(amount: number): string {
  return amount.toFixed(2);
}

/**
 * The state of the patron's amounts (getPatronFines). While a load runs, the
 * page keeps the amounts of the last load, so that the summary card does not
 * flicker; `fines` is undefined before the first answer.
 */
export type FinesState =
  | { state: "loading"; fines: PatronFines | undefined }
  | { state: "loaded"; fines: PatronFines }
  | { state: "failed"; failure: Failure };

export type FinesEvent =
  | { kind: "load-started" }
  | { kind: "load-ended"; outcome: Outcome<PatronFines> };

export const loadingFines: FinesState = { state: "loading", fines: undefined };

export function nextFines(state: FinesState, event: FinesEvent): FinesState {
  if (event.kind === "load-started") {
    return {
      state: "loading",
      fines: state.state === "failed" ? undefined : state.fines,
    };
  }
  return event.outcome.ok
    ? { state: "loaded", fines: event.outcome.data }
    : { state: "failed", failure: event.outcome.failure };
}

function knownFines(state: FinesState): PatronFines | undefined {
  return state.state === "failed" ? undefined : state.fines;
}

export const notAvailable = "Not available";

/**
 * The row "Owes" of the summary card (step 1, which brief 024, step 2,
 * keeps). `owing` is true when "Owes" shows an amount, which the card shows
 * in red.
 */
export function finesSummary(state: FinesState): {
  owes: string;
  owing: boolean;
} {
  if (state.state === "failed") {
    return { owes: notAvailable, owing: false };
  }
  const fines = state.fines;
  if (fines === undefined) {
    return { owes: "", owing: false };
  }
  return {
    owes: fines.owed > 0 ? formatAmount(fines.owed) : "Nothing",
    owing: fines.owed > 0,
  };
}

/**
 * What follows "Owes: {amount}" above the charges: ", of which deferred:
 * {amount}" while some of it is deferred, and otherwise nothing (brief 030,
 * part 2, step 7).
 */
export function deferredPart(state: FinesState): string {
  const deferred = knownFines(state)?.deferredOwed ?? 0;
  return deferred > 0 ? `, of which deferred: ${formatAmount(deferred)}` : "";
}

/**
 * The notice of the Check out tab, or undefined when the patron owes nothing
 * that is not deferred (brief 030, part 2, step 7). It does not stop the
 * checkout.
 */
export function owesNotice(state: FinesState): string | undefined {
  const fines = knownFines(state);
  if (fines === undefined) {
    return undefined;
  }
  const notDeferred = sumOfAmounts(fines.owed, -fines.deferredOwed);
  return notDeferred > 0
    ? `This patron owes ${formatAmount(notDeferred)}. Take payment on the Fines tab, or defer the charges.`
    : undefined;
}

/** "Fines", or "Fines (5.00)" when the patron owes money (step 2). */
export function finesTabLabel(state: FinesState): string {
  const owed = knownFines(state)?.owed ?? 0;
  return owed > 0 ? `Fines (${formatAmount(owed)})` : "Fines";
}

/**
 * The amount on "Pay", or undefined when "Pay" is not shown: while the amount
 * owed is not known or is being loaded again (step 12), when the patron owes
 * nothing (step 3), with unapplied credit (step 13), and for one minute after
 * a failure (step 7).
 */
export function payableAmount(
  state: FinesState,
  held: boolean,
): number | undefined {
  if (state.state !== "loaded" || held) {
    return undefined;
  }
  const { owed, unappliedCredit } = state.fines;
  return owed > 0 && unappliedCredit === 0 ? owed : undefined;
}

/** Whether a charge that is still owed shows "Waive": not with unapplied credit (step 13), nor for one minute after a failure (step 7). */
export function waiverOffered(state: FinesState, held: boolean): boolean {
  return !held && (knownFines(state)?.unappliedCredit ?? 0) === 0;
}

/** The warning of step 13, or undefined when Koha has applied every credit. */
export function unappliedCreditWarning(state: FinesState): string | undefined {
  const credit = knownFines(state)?.unappliedCredit ?? 0;
  return credit > 0
    ? `This patron has ${formatAmount(credit)} of credit that Koha has not set against the charges. Tell the maintainer.`
    : undefined;
}

/** "{first name} {last name}" for the dialog "Take payment", or "the patron" when Koha holds neither. */
export function payerName(
  firstName: string | null | undefined,
  lastName: string | null | undefined,
): string {
  const name = [firstName, lastName]
    .filter((part) => part !== null && part !== undefined && part !== "")
    .join(" ");
  return name === "" ? "the patron" : name;
}

/** The text of the dialog "Take payment" (step 3). */
export function paymentQuestion(amount: number, name: string): string {
  return `Record a payment of ${formatAmount(amount)} from ${name}? This pays every charge below that is owed.`;
}

/** The text of the dialog "Waive charge" (step 5). */
export function waiverQuestion(row: ChargeRow): string {
  const book = row.title === null ? "" : ` for ${row.title}`;
  return `Waive ${formatAmount(row.owedAmount)} for ${row.charge}${book}? The patron will not have to pay it.`;
}

/** What staff asked for: a payment of the whole amount, or a waiver of one charge. */
export type FinesAction =
  | { kind: "payment"; amount: number }
  | { kind: "waiver"; amount: number; chargeId: string };

/**
 * What the tab shows after a payment or a waiver:
 * - `done`: the line of step 4 or 5.
 * - `refused`: a Problem Details answer that says nothing was recorded, such
 *   as the 400, 404, and 409 answers of part 3, with its title and detail
 *   (step 6).
 * - `failed`: a server failure or no usable answer, after which the payment
 *   or waiver may have been recorded, with the sentence of step 7. "Pay" and
 *   "Waive" are then hidden for one minute (part 5).
 *
 * After each of them the page loads the amounts and both tables again.
 */
export type FinesAnswerView =
  | { kind: "done"; line: string }
  | { kind: "refused"; failure: Failure }
  | { kind: "failed"; failure: Failure; line: string };

export function finesAnswerView(
  action: FinesAction,
  outcome: Outcome<undefined>,
): FinesAnswerView {
  const amount = formatAmount(action.amount);
  if (outcome.ok) {
    return {
      kind: "done",
      line:
        action.kind === "payment"
          ? `Payment of ${amount} recorded.`
          : `Charge of ${amount} waived.`,
    };
  }
  const { failure } = outcome;
  if (!isServerFailureOrNoAnswer(failure)) {
    return { kind: "refused", failure };
  }
  const may =
    action.kind === "payment"
      ? "The payment may have been recorded."
      : "The charge may have been waived.";
  return {
    kind: "failed",
    failure,
    line: `${may} Wait one minute, then check the charges below before you try again.`,
  };
}

/** How long "Pay" and "Waive" stay hidden after a failure, and when the page loads the amounts a second time (step 7). */
export const holdAfterFailureMs = 60_000;

/** The calendar date of a date-time, as Koha recorded it, without a change of time zone. */
function dateOf(dateTime: string): string {
  return dateTime.slice(0, 10);
}

function shown(value: string | null): string {
  return value === null || value === "" ? dash : value;
}

const chargeKindLabels: Record<Charge["kind"], string> = {
  overdue: "Overdue fine",
  lost: "Lost book",
  enrolment: "Enrolment fee",
  membership_renewal: "Membership renewal fee",
  membership_upgrade: "Membership upgrade fee",
  processing: "Processing fee",
  rental: "Rental fee",
  other: "Other charge",
};

const creditKindLabels: Record<Credit["kind"], string> = {
  payment: "Payment",
  waiver: "Waiver",
  other: "Other credit",
};

/** One row of "Charges" (step 8), with every value as staff see it. */
export interface ChargeRow {
  id: string;
  date: string;
  charge: string;
  book: string;
  /** The title, for the dialog "Waive charge"; null when the charge names no book or the book was deleted. */
  title: string | null;
  amount: string;
  owed: string;
  owedAmount: number;
  /** Whether the charge is still owed, so that it can have "Waive" and "Defer". */
  owing: boolean;
  /** Whether staff deferred the charge, which then shows "Deferred" and "Undo" (brief 030, part 2, step 7). */
  deferred: boolean;
}

export function chargeRows(charges: readonly Charge[]): ChargeRow[] {
  return charges.map((charge) => {
    const title = charge.itemId === null ? null : charge.title;
    return {
      id: charge.id,
      date: dateOf(charge.date),
      charge: chargeKindLabels[charge.kind],
      book: title === null ? dash : `${title} (${shown(charge.barcode)})`,
      title,
      amount: formatAmount(charge.amount),
      owed: charge.owed > 0 ? formatAmount(charge.owed) : "Settled",
      owedAmount: charge.owed,
      owing: charge.owed > 0,
      deferred: charge.deferred,
    };
  });
}

/** One row of "Payments and waivers" (step 9). */
export interface CreditRow {
  id: string;
  date: string;
  kind: string;
  amount: string;
}

export function creditRows(credits: readonly Credit[]): CreditRow[] {
  return credits.map((credit) => ({
    id: credit.id,
    date: dateOf(credit.date),
    kind: creditKindLabels[credit.kind],
    amount: formatAmount(credit.amount),
  }));
}

/** One row of "Late books not yet returned" (step 10). */
export interface LateBookRow {
  key: string;
  book: string;
  dueDate: string;
  daysLate: string;
  fine: string;
}

export function lateBookRows(books: readonly LateBook[]): LateBookRow[] {
  return books.map((book) => ({
    key: book.itemId,
    book: `${shown(book.title)} (${shown(book.barcode)})`,
    dueDate: book.dueDate,
    daysLate: String(book.daysLate),
    fine: formatAmount(book.estimatedFine),
  }));
}

/** "Total: N charges" above "Charges" (FE-008). */
export function chargesTotalLine(total: number): string {
  return `Total: ${formatCount(total)} ${total === 1 ? "charge" : "charges"}`;
}

/** "Total: N payments and waivers" above "Payments and waivers" (FE-008). */
export function creditsTotalLine(total: number): string {
  return `Total: ${formatCount(total)} ${total === 1 ? "payment or waiver" : "payments and waivers"}`;
}
