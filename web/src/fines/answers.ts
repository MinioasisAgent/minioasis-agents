import type { components } from "@/api/generated/schema";

/**
 * The API's types for fines and payments (FE-005), and the checks that an
 * answer has the shape the Fines tab relies on. A success of another shape
 * counts as no usable answer (brief 003, part 2, step 9). These checks hold
 * no library rule.
 */

export type PatronFines = components["schemas"]["PatronFines"];
export type LateBook = components["schemas"]["LateBook"];
export type Charge = components["schemas"]["Charge"];
export type ChargePage = components["schemas"]["ChargePage"];
export type Credit = components["schemas"]["Credit"];
export type CreditPage = components["schemas"]["CreditPage"];

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

function isTextOrNull(value: unknown): value is string | null {
  return typeof value === "string" || value === null;
}

function isAmount(value: unknown): value is number {
  return typeof value === "number" && Number.isFinite(value);
}

const chargeKinds: ReadonlySet<unknown> = new Set<Charge["kind"]>([
  "overdue",
  "lost",
  "enrolment",
  "membership_renewal",
  "membership_upgrade",
  "processing",
  "rental",
  "other",
]);

const creditKinds: ReadonlySet<unknown> = new Set<Credit["kind"]>([
  "payment",
  "waiver",
  "other",
]);

function isLateBook(data: unknown): data is LateBook {
  return (
    isObject(data) &&
    typeof data.itemId === "string" &&
    isTextOrNull(data.bibliographicRecordId) &&
    isTextOrNull(data.title) &&
    isTextOrNull(data.barcode) &&
    typeof data.dueDate === "string" &&
    isAmount(data.daysLate) &&
    isAmount(data.estimatedFine)
  );
}

export function isPatronFines(data: unknown): data is PatronFines {
  return (
    isObject(data) &&
    isAmount(data.owed) &&
    isAmount(data.unappliedCredit) &&
    isAmount(data.lateBooksEstimate) &&
    isAmount(data.deferredOwed) &&
    Array.isArray(data.lateBooks) &&
    data.lateBooks.every(isLateBook)
  );
}

function isCharge(data: unknown): data is Charge {
  return (
    isObject(data) &&
    typeof data.id === "string" &&
    typeof data.date === "string" &&
    chargeKinds.has(data.kind) &&
    isTextOrNull(data.itemId) &&
    isTextOrNull(data.title) &&
    isTextOrNull(data.barcode) &&
    isAmount(data.amount) &&
    isAmount(data.owed) &&
    typeof data.deferred === "boolean"
  );
}

export function isChargePage(data: unknown): data is ChargePage {
  return (
    isObject(data) &&
    isAmount(data.total) &&
    Array.isArray(data.charges) &&
    data.charges.every(isCharge)
  );
}

function isCredit(data: unknown): data is Credit {
  return (
    isObject(data) &&
    typeof data.id === "string" &&
    typeof data.date === "string" &&
    creditKinds.has(data.kind) &&
    isAmount(data.amount)
  );
}

export function isCreditPage(data: unknown): data is CreditPage {
  return (
    isObject(data) &&
    isAmount(data.total) &&
    Array.isArray(data.credits) &&
    data.credits.every(isCredit)
  );
}
