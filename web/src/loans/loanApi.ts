import { api } from "@/api/api";
import { settle, type Outcome } from "@/api/settle";
import { isLoan, isPatronLoans, type Loan, type PatronLoans } from "./answers";

/** The calls of briefs 007 and 021, through the one API client (FE-005). */

export function loadPatronLoans(
  id: string,
  signal: AbortSignal,
): Promise<Outcome<PatronLoans>> {
  return settle(
    () =>
      api.GET("/api/v1/patrons/{id}/loans", {
        params: { path: { id } },
        signal,
      }),
    isPatronLoans,
  );
}

/**
 * Sends the loan request. It takes no abort signal on purpose: a request that
 * the browser abandons may still check out the book in Koha, and the page could not
 * tell staff. So the request always runs to its end, even when staff leave
 * the page; scanning the book again then shows the outcome (brief 007, part 5).
 */
export function checkOutBook(
  id: string,
  barcode: string,
): Promise<Outcome<Loan>> {
  return settle(
    () =>
      api.POST("/api/v1/patrons/{id}/loans", {
        params: { path: { id } },
        body: { barcode },
      }),
    isLoan,
  );
}

/**
 * Renews the loan of one item (brief 021, part 2, steps 2 and 3). Like the
 * loan request, it takes no abort signal: a renewal that the browser abandons
 * may still be made in Koha, so the request always runs to its end.
 */
export function renewLoan(id: string, itemId: string): Promise<Outcome<Loan>> {
  return settle(
    () =>
      api.POST("/api/v1/patrons/{id}/loans/{itemId}/renewal", {
        params: { path: { id, itemId } },
      }),
    isLoan,
  );
}

/** Renews the loan of the book with this barcode (brief 021, part 2, step 4), without an abort signal for the same reason. */
export function renewLoanByBarcode(
  id: string,
  barcode: string,
): Promise<Outcome<Loan>> {
  return settle(
    () =>
      api.POST("/api/v1/patrons/{id}/renewals", {
        params: { path: { id } },
        body: { barcode },
      }),
    isLoan,
  );
}
