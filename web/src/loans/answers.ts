import type { components } from "@/api/generated/schema";

/**
 * The API's types for loans (FE-005), and the checks that an answer has the
 * shape the patron's page relies on. A success of another shape counts as no
 * usable answer (brief 003, part 2, step 9). These checks hold no library
 * rule: they only keep the page from showing something it cannot read.
 */

export type Loan = components["schemas"]["Loan"];
export type PatronLoans = components["schemas"]["PatronLoans"];

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

function isTextOrNull(value: unknown): value is string | null {
  return typeof value === "string" || value === null;
}

export function isLoan(data: unknown): data is Loan {
  return (
    isObject(data) &&
    typeof data.itemId === "string" &&
    isTextOrNull(data.bibliographicRecordId) &&
    isTextOrNull(data.barcode) &&
    isTextOrNull(data.title) &&
    typeof data.checkoutDate === "string" &&
    typeof data.dueDate === "string" &&
    typeof data.overdue === "boolean" &&
    typeof data.renewals === "number" &&
    typeof data.lost === "boolean"
  );
}

export function isPatronLoans(data: unknown): data is PatronLoans {
  return (
    isObject(data) &&
    Array.isArray(data.loans) &&
    data.loans.every(isLoan) &&
    (typeof data.renewalsAllowed === "number" || data.renewalsAllowed === null)
  );
}
