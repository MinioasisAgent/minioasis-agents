import { api } from "@/api/api";
import { settle, type Outcome } from "@/api/settle";
import { type ChargePage, type CreditPage, type PatronFines } from "./answers";

/** The five calls of brief 022, through the one API client (FE-005). */

export function loadPatronFines(
  id: string,
  signal: AbortSignal,
): Promise<Outcome<PatronFines>> {
  return settle(() =>
    api.GET("/api/v1/patrons/{id}/fines", {
      params: { path: { id } },
      signal,
    }),
  );
}

export function loadCharges(
  id: string,
  page: number,
  pageSize: number,
  signal: AbortSignal,
): Promise<Outcome<ChargePage>> {
  return settle(() =>
    api.GET("/api/v1/patrons/{id}/fines/charges", {
      params: { path: { id }, query: { page, pageSize } },
      signal,
    }),
  );
}

export function loadCredits(
  id: string,
  page: number,
  pageSize: number,
  signal: AbortSignal,
): Promise<Outcome<CreditPage>> {
  return settle(() =>
    api.GET("/api/v1/patrons/{id}/fines/credits", {
      params: { path: { id }, query: { page, pageSize } },
      signal,
    }),
  );
}

/**
 * Records a payment of every charge that can be paid now; `amount` is the
 * amount that staff saw on "Pay", PatronFines.payable (brief 037, rule 5). Like every write, it takes no abort
 * signal, so that a request that Koha may already be working on always runs
 * to its end and the page can tell staff its outcome.
 */
export function payFines(
  id: string,
  amount: number,
): Promise<Outcome<undefined>> {
  return settle(() =>
    api.POST("/api/v1/patrons/{id}/fines/payment", {
      params: { path: { id } },
      body: { amount },
    }),
  );
}

/**
 * Waives one whole charge for the trimmed reason that staff typed (brief 022,
 * rule 5). It takes no abort signal, as `payFines`.
 */
export function waiveCharge(
  id: string,
  chargeId: string,
  reason: string,
): Promise<Outcome<undefined>> {
  return settle(() =>
    api.POST("/api/v1/patrons/{id}/fines/charges/{chargeId}/waiver", {
      params: { path: { id, chargeId } },
      body: { reason },
    }),
  );
}
