import {
  PaymentIcon,
  WaiverIcon,
  type ColourIcon,
} from "@/components/ColourIcons";
import { isServerFailureOrNoAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { shownData, type Loaded } from "@/lib/load";
import { dateOfDateTime, dateTimeText } from "@/lib/dateTime";
import { titlePageLink, type LinkCell } from "@/lib/links";
import { formatCount } from "@/lib/paging";
import { dash, sumOfAmounts } from "@/patrons/display";
import type { Charge, Credit, PatronFines } from "./answers";

/**
 * What the patron's page shows about money (briefs 022, 037, and 060, part 2).
 * This is presentation only: the amounts, the order of the lists, which charges
 * are still on loan, and every check of a payment or a waiver are the
 * backend's.
 */

/** An amount with two decimal places and no currency sign. */
export function formatAmount(amount: number): string {
  return amount.toFixed(2);
}

/**
 * The state of the patron's amounts (getPatronFines). While a load runs, the
 * page keeps the amounts of the last load, so that the summary card does not
 * flicker.
 */
export type FinesState = Loaded<PatronFines>;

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
  const fines = state.data;
  if (fines === undefined) {
    return { owes: "", owing: false };
  }
  return {
    owes: fines.owed > 0 ? formatAmount(fines.owed) : "Nothing",
    owing: fines.owed > 0,
  };
}

/**
 * What follows "Owes: {amount}" above the charges: ", of which for books not
 * yet checked in: {amount}" while some of it is the fine of a book still on loan,
 * and otherwise nothing (brief 037, part 2, step 1). That amount is what the
 * patron owes beyond what can be paid now. While a deposit movement is not
 * finished, what cannot be paid also holds the entries of that movement
 * (brief 060, rule 8), so the amount for the books is not known.
 */
export function notReturnedPart(state: FinesState): string {
  const fines = shownData(state);
  const notReturned =
    fines === undefined || fines.deposit.unfinished
      ? 0
      : sumOfAmounts(fines.owed, -fines.payable);
  return notReturned > 0
    ? `, of which for books not yet checked in: ${formatAmount(notReturned)}`
    : "";
}

/**
 * The notice of the Check out tab (brief 030, part 2, step 7), or undefined
 * while the amounts are not known or `payable` is 0. Its amount is
 * `payable`, every charge that can be paid now (brief 037, part 2, step 3).
 * It does not stop the checkout.
 */
export function owesNotice(state: FinesState): string | undefined {
  const payable = shownData(state)?.payable ?? 0;
  return payable > 0
    ? `This patron owes ${formatAmount(payable)}. Take payment on the Fines tab.`
    : undefined;
}

/** "Fines", or "Fines (5.00)" when the patron owes money (step 2). */
export function finesTabLabel(state: FinesState): string {
  const owed = shownData(state)?.owed ?? 0;
  return owed > 0 ? `Fines (${formatAmount(owed)})` : "Fines";
}

/**
 * The amount on "Pay", which is `payable` (brief 037, part 2, step 3), or
 * undefined when "Pay" is not shown: while the amounts are not known or are
 * being loaded again (step 12), when nothing can be paid now, with unapplied
 * credit (step 13), for one minute after a failure (step 7), and until an
 * unfinished deposit movement is finished (brief 060, part 2, step 2).
 */
export function payableAmount(
  state: FinesState,
  held: boolean,
): number | undefined {
  if (state.state !== "loaded" || held) {
    return undefined;
  }
  const { payable, unappliedCredit, deposit } = state.data;
  return payable > 0 && unappliedCredit === 0 && !deposit.unfinished
    ? payable
    : undefined;
}

/**
 * The line in place of "Pay" when the patron owes only fines of books still
 * on loan (brief 037, part 2, step 3), or undefined otherwise. An unfinished
 * deposit movement is also owed and cannot be paid, so the line does not show
 * then (brief 060, rule 8).
 */
export function paidAfterReturnLine(state: FinesState): string | undefined {
  const fines = shownData(state);
  return fines !== undefined &&
    fines.owed > 0 &&
    fines.payable === 0 &&
    !fines.deposit.unfinished
    ? "Fines of books not yet checked in are paid after they are checked in."
    : undefined;
}

/**
 * Whether the charges that can be waived show "Waive": not with unapplied
 * credit (step 13), nor for one minute after a failure (step 7), nor until an
 * unfinished deposit movement is finished (brief 060, part 2, step 2). Which
 * charges can be waived is `ChargeRow.waivable`.
 */
