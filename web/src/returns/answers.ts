import type { components } from "@/api/generated/schema";

/**
 * The API's types for returns (FE-005), and the checks that an answer has the
 * shape the return page relies on. A success of another shape counts as no
 * usable answer (brief 003, part 2, step 9). These checks hold no library
 * rule: they only keep the page from showing something it cannot read.
 */

export type BookReturn = components["schemas"]["BookReturn"];
export type RecentReturn = components["schemas"]["RecentReturn"];
export type RecentReturnPage = components["schemas"]["RecentReturnPage"];
export type ReturnPerson = components["schemas"]["ReturnPerson"];
export type Reservation = components["schemas"]["Reservation"];

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

function isTextOrNull(value: unknown): value is string | null {
  return typeof value === "string" || value === null;
}

function isPersonOrNull(value: unknown): value is ReturnPerson | null {
  return (
    value === null ||
    (isObject(value) &&
      typeof value.id === "string" &&
      isTextOrNull(value.cardNumber) &&
      typeof value.name === "string")
  );
}

function isReservationOrNull(value: unknown): value is Reservation | null {
  return (
    value === null ||
    (isObject(value) &&
      typeof value.setAside === "boolean" &&
      isTextOrNull(value.errorCode) &&
      isTextOrNull(value.traceId) &&
      isPersonOrNull(value.reader))
  );
}

export function isRecentReturn(data: unknown): data is RecentReturn {
  return (
    isObject(data) &&
    isTextOrNull(data.bibliographicRecordId) &&
    isTextOrNull(data.barcode) &&
    isTextOrNull(data.title) &&
    typeof data.returnedAt === "string" &&
    typeof data.dueDate === "string" &&
    isPersonOrNull(data.patron)
  );
}

export function isRecentReturnPage(data: unknown): data is RecentReturnPage {
  return (
    isObject(data) &&
    typeof data.total === "number" &&
    Number.isInteger(data.total) &&
    Array.isArray(data.returns) &&
    data.returns.every(isRecentReturn)
  );
}

export function isBookReturn(data: unknown): data is BookReturn {
  return (
    isObject(data) &&
    typeof data.bibliographicRecordId === "string" &&
    typeof data.barcode === "string" &&
    isTextOrNull(data.title) &&
    typeof data.returnedAt === "string" &&
    typeof data.dueDate === "string" &&
    isPersonOrNull(data.patron) &&
    isReservationOrNull(data.reservation)
  );
}
