import type { components } from "@/api/generated/schema";

/**
 * The API's types for reservations (FE-005), and the checks that an answer
 * has the shape the pages rely on. A success of another shape counts as no
 * usable answer (brief 003, part 2, step 9). These checks hold no library
 * rule: they only keep a page from showing something it cannot read.
 */

export type PatronReservation = components["schemas"]["PatronReservation"];
export type PatronReservations = components["schemas"]["PatronReservations"];
export type ReadyReservation = components["schemas"]["ReadyReservation"];
export type ReadyReservationPage =
  components["schemas"]["ReadyReservationPage"];
export type ReadyPatron = components["schemas"]["ReadyPatron"];

const states: readonly unknown[] = [
  "queued",
  "readyForPickup",
  "settingAside",
] satisfies PatronReservation["state"][];

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

function isTextOrNull(value: unknown): value is string | null {
  return typeof value === "string" || value === null;
}

function isWholeOrNull(value: unknown): value is number | null {
  return value === null || Number.isInteger(value);
}

export function isPatronReservation(data: unknown): data is PatronReservation {
  return (
    isObject(data) &&
    typeof data.id === "string" &&
    isTextOrNull(data.titleId) &&
    isTextOrNull(data.title) &&
    typeof data.reservedOn === "string" &&
    states.includes(data.state) &&
    isWholeOrNull(data.queuePosition) &&
    isTextOrNull(data.barcode) &&
    isTextOrNull(data.lastDay)
  );
}

export function isPatronReservations(
  data: unknown,
): data is PatronReservations {
  return (
    isObject(data) &&
    Array.isArray(data.reservations) &&
    data.reservations.every(isPatronReservation)
  );
}

function isReadyPatronOrNull(value: unknown): value is ReadyPatron | null {
  return (
    value === null ||
    (isObject(value) &&
      typeof value.id === "string" &&
      isTextOrNull(value.cardNumber) &&
      typeof value.name === "string" &&
      isTextOrNull(value.mobile))
  );
}

function isReadyReservation(data: unknown): data is ReadyReservation {
  return (
    isObject(data) &&
    typeof data.id === "string" &&
    isTextOrNull(data.titleId) &&
    isTextOrNull(data.title) &&
    isTextOrNull(data.barcode) &&
    isReadyPatronOrNull(data.patron) &&
    isTextOrNull(data.readySince) &&
    isTextOrNull(data.lastDay)
  );
}

export function isReadyReservationPage(
  data: unknown,
): data is ReadyReservationPage {
  return (
    isObject(data) &&
    Number.isInteger(data.total) &&
    Array.isArray(data.reservations) &&
    data.reservations.every(isReadyReservation)
  );
}
