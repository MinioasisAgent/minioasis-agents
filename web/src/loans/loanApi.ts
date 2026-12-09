import { api } from "@/api/api";
import { settle, type Outcome } from "@/api/settle";
import { isLoan, isMemberLoans, type Loan, type MemberLoans } from "./answers";

/** The two calls of brief 007, through the one API client (FE-005). */

export function loadMemberLoans(
  id: string,
  signal: AbortSignal,
): Promise<Outcome<MemberLoans>> {
  return settle(
    () =>
      api.GET("/api/v1/members/{id}/loans", {
        params: { path: { id } },
        signal,
      }),
    isMemberLoans,
  );
}

/**
 * Sends the loan request. It takes no abort signal on purpose: a request that
 * the browser abandons may still lend the book in Koha, and the page could not
 * tell staff. So the request always runs to its end, even when staff leave
 * the page; scanning the book again then shows the outcome (brief 007, part 5).
 */
export function lendBook(id: string, barcode: string): Promise<Outcome<Loan>> {
  return settle(
    () =>
      api.POST("/api/v1/members/{id}/loans", {
        params: { path: { id } },
        body: { barcode },
      }),
    isLoan,
  );
}
