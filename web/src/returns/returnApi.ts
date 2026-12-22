import { api } from "@/api/api";
import { settle, type Outcome } from "@/api/settle";
import type { BookReturn, RecentReturnPage } from "./answers";

/** The two calls of brief 008, through the one API client (FE-005). */

/** Reads one page of the recent returns, newest first (brief 016, part 2, step 10). */
export function loadRecentReturns(
  query: { page: number; pageSize: number },
  signal: AbortSignal,
): Promise<Outcome<RecentReturnPage>> {
  return settle(() =>
    api.GET("/api/v1/returns", { params: { query }, signal }),
  );
}

/**
 * Sends the return request. It takes no abort signal on purpose: a request
 * that the browser abandons may still return the book in Koha, and the page
 * could not tell staff. So the request always runs to its end, even when
 * staff leave the page; Recent check-ins then shows the outcome (brief 008,
 * part 5). `damaged` is the state of the box Damaged (brief 044, part 2,
 * step 2).
 */
export function returnBook(
  barcode: string,
  damaged: boolean,
): Promise<Outcome<BookReturn>> {
  return settle(() =>
    api.POST("/api/v1/returns", { body: { barcode, damaged } }),
  );
}
