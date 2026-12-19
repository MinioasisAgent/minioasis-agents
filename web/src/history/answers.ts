import type { components } from "@/api/generated/schema";

/** The API's types for the history (FE-005). */

export type HistorySearch = components["schemas"]["HistorySearch"];
export type HistoryPage = components["schemas"]["HistoryPage"];
export type HistoryEvent = components["schemas"]["HistoryEvent"];
export type HistoryPatron = components["schemas"]["HistoryPatron"];
export type HistoryKind = HistoryEvent["kind"];
export type HistoryChoice = HistorySearch["events"][number];
export type HistoryOrder = HistorySearch["order"];