export function waiverOffered(state: FinesState, held: boolean): boolean {
  const fines = shownData(state);
  return (
    !held &&
    (fines?.unappliedCredit ?? 0) === 0 &&
    fines?.deposit.unfinished !== true
  );
}

/** The warning of step 13, or undefined when Koha has applied every credit. */
export function unappliedCreditWarning(state: FinesState): string | undefined {
  const credit = shownData(state)?.unappliedCredit ?? 0;
  return credit > 0
    ? `This patron has ${formatAmount(credit)} of credit that has not been set against the charges. Tell the maintainer.`
    : undefined;
}

/** The line "Deposit held: {held}" below "Owes" (brief 060, part 2, step 2). Its amount is empty while it is not known. */
export function depositHeldLine(state: FinesState): string {
  const deposit = shownData(state)?.deposit;
  return `Deposit held: ${deposit === undefined ? "" : formatAmount(deposit.held)}`;
}

/** The deposit due minus the deposit held, in cents: staff collect it when it is above 0, and hand it back when it is below 0. */
function depositDifference({ due, held }: PatronFines["deposit"]): number {
  return sumOfAmounts(due, -held);
}

/**
 * What follows "Deposit held" when the deposit held differs from the deposit
 * due, or undefined otherwise. It shows only for a patron who is known not to
 * be terminated: `terminated` is undefined until the patron's record has
 * arrived (brief 060, part 2, step 2).
 */
export function depositDueLine(
  state: FinesState,
  terminated: boolean | undefined,
): string | undefined {
  const deposit = shownData(state)?.deposit;
  return deposit !== undefined &&
    terminated === false &&
    depositDifference(deposit) !== 0
    ? `The deposit due is ${formatAmount(deposit.due)}.`
    : undefined;
}

/**
 * The difference that "Collect" (above 0) or "Hand back" (below 0) records,
 * or undefined when neither is shown: for a terminated patron, when the
 * deposit held is the deposit due, while a deposit movement is not finished,
 * while a deposit charge is unpaid, and whenever "Pay" is hidden because the
 * amounts are not known, credit is unapplied, or a failure was less than one
 * minute ago (brief 060, part 2, steps 2 and 6).
 */
export function settlementDifference(
  state: FinesState,
  held: boolean,
  terminated: boolean | undefined,
): number | undefined {
  if (state.state !== "loaded" || held || terminated !== false) {
    return undefined;
  }
  const { unappliedCredit, deposit } = state.data;
  if (unappliedCredit > 0 || deposit.unfinished || deposit.unpaid > 0) {
    return undefined;
  }
  const difference = depositDifference(deposit);
  return difference === 0 ? undefined : difference;
}

/** The text of the button that settles the difference: "Collect 20.00" or "Hand back 20.00". */
export function settlementLabel(difference: number): string {
  const amount = formatAmount(Math.abs(difference));
  return difference > 0 ? `Collect ${amount}` : `Hand back ${amount}`;
}

/** The title and the text of the dialog that the button opens (brief 060, part 2, step 2). */
export function settlementQuestion(
  difference: number,
  name: string,
): { title: string; question: string } {
  const amount = formatAmount(Math.abs(difference));
  return difference > 0
    ? {
        title: "Collect deposit",
        question: `Record ${amount} of deposit collected from ${name}?`,
      }
    : {
        title: "Hand back deposit",
        question: `Record ${amount} of deposit handed back to ${name}?`,
      };
}

/** The warning while a deposit movement is not finished (brief 060, part 2, step 2), or undefined otherwise. */
export function unfinishedDepositWarning(
  state: FinesState,
): string | undefined {
  return shownData(state)?.deposit.unfinished === true
    ? "A deposit movement was not finished. Press Finish before you take payment or hand back money."
    : undefined;
}

/** Whether "Finish" shows: while a movement is not finished, unless "Pay" is hidden for a reason of brief 022 (brief 060, part 2, steps 2 and 6). */
export function finishOffered(state: FinesState, held: boolean): boolean {
  return (
    state.state === "loaded" &&
    !held &&
    state.data.deposit.unfinished &&
    state.data.unappliedCredit === 0
  );
}

export const finishingLine = "Finishing…";

/** What `LeaveGuard` asks while "Finish" runs, so that staff do not come back and press it a second time. */
export const leaveWhileFinishingQuestion =
  "The deposit movement is still being finished. Leave this page?";

