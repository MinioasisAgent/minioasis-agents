import { api } from "@/api/api";
import { settle, type Outcome } from "@/api/settle";
import { isHistoryPage, type HistoryPage, type HistorySearch } from "./answers";

/** Reads one page of the history, newest first (brief 034, part 3), through the one API client (FE-005). */
export function searchHistory(
  search: HistorySearch,
  signal: AbortSignal,
): Promise<Outcome<HistoryPage>> {
  return settle(
    () => api.POST("/api/v1/history/search", { body: search, signal }),
    isHistoryPage,
  );
}
