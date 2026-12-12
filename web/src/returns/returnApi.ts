import { api } from "@/api/api";
import { settle, type Outcome } from "@/api/settle";
import {
  isBookReturn,
  isRecentReturnPage,
  type BookReturn,
  type RecentReturnPage,
} from "./answers";

/** The two calls of brief 008, through the one API client (FE-005). */

/** Reads one page of the recent returns, newest first (brief 016, part 2, step 10). */
export function loadRecentReturns(
  query: { page: number; pageSize: number },
  signal: AbortSignal,
): Promise<Outcome<RecentReturnPage>> {
  return settle(
    () => api.GET("/api/v1/returns", { params: { query }, signal }),
    isRecentReturnPage,
  );
}

/**
 * Sends the return request. It takes no abort signal on purpose: a request
 * that the browser abandons may still return the book in Koha, and the page
 * could not tell staff. So the request always runs to its end, even when
 * staff leave the page; Recent returns then shows the outcome (brief 008,
 * part 5).
 */
export function returnBook(barcode: string): Promise<Outcome<BookReturn>> {
  return settle(
    () => api.POST("/api/v1/returns", { body: { barcode } }),
    isBookReturn,
  );
}