/** "{first name} {last name}" for the dialogs of the Fines tab, or "the patron" when Koha holds neither. */
export function payerName(
  firstName: string | null | undefined,
  lastName: string | null | undefined,
): string {
  const name = [firstName, lastName]
    .filter((part) => part !== null && part !== undefined && part !== "")
    .join(" ");
  return name === "" ? "the patron" : name;
}

/** The text of the dialog "Take payment" (brief 037, part 2, step 3). */
export function paymentQuestion(amount: number, name: string): string {
  return `Record a payment of ${formatAmount(amount)} from ${name}? This pays every charge below that is owed, except the fines of books not yet checked in.`;
}

/** The text of the dialog "Waive charge" (step 5). */
export function waiverQuestion(row: ChargeRow): string {
  const book = row.title === null ? "" : ` for ${row.title}`;
  return `Waive ${formatAmount(row.owedAmount)} for ${row.charge}${book}? The patron will not have to pay it.`;
}

/** The longest reason of a waiver, in characters after trimming (rule 5). */
const waiverReasonMaxLength = 200;

/**
 * The check of the field "Reason" of the dialog "Waive charge" (step 5,
 * FE-007). `reason` is the trimmed text to send, or undefined while the field
 * is not valid; `line` then says below the field what to type. The backend
 * repeats the check (rule 5).
 */
export function checkWaiverReason(text: string): {
  reason: string | undefined;
  line: string | undefined;
  tooLong: boolean;
} {
  const reason = text.trim();
  if (reason === "") {
    return { reason: undefined, line: "Type the reason.", tooLong: false };
  }
  if (reason.length > waiverReasonMaxLength) {
    return {
      reason: undefined,
      line: `Type at most ${String(waiverReasonMaxLength)} characters.`,
      tooLong: true,
    };
  }
  return { reason, line: undefined, tooLong: false };
}

/** What staff confirm in a dialog: a payment of every charge that can be paid now, a waiver of one charge, or the deposit difference that they collect or hand back. */
export type ConfirmedAction =
  | { kind: "payment"; amount: number }
  | { kind: "waiver"; amount: number; chargeId: string }
  | { kind: "settlement"; difference: number };

/** What staff asked for on the tab. "Finish" is a `completion`, which asks no question. */
export type FinesAction = ConfirmedAction | { kind: "completion" };

/** What the tab says after `action`: once it was recorded, and after a failure, when it may have been. */
function actionLines(action: FinesAction): { done: string; may: string } {
  switch (action.kind) {
    case "payment":
      return {
        done: `Payment of ${formatAmount(action.amount)} recorded.`,
        may: "The payment may have been recorded.",
      };
    case "waiver":
      return {
        done: `Charge of ${formatAmount(action.amount)} waived.`,
        may: "The charge may have been waived.",
      };
    case "settlement": {
      const amount = formatAmount(Math.abs(action.difference));
      return {
        done:
          action.difference > 0
            ? `Deposit of ${amount} collected.`
            : `Deposit of ${amount} handed back.`,
        may: "The deposit may have been recorded.",
      };
    }
    case "completion":
      return {
        done: "Deposit movement finished.",
        may: "The deposit movement may have been finished.",
      };
  }
}

/**
 * What the tab shows after an action:
 * - `done`: the line of step 4 or 5, or the matching line for the deposit.
 * - `refused`: a Problem Details answer that says nothing was recorded, such
 *   as the 400, 404, and 409 answers of part 3, with its title and detail
 *   (step 6).
 * - `failed`: a server failure or no usable answer, after which the action
 *   may have been recorded, with the sentence of step 7. Every button of the
 *   tab that writes is then hidden for one minute (part 5, and brief 060,
 *   part 2, step 6).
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
  const lines = actionLines(action);
  if (outcome.ok) {
    return { kind: "done", line: lines.done };
  }
  const { failure } = outcome;
  if (!isServerFailureOrNoAnswer(failure)) {
    return { kind: "refused", failure };
  }
  return {
    kind: "failed",
    failure,
    line: `${lines.may} Wait one minute, then check the charges below before you try again.`,
  };
}

/**
 * The line while the buttons that write are hidden for one minute (brief 060,
 * part 2, step 6), or undefined otherwise. After a failure of the tab itself,
 * the panel already says to wait one minute.
 */
