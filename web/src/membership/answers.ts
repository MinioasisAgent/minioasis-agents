import type { components } from "@/api/generated/schema";
import { isEnrolmentFeePayment } from "@/patrons/answers";

/**
 * The API's types for the upgrade and the renewal of a membership (brief
 * 029, FE-005), and the checks that an answer has the shape the dialogs rely
 * on. A success of another shape counts as no usable answer. These checks
 * hold no library rule.
 */

export type UpgradeOption = components["schemas"]["UpgradeOption"];
export type UpgradeOptions = components["schemas"]["UpgradeOptions"];
export type RenewalOption = components["schemas"]["RenewalOption"];
export type RenewalOptions = components["schemas"]["RenewalOptions"];
export type MembershipChange = components["schemas"]["MembershipChange"];
export type UpgradeResult = components["schemas"]["UpgradeResult"];
export type RenewalResult = components["schemas"]["RenewalResult"];
export type Termination = components["schemas"]["Termination"];
export type TerminationResult = components["schemas"]["TerminationResult"];

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

function isAmount(value: unknown): value is number {
  return typeof value === "number" && Number.isFinite(value);
}

function isText(value: unknown): value is string {
  return typeof value === "string" && value !== "";
}

function isTextOrNull(value: unknown): value is string | null {
  return isText(value) || value === null;
}

function isLength(value: unknown): value is 30 | 365 {
  return value === 30 || value === 365;
}

function isUpgradeOption(data: unknown): data is UpgradeOption {
  return (
    isObject(data) &&
    isText(data.patronTypeId) &&
    typeof data.patronTypeName === "string" &&
    typeof data.daysLeft === "number" &&
    Number.isInteger(data.daysLeft) &&
    isAmount(data.currentFee) &&
    isLength(data.currentDays) &&
    isAmount(data.credit) &&
    isAmount(data.newFee) &&
    isLength(data.newDays) &&
    isAmount(data.newTypeCost) &&
    isAmount(data.amount) &&
    isText(data.expiryDate) &&
    typeof data.expiryChanges === "boolean" &&
    isAmount(data.depositDifference)
  );
}

export function isUpgradeOptions(data: unknown): data is UpgradeOptions {
  return (
    isObject(data) &&
    (data.unavailableBecause === "expired" ||
      data.unavailableBecause === "type_booked" ||
      data.unavailableBecause === "terminated" ||
      data.unavailableBecause === null) &&
    (data.bookedPatronTypeId === undefined ||
      isTextOrNull(data.bookedPatronTypeId)) &&
    (data.bookedFrom === undefined || isTextOrNull(data.bookedFrom)) &&
    Array.isArray(data.options) &&
    data.options.every(isUpgradeOption)
  );
}

function isRenewalOption(data: unknown): data is RenewalOption {
  return (
    isObject(data) &&
    isText(data.patronTypeId) &&
    typeof data.patronTypeName === "string" &&
    isText(data.start) &&
    isText(data.end) &&
    isAmount(data.fee) &&
    isTextOrNull(data.typeChangesOn) &&
    isAmount(data.depositDifference)
  );
}

export function isRenewalOptions(data: unknown): data is RenewalOptions {
  return (
    isObject(data) &&
    isText(data.lastTermPatronTypeId) &&
    Array.isArray(data.options) &&
    data.options.every(isRenewalOption)
  );
}

export function isUpgradeResult(data: unknown): data is UpgradeResult {
  return (
    isObject(data) &&
    isText(data.patronTypeId) &&
    isText(data.expiryDate) &&
    isAmount(data.amount) &&
    isEnrolmentFeePayment(data.payment) &&
    (data.stoppedAt === "patron_type" ||
      data.stoppedAt === "payment" ||
      data.stoppedAt === null)
  );
}

export function isRenewalResult(data: unknown): data is RenewalResult {
  return (
    isObject(data) &&
    isText(data.expiryDate) &&
    isTextOrNull(data.nextPatronTypeId) &&
    isTextOrNull(data.nextPatronTypeFrom) &&
    isAmount(data.fee) &&
    isEnrolmentFeePayment(data.payment) &&
    (data.stoppedAt === "next_type" ||
      data.stoppedAt === "membership" ||
      data.stoppedAt === "termination" ||
      data.stoppedAt === "payment" ||
      data.stoppedAt === null)
  );
}

export function isTerminationResult(data: unknown): data is TerminationResult {
  return (
    isObject(data) &&
    isEnrolmentFeePayment(data.payment) &&
    (data.stoppedAt === "payment" || data.stoppedAt === null)
  );
}
