import type { components } from "@/api/generated/schema";

/**
 * The API's types for the history (FE-005), and the check that an answer has
 * the shape the page relies on. A success of another shape counts as no
 * usable answer (brief 003, part 2, step 9). The check holds no library rule:
 * it only keeps the page from showing something it cannot read.
 */

export type HistorySearch = components["schemas"]["HistorySearch"];
export type HistoryPage = components["schemas"]["HistoryPage"];
export type HistoryEvent = components["schemas"]["HistoryEvent"];
export type HistoryPatron = components["schemas"]["HistoryPatron"];
export type HistoryKind = HistoryEvent["kind"];
export type HistoryChoice = HistorySearch["events"][number];
export type HistoryOrder = HistorySearch["order"];

const kinds: ReadonlySet<unknown> = new Set<HistoryKind>([
  "checkedOut",
  "returned",
  "renewed",
  "titleAdded",
  "copyAdded",
  "markedLost",
  "markedFound",
  "copyRemoved",
  "titleRemoved",
]);

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

function isTextOrNull(value: unknown): value is string | null {
  return typeof value === "string" || value === null;
}

function isPatronOrNull(value: unknown): value is HistoryPatron | null {
  return (
    value === null ||
    (isObject(value) &&
      typeof value.id === "string" &&
      value.id !== "" &&
      isTextOrNull(value.cardNumber) &&
      isTextOrNull(value.name))
  );
}

function isHistoryEvent(data: unknown): data is HistoryEvent {
  return (
    isObject(data) &&
    typeof data.at === "string" &&
    kinds.has(data.kind) &&
    isTextOrNull(data.titleId) &&
    isTextOrNull(data.title) &&
    isTextOrNull(data.barcode) &&
    isPatronOrNull(data.patron)
  );
}

export function isHistoryPage(data: unknown): data is HistoryPage {
  return (
    isObject(data) &&
    Number.isInteger(data.total) &&
    Array.isArray(data.events) &&
    data.events.every(isHistoryEvent)
  );
}
