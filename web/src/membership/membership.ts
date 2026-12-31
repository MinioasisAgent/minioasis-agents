import { isServerFailureOrNoAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { formatAmount } from "@/fines/fines";
import type { PatronRecord, PatronType } from "@/patrons/answers";
import {
  dash,
  depositNotCollectedWarning,
  depositNotHandedBackWarning,
  sumOfAmounts,
} from "@/patrons/display";
import type {
  MembershipChange,
  RenewalOption,
  RenewalOptions,
  RenewalResult,
  UpgradeOption,
  UpgradeOptions,
  UpgradeResult,
} from "./answers";

/**
 * What the dialogs "Upgrade" and "Renew membership" say (brief 029, part 2).
 * This is presentation only: every amount, date, list of types, and check is
 * the backend's. Dates are shown as the rest of the patron's page shows
 * them, as the backend sends them.
 */

/** A patron type's name, or its code when it is not in the list. */
export function patronTypeName(
  id: string | null,
  patronTypes: readonly PatronType[],
): string {
  if (id === null || id === "") {
    return dash;
  }
  return patronTypes.find((entry) => entry.id === id)?.name ?? id;
}

/** The value of the row "Next patron type" of the summary card, or undefined when no type is booked (step 1). */
export function nextPatronTypeValue(
  record: PatronRecord,
  patronTypes: readonly PatronType[],
): string | undefined {
  if (record.nextPatronTypeId === null) {
    return undefined;
  }
  const from = record.nextPatronTypeFrom ?? dash;
  return `${patronTypeName(record.nextPatronTypeId, patronTypes)} from ${from}`;
}

/** Why the dialog "Upgrade" offers no type, or undefined when it offers at least one (step 2). */
export function upgradeUnavailableLine(
  options: UpgradeOptions,
  patronTypes: readonly PatronType[],
): string | undefined {
  switch (options.unavailableBecause) {
    case "expired":
      return "The membership has expired. Use Renew membership.";
    case "terminated":
      return "This patron has been terminated. Use Renew membership to rejoin.";
    case "type_booked": {
      const type = patronTypeName(
        options.bookedPatronTypeId ?? null,
        patronTypes,
      );
      return `${type} is booked from ${options.bookedFrom ?? dash}. Upgrade after that date.`;
    }
    case null:
      return options.options.length === 0
        ? "No upgrade is possible for this patron type."
        : undefined;
  }
}

/** One choice of the dialog "Upgrade", with the amount to pay (step 2). */
export function upgradeChoiceLabel(option: UpgradeOption): string {
  return `${option.patronTypeName}: ${formatAmount(option.amount)} to pay`;
}

/** The lines of the calculation of the chosen upgrade, each as a label and a value (step 3). */
export function upgradeCalculationRows(
  option: UpgradeOption,
): [string, string][] {
  const credit = `${formatAmount(option.currentFee)} × ${String(option.daysLeft)} ÷ ${String(option.currentDays)} = ${formatAmount(option.credit)}`;
  const newType: [string, string] = option.expiryChanges
    ? ["The new type", `${formatAmount(option.newFee)} for one year from today`]
    : [
        "The new type for the same days",
        `${formatAmount(option.newFee)} × ${String(option.daysLeft)} ÷ ${String(option.newDays)} = ${formatAmount(option.newTypeCost)}`,
      ];
  return [
    ["Days left, today included", String(option.daysLeft)],
    ["Credit for the days left", credit],
    newType,
    [
      "To pay",
      `${formatAmount(option.newTypeCost)} − ${formatAmount(option.credit)} = ${formatAmount(option.amount)}`,
    ],
    [
      "Expiration date",
      `${option.expiryChanges ? "new" : "unchanged"}, ${option.expiryDate}`,
    ],
  ];
}

/**
 * The lines above "Upgrade and record payment" (step 3). When the new type
 * has a higher deposit, staff collect the amount and the extra deposit
 * together (brief 030, part 2, step 3); otherwise the line of brief 029 says
 * to collect the amount, and there is none when it is 0. A lower deposit is
 * handed back (brief 060, part 2, step 1).
 */
export function upgradeCollectLines(option: UpgradeOption): string[] {
  return collectLines(option.amount, option.depositDifference, "Upgrade");
}

/** The lines of an upgrade or a renewal about the money that staff collect or hand back. `action` is the word for the button that records the payment. */
function collectLines(
  amount: number,
  difference: number,
  action: "Upgrade" | "Renew",
): string[] {
  if (difference > 0) {
    return [
      `Extra deposit: ${formatAmount(difference)}`,
      `Collect ${formatAmount(sumOfAmounts(amount, difference))} from the patron.`,
    ];
  }
  const lines =
    amount > 0
      ? [
          `Collect ${formatAmount(amount)} from the patron. ${action} records it as paid.`,
        ]
      : [];
  return difference < 0
    ? [...lines, `Hand back ${formatAmount(-difference)} of the deposit.`]
    : lines;
}

/**
 * The body of an upgrade: the type that staff chose, with the amounts and the
 * expiration date that the dialog showed (brief 029, rule 4, and brief 060,
 * part 3).
 */
export function upgradeRequest(
  option: UpgradeOption,
  record: PatronRecord,
): MembershipChange {
  return {
    patronTypeId: option.patronTypeId,
    amount: option.amount,
    depositDifference: option.depositDifference,
    expiryDate: record.expiryDate ?? "",
  };
}

/** The body of a renewal, as `upgradeRequest` for an upgrade. */
export function renewalRequest(
  option: RenewalOption,
  record: PatronRecord,
): MembershipChange {
  return {
    patronTypeId: option.patronTypeId,
    amount: option.fee,
    depositDifference: option.depositDifference,
    expiryDate: record.expiryDate ?? "",
  };
}

/** The type that the list of the dialog "Renew membership" starts with: the type of the last booked term, when the list holds it (step 4). */
export function firstRenewalChoice(options: RenewalOptions): string {
  return options.options.some(
    (option) => option.patronTypeId === options.lastTermPatronTypeId,
  )
    ? options.lastTermPatronTypeId
    : "";
}

/** What the dialog "Renew membership" shows for the chosen type (step 4). */
export interface RenewalLines {
  term: string;
  fee: string;
  /**
   * "The patron stays …", only when an unexpired membership with no booked
   * type changes type. While a type is booked, the summary card already shows
   * "Next patron type", and the current type ends the day before the booked
   * date, which the frontend does not calculate.
   */
  stays: string | undefined;
  /**
   * What staff collect or hand back (brief 029, step 4, and brief 030, part
   * 2, steps 3 and 9), one line each; empty when there is nothing to collect.
   */
  collect: string[];
}

export function renewalLines(
  option: RenewalOption,
  record: PatronRecord,
  patronTypes: readonly PatronType[],
): RenewalLines {
  const terminated = record.status.state === "terminated";
  const changesLater =
    !terminated &&
    !record.expired &&
    record.nextPatronTypeId === null &&
    option.typeChangesOn !== null;
  return {
    term: `${option.start} to ${option.end}`,
    fee: formatAmount(option.fee),
    stays: changesLater
      ? `The patron stays ${patronTypeName(record.patronTypeId, patronTypes)} until ${record.expiryDate ?? dash}. ${option.patronTypeName} starts on ${option.typeChangesOn ?? dash}.`
      : undefined,
    collect: renewalCollectLines(option, terminated),
  };
}

/**
 * A terminated patron who rejoins pays the fee and the whole deposit of the
 * chosen type (brief 030, part 2, step 9). Otherwise a higher deposit is
 * collected with the fee, and a lower one is handed back (step 3).
 */
function renewalCollectLines(
  option: RenewalOption,
  terminated: boolean,
): string[] {
  if (terminated) {
    const total = sumOfAmounts(option.fee, option.depositDifference);
    return [`Collect ${formatAmount(total)}: the fee and the deposit.`];
  }
  return collectLines(option.fee, option.depositDifference, "Renew");
}

/**
 * What a dialog shows after "Upgrade and record payment" or "Renew and record
 * payment" (steps 5 to 7, and part 5):
 * - `done`: the dialog closes, and the line shows above the summary card.
 * - `refused`: nothing was written. The dialog shows the backend's title and
 *   detail, and staff may choose again. After a 409 (`reload`), the dialog
 *   reads the patron and the choices again, so that it shows the new
 *   calculation.
 * - `stopped`: Koha may hold a part of the action. The dialog shows the text
 *   of part 5, or of brief 060, part 5, after the failure of the first write when there is one, and
 *   no longer offers the action, so that a second press cannot charge the
 *   patron twice.
 */
export type MembershipAnswerView =
  | { kind: "done"; line: string }
  | { kind: "refused"; failure: Failure; reload: boolean }
  | { kind: "stopped"; failure: Failure | undefined; line: string };

type Action = "upgrade" | "renewal";

const chargeKind: Record<Action, string> = {
  upgrade: "Membership upgrade fee",
  renewal: "Membership renewal fee",
};

function failedView(action: Action, failure: Failure): MembershipAnswerView {
  if (!isServerFailureOrNoAnswer(failure)) {
    return {
      kind: "refused",
      failure,
      reload: failure.kind === "problem" && failure.status === 409,
    };
  }
  return {
    kind: "stopped",
    failure,
    line: `Reload the page and look at the Fines tab before you try again. If the charge "${chargeKind[action]}" is there, it was recorded: waive it first.`,
  };
}

function notSavedView(action: Action): MembershipAnswerView {
  return {
    kind: "stopped",
    failure: undefined,
    line: `The fee was charged, but the ${action} was not saved. Waive the charge "${chargeKind[action]}" on the Fines tab, then try again.`,
  };
}

function notPaidView(action: Action): {
  kind: "stopped";
  failure: undefined;
  line: string;
} {
  return {
    kind: "stopped",
    failure: undefined,
    line: `The ${action} was saved, but the payment could not be recorded. Use Pay on the Fines tab.`,
  };
}

/**
 * What the dialogs show after a write of the deposit failed (brief 060, part
 * 5). `difference` is the deposit difference that the request sent: above 0,
 * staff collected it; below 0, they hand it back.
 */
function depositNotRecordedView(difference: number): MembershipAnswerView {
  return {
    kind: "stopped",
    failure: undefined,
    line:
      difference > 0 ? depositNotCollectedWarning : depositNotHandedBackWarning,
  };
}

/**
 * "{amount} recorded as paid.", or nothing when there was nothing to pay. One
 * payment covers the fee and the deposit that staff collected (brief 060,
 * rule 2), so the amount is the one that the dialog said to collect.
 */
function paidSentence(
  fee: number,
  difference: number,
  payment: "none" | "recorded",
): string {
  return payment === "recorded"
    ? ` ${formatAmount(sumOfAmounts(fee, Math.max(difference, 0)))} recorded as paid.`
    : "";
}

/** `option` is the type that staff chose, with the deposit difference that the request sent. */
export function upgradeAnswerView(
  outcome: Outcome<UpgradeResult>,
  option: Pick<UpgradeOption, "patronTypeName" | "depositDifference">,
): MembershipAnswerView {
  if (!outcome.ok) {
    return failedView("upgrade", outcome.failure);
  }
  const result = outcome.data;
  if (result.stoppedAt === "patron_type") {
    return notSavedView("upgrade");
  }
  if (result.stoppedAt === "deposit") {
    return depositNotRecordedView(option.depositDifference);
  }
  if (result.stoppedAt === "payment" || result.payment === "not_confirmed") {
    return notPaidView("upgrade");
  }
  return {
    kind: "done",
    line: `Upgraded to ${option.patronTypeName}.${paidSentence(result.amount, option.depositDifference, result.payment)}`,
  };
}

/** `option` is as for `upgradeAnswerView`. */
export function renewalAnswerView(
  outcome: Outcome<RenewalResult>,
  option: Pick<RenewalOption, "depositDifference">,
): MembershipAnswerView {
  if (!outcome.ok) {
    return failedView("renewal", outcome.failure);
  }
  const result = outcome.data;
  if (result.stoppedAt === "next_type" || result.stoppedAt === "membership") {
    return notSavedView("renewal");
  }
  if (result.stoppedAt === "termination") {
    // A rejoin that could not delete TERMINATED (brief 030, part 5). When
    // the fee was not recorded as paid either, staff are also told to pay.
    const stillTerminated =
      "The membership was renewed, but the patron is still terminated. Tell the maintainer.";
    const notPaid = result.payment !== "recorded" && result.fee > 0;
    return {
      kind: "stopped",
      failure: undefined,
      line: notPaid
        ? `${stillTerminated} ${notPaidView("renewal").line}`
        : stillTerminated,
    };
  }
  if (result.stoppedAt === "deposit") {
    return depositNotRecordedView(option.depositDifference);
  }
  if (result.stoppedAt === "payment" || result.payment === "not_confirmed") {
    return notPaidView("renewal");
  }
  return {
    kind: "done",
    line: `Membership renewed to ${result.expiryDate}.${paidSentence(result.fee, option.depositDifference, result.payment)}`,
  };
}

/**
 * Whether the answer to a write of a dialog was lost, so that Koha may still
 * be working on it. The Fines tab then hides its buttons for one minute
 * (brief 060, part 5, last row).
 */
export function answerWasLost(view: MembershipAnswerView): boolean {
  return view.kind === "stopped" && view.failure !== undefined;
}

export const upgradingLine = "Upgrading…";
export const renewingLine = "Renewing…";
export const chooseUpgradeLine = "Choose a type to upgrade to.";
export const chooseRenewalLine = "Choose a patron type.";

/** What `LeaveGuard` asks while a write runs, so that staff do not miss where it stopped. */
export function leaveWhileRunningQuestion(
  action: Action | "termination",
): string {
  return `The ${action} is still being recorded. Leave this page?`;
}
