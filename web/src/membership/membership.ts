import { isServerFailureOrNoAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { formatAmount } from "@/fines/fines";
import type { PatronRecord, PatronType } from "@/patrons/answers";
import { dash } from "@/patrons/display";
import type {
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

/** The line above "Upgrade and record payment", or undefined when there is nothing to collect (step 3). */
export function upgradeCollectLine(amount: number): string | undefined {
  return amount > 0
    ? `Collect ${formatAmount(amount)} from the patron. Upgrade records it as paid.`
    : undefined;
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
  /** "Collect …", or undefined when the fee is 0. */
  collect: string | undefined;
}

export function renewalLines(
  option: RenewalOption,
  record: PatronRecord,
  patronTypes: readonly PatronType[],
): RenewalLines {
  const changesLater =
    !record.expired &&
    record.nextPatronTypeId === null &&
    option.typeChangesOn !== null;
  return {
    term: `${option.start} to ${option.end}`,
    fee: formatAmount(option.fee),
    stays: changesLater
      ? `The patron stays ${patronTypeName(record.patronTypeId, patronTypes)} until ${record.expiryDate ?? dash}. ${option.patronTypeName} starts on ${option.typeChangesOn ?? dash}.`
      : undefined,
    collect:
      option.fee > 0
        ? `Collect ${formatAmount(option.fee)} from the patron. Renew records it as paid.`
        : undefined,
  };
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
 *   of part 5, after the failure of the first write when there is one, and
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
    line: `Reload the page and look at the Fines tab before you try again. If the charge "${chargeKind[action]}" is there, Koha recorded it: waive it first.`,
  };
}

function notSavedView(action: Action): MembershipAnswerView {
  return {
    kind: "stopped",
    failure: undefined,
    line: `The fee was charged, but the ${action} was not saved. Waive the charge "${chargeKind[action]}" on the Fines tab, then try again.`,
  };
}

function notPaidView(action: Action): MembershipAnswerView {
  return {
    kind: "stopped",
    failure: undefined,
    line: `The ${action} was saved, but the payment could not be recorded. Use Pay on the Fines tab.`,
  };
}

/** "{amount} recorded as paid.", or nothing when there was nothing to pay. */
function paidSentence(amount: number, payment: "none" | "recorded"): string {
  return payment === "recorded"
    ? ` ${formatAmount(amount)} recorded as paid.`
    : "";
}

/** `typeName` is the name of the type that staff chose. */
export function upgradeAnswerView(
  outcome: Outcome<UpgradeResult>,
  typeName: string,
): MembershipAnswerView {
  if (!outcome.ok) {
    return failedView("upgrade", outcome.failure);
  }
  const result = outcome.data;
  if (result.stoppedAt === "patron_type") {
    return notSavedView("upgrade");
  }
  if (result.stoppedAt === "payment" || result.payment === "not_confirmed") {
    return notPaidView("upgrade");
  }
  return {
    kind: "done",
    line: `Upgraded to ${typeName}.${paidSentence(result.amount, result.payment)}`,
  };
}

export function renewalAnswerView(
  outcome: Outcome<RenewalResult>,
): MembershipAnswerView {
  if (!outcome.ok) {
    return failedView("renewal", outcome.failure);
  }
  const result = outcome.data;
  if (result.stoppedAt === "next_type" || result.stoppedAt === "membership") {
    return notSavedView("renewal");
  }
  if (result.stoppedAt === "payment" || result.payment === "not_confirmed") {
    return notPaidView("renewal");
  }
  return {
    kind: "done",
    line: `Membership renewed to ${result.expiryDate}.${paidSentence(result.fee, result.payment)}`,
  };
}

export const upgradingLine = "Upgrading…";
export const renewingLine = "Renewing…";
export const chooseUpgradeLine = "Choose a type to upgrade to.";
export const chooseRenewalLine = "Choose a patron type.";

/** What `LeaveGuard` asks while a write runs, so that staff do not miss where it stopped. */
export function leaveWhileRunningQuestion(action: Action): string {
  return `The ${action} is still being recorded. Leave this page?`;
}
