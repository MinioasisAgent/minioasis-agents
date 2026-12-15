import type { components } from "@/api/generated/schema";

/**
 * The API's types for patrons (FE-005), and the checks that an answer has the
 * shape the pages rely on. A success of another shape counts as no usable
 * answer (brief 003, part 2, step 9). These checks hold no library rule: they
 * only keep a page from showing something it cannot read.
 */

export type PatronType = components["schemas"]["PatronType"];
export type PatronAdvancedSearch =
  components["schemas"]["PatronAdvancedSearch"];
export type NewPatron = components["schemas"]["NewPatron"];
export type PatronUpdate = components["schemas"]["PatronUpdate"];
export type AddedPatron = components["schemas"]["Patron"];
export type PatronRecord = components["schemas"]["PatronRecord"];
export type EnrolmentFeePayment = AddedPatron["enrolmentFeePayment"];
export type PatronSearch = components["schemas"]["PatronSearch"];
export type PatronSearchResult = components["schemas"]["PatronSearchResult"];
export type PatronSummary = components["schemas"]["PatronSummary"];
export type PatronStatus = components["schemas"]["PatronStatus"];
export type PatronState = PatronStatus["state"];

const payments: readonly unknown[] = [
  "none",
  "recorded",
  "not_confirmed",
] satisfies EnrolmentFeePayment[];

export function isEnrolmentFeePayment(
  value: unknown,
): value is EnrolmentFeePayment {
  return payments.includes(value);
}

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

function isFee(value: unknown): value is number {
  return typeof value === "number" && Number.isFinite(value);
}

export function isPatronTypeList(data: unknown): data is PatronType[] {
  return (
    Array.isArray(data) &&
    data.every(
      (entry) =>
        isObject(entry) &&
        typeof entry.id === "string" &&
        typeof entry.name === "string" &&
        isFee(entry.enrolmentFee) &&
        isTextOrNull(entry.newMembershipEnd) &&
        (entry.deposit === null || isFee(entry.deposit)),
    )
  );
}

export function isAddedPatron(data: unknown): data is AddedPatron {
  return (
    isObject(data) &&
    typeof data.id === "string" &&
    data.id !== "" &&
    isFee(data.enrolmentFee) &&
    isEnrolmentFeePayment(data.enrolmentFeePayment) &&
    isFee(data.deposit)
  );
}

const states: readonly unknown[] = [
  "active",
  "suspended",
  "terminated",
] satisfies PatronState[];

function isPatronState(value: unknown): value is PatronState {
  return states.includes(value);
}

/** The status of brief 030, rule 2, as brief 036, rule 2, changes it, which the row "Status" shows. */
function isPatronStatus(data: unknown): data is PatronStatus {
  return (
    isObject(data) &&
    isPatronState(data.state) &&
    (data.suspendedBecause === "expired" ||
      data.suspendedBecause === "owes" ||
      data.suspendedBecause === "late_books" ||
      data.suspendedBecause === null) &&
    isFee(data.owed) &&
    isFee(data.deposit) &&
    isFee(data.lateFinesSoFar) &&
    isTextOrNull(data.terminatedOn) &&
    (data.terminationReason === "deposit_withdrawn" ||
      data.terminationReason === "rules_broken" ||
      data.terminationReason === null)
  );
}

/** A patron's record. The patron's page shows the status from `status` (brief 030). */
export function isPatronRecord(data: unknown): data is PatronRecord {
  return (
    isObject(data) &&
    typeof data.id === "string" &&
    typeof data.expired === "boolean" &&
    isPatronStatus(data.status)
  );
}

function isTextOrNull(value: unknown): value is string | null {
  return typeof value === "string" || value === null;
}

function isPatronSummary(data: unknown): data is PatronSummary {
  return (
    isObject(data) &&
    typeof data.id === "string" &&
    data.id !== "" &&
    isTextOrNull(data.cardNumber) &&
    isTextOrNull(data.firstName) &&
    isTextOrNull(data.lastName) &&
    isTextOrNull(data.chineseName) &&
    isTextOrNull(data.ic) &&
    isTextOrNull(data.mobile) &&
    typeof data.patronTypeName === "string" &&
    isTextOrNull(data.expiryDate) &&
    typeof data.expired === "boolean" &&
    (data.gender === "male" ||
      data.gender === "female" ||
      data.gender === null) &&
    isTextOrNull(data.dateEnrolled) &&
    isTextOrNull(data.note) &&
    isPatronState(data.state)
  );
}

export function isPatronSearchResult(
  data: unknown,
): data is PatronSearchResult {
  return (
    isObject(data) &&
    typeof data.total === "number" &&
    Number.isInteger(data.total) &&
    Array.isArray(data.patrons) &&
    data.patrons.every(isPatronSummary)
  );
}
