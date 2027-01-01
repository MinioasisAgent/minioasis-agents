import type { ColourIcon } from "@/components/ColourIcons";
import {
  chargeKindLabels,
  creditKindLabels,
  entryIcons,
  formatAmount,
  notAvailable,
} from "@/fines/fines";
import { todayText } from "@/home/home";
import { dateTimeText } from "@/lib/dateTime";
import { plainText, type LinkCell } from "@/lib/links";
import { notLoaded, shownData, type Loaded } from "@/lib/load";
import { formatCount } from "@/lib/paging";
import { dash, patronLink } from "@/patrons/display";
import type {
  DepositHeld,
  MoneyEntry,
  MoneyPatron,
  MoneyTotals,
} from "./answers";

/**
 * What the page "Money" shows (brief 061, part 2, steps 1 to 5). This is
 * presentation only: every amount, total, and sign, the order of the lists,
 * and the check of the dates are the backend's.
 */

/** The dates "From" and "To", each `YYYY-MM-DD`, or "" while its field holds no whole date. */
export interface Period {
  from: string;
  to: string;
}

/** The period when the page opens: today, on the staff computer's clock as on the home page (step 1). */
export function todayOnly(now: Date): Period {
  const today = todayText(now);
  return { from: today, to: today };
}

export function samePeriod(a: Period, b: Period): boolean {
  return a.from === b.from && a.to === b.to;
}

/** What stands below a date field that holds no whole date (FE-007). */
export const dateMissingMessage = "Type a date.";

/** Whether the page can ask for the period: both fields hold a date. The backend checks the order of the two (step 1). */
export function canAskFor(period: Period): boolean {
  return period.from !== "" && period.to !== "";
}

/**
 * The state of a part of the page for the dates that the fields show. An
 * answer or a failure for other dates never shows, so that staff do not
 * compare the drawer with the amounts of another period: until the new answer
 * arrives, the part shows its layout and no amount. `asked` is the period that
 * the page last asked for.
 */
export function stateForDates<T extends { period: Period }>(
  state: Loaded<T>,
  asked: Period,
  dates: Period,
): Loaded<T> {
  if (!samePeriod(asked, dates)) {
    return notLoaded;
  }
  const data = shownData(state);
  return data !== undefined && !samePeriod(data.period, dates)
    ? notLoaded
    : state;
}

/** An amount that can be below 0, with the minus sign of the brief: "50.00" or "−20.00". */
export function amountText(amount: number): string {
  return amount < 0 ? `−${formatAmount(-amount)}` : formatAmount(amount);
}

/** How an entry changes the cash or the deposit held: "+50.00", "−20.00", or "—" when it does not (step 3). */
export function changeText(change: number): string {
  if (change === 0) {
    return dash;
  }
  return change > 0 ? `+${formatAmount(change)}` : amountText(change);
}

/** One total of the period, with its words. */
export interface TotalRow {
  label: string;
  value: string;
}

/**
 * The totals in the groups of step 2: the cash, what moved no cash, and the
 * deposits held at the end of `to`. The values are empty until they arrive,
 * and "Not available" when they cannot be loaded.
 */
export function totalGroups(
  state: Loaded<{ totals: MoneyTotals }>,
  to: string,
): TotalRow[][] {
  const totals = shownData(state)?.totals;
  const row = (label: string, total: keyof MoneyTotals): TotalRow => ({
    label,
    value:
      totals === undefined
        ? state.state === "failed"
          ? notAvailable
          : ""
        : amountText(totals[total]),
  });
  return [
    [
      row("Cash received", "received"),
      row("Cash handed back", "handedBack"),
      row("Cash in the drawer changed by", "cash"),
    ],
    [
      row("Donated from deposits", "donated"),
      row("Deposits kept", "kept"),
      row("Waived", "waived"),
    ],
    [row(`Deposits held at the end of ${to}`, "depositsHeld")],
  ];
}

const entryLabels: Record<MoneyEntry["kind"], string> = {
  ...chargeKindLabels,
  ...creditKindLabels,
};

/** "{name} ({card number})", which opens the patron's page, or "Deleted patron {number}" for a patron who was deleted in Koha (step 3). */
export function moneyPatron(patron: MoneyPatron): LinkCell {
  return patron.cardNumber === null && patron.name === null
    ? plainText(`Deleted patron ${patron.id}`)
    : patronLink(patron);
}

/** One row of "Entries", with every value as staff see it (step 3). */
export interface EntryRow {
  key: string;
  when: string;
  entry: string;
  icon: ColourIcon | undefined;
  patron: LinkCell;
  amount: string;
  cash: string;
  deposit: string;
}

/** The rows in the order of the answer, newest first. An entry has no number in the answer, so a row's key is its place on the page, as on History. */
export function entryRows(entries: readonly MoneyEntry[]): EntryRow[] {
  return entries.map((entry, index) => ({
    key: `${String(index)}|${entry.at}`,
    when: dateTimeText(entry.at),
    entry: entryLabels[entry.kind],
    icon: entryIcons[entry.kind],
    patron: moneyPatron(entry.patron),
    amount: formatAmount(entry.amount),
    cash: changeText(entry.cash),
    deposit: changeText(entry.deposit),
  }));
}

/** One row of "Deposits held", with every value as staff see it (step 4). */
export interface DepositRow {
  id: string;
  patron: LinkCell;
  held: string;
  /** What the patron owes today, or "—" for a deleted patron. */
  owes: string;
}

/** The rows in the order of the answer, the largest deposit first. A deposit below 0 shows its minus sign. */
export function depositRows(deposits: readonly DepositHeld[]): DepositRow[] {
  return deposits.map(({ patron, held, owes }) => ({
    id: patron.id,
    patron: moneyPatron(patron),
    held: amountText(held),
    owes: owes === null ? dash : formatAmount(owes),
  }));
}

/** "Total: N entries" above "Entries" (FE-008). */
export function entriesTotalLine(total: number): string {
  return `Total: ${formatCount(total)} ${total === 1 ? "entry" : "entries"}`;
}

/** "Total: N patrons" above "Deposits held" (FE-008). */
export function depositsTotalLine(total: number): string {
  return `Total: ${formatCount(total)} ${total === 1 ? "patron" : "patrons"}`;
}

/** The line below "Deposits held" (step 4). */
export const depositsHeldNote =
  "A deposit counts from the moment it is recorded. If the patron still owes money, open the Fines tab to see whether the deposit was paid.";