export function buttonsHiddenLine(
  held: boolean,
  answer: FinesAnswerView | undefined,
): string | undefined {
  return held && answer?.kind !== "failed"
    ? "Koha may still be recording the last entry. The buttons appear again after one minute."
    : undefined;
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
  deposit_collected: "Deposit collected",
  deposit_handed_back: "Deposit handed back",
  donation: "Donation",
  deposit_kept: "Deposit kept",
  other: "Other charge",
};

/** The kinds that are entries of the deposit, which cannot be waived (brief 060, part 2, step 3). */
const depositKinds: ReadonlySet<Charge["kind"]> = new Set([
  "deposit_collected",
  "deposit_handed_back",
  "donation",
  "deposit_kept",
]);

/** The words and the icon of each kind of credit (brief 015, part 2, step 8, and brief 060, part 2, step 4). */
const creditKinds: Record<
  Credit["kind"],
  { text: string; icon: ColourIcon | undefined }
> = {
  payment: { text: "Payment", icon: PaymentIcon },
  waiver: { text: "Waiver", icon: WaiverIcon },
  from_deposit: { text: "Taken from the deposit", icon: undefined },
  opening_deposit: { text: "Deposit held at opening", icon: undefined },
  other: { text: "Other credit", icon: undefined },
};

/** One row of "Charges" (step 8), with every value as staff see it. */
export interface ChargeRow {
  id: string;
  date: string;
  charge: string;
  /** "{title} ({barcode})", one link to the title's page (brief 052, part 2, step 6). */
  book: LinkCell;
  /** The title, for the dialog "Waive charge"; null when the charge names no book or the book was deleted. */
  title: string | null;
  /** The calculation of an upgrade fee or the broken rule of a kept deposit, and "—" otherwise (brief 060, part 2, step 3). */
  note: string;
  /**
   * The dates of the loan that the charge comes from, `YYYY-MM-DD` in the
   * library's time (step 8). All three are empty when the charge comes from
   * no loan, and "Checked in" is empty while the book is on loan.
   */
  checkedOut: string;
  due: string;
  checkedIn: string;
  amount: string;
  owed: string;
  owedAmount: number;
  /**
   * Whether the charge can have "Waive": it is still owed (step 5), it is not
   * the fine of a book still on loan (brief 037, part 2, step 4), and it is
   * not an entry of the deposit (brief 060, part 2, step 3).
   */
  waivable: boolean;
}

export function chargeRows(charges: readonly Charge[]): ChargeRow[] {
  return charges.map((charge) => {
    const title = charge.itemId === null ? null : charge.title;
    return {
      id: charge.id,
      date: dateTimeText(charge.date),
      charge: charge.stillOnLoan
        ? "Overdue fine (book not checked in)"
        : chargeKindLabels[charge.kind],
      book: titlePageLink(
        title === null ? null : charge.titleId,
        title === null ? dash : `${title} (${shown(charge.barcode)})`,
      ),
      title,
      note: shown(charge.note),
      ...loanDates(charge.loan),
      amount: formatAmount(charge.amount),
      owed: charge.owed > 0 ? formatAmount(charge.owed) : "Settled",
      owedAmount: charge.owed,
      waivable:
        charge.owed > 0 &&
        !charge.stillOnLoan &&
        !depositKinds.has(charge.kind),
    };
  });
}

function loanDates(
  loan: Charge["loan"],
): Pick<ChargeRow, "checkedOut" | "due" | "checkedIn"> {
  if (loan === null) {
    return { checkedOut: "", due: "", checkedIn: "" };
  }
  return {
    checkedOut: dateOfDateTime(loan.checkoutDate),
    due: dateOfDateTime(loan.dueDate),
    checkedIn:
      loan.checkinDate === null ? "" : dateOfDateTime(loan.checkinDate),
  };
}

/** One row of "Payments and waivers" (step 9). */
export interface CreditRow {
  id: string;
  date: string;
  kind: string;
  icon: ColourIcon | undefined;
  amount: string;
  /** The reason that staff typed for a waiver, or "—" when the credit has none. */
  reason: string;
}

export function creditRows(credits: readonly Credit[]): CreditRow[] {
  return credits.map((credit) => ({
    id: credit.id,
    date: dateTimeText(credit.date),
    kind: creditKinds[credit.kind].text,
    icon: creditKinds[credit.kind].icon,
    amount: formatAmount(credit.amount),
    reason: shown(credit.reason),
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
