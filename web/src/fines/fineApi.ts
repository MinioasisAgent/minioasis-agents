import { api } from "@/api/api";
import { settle, type Outcome } from "@/api/settle";
import { isNoContent } from "@/patronTypes/patronTypeApi";
import {
  isChargePage,
  isCreditPage,
  isPatronFines,
  type ChargePage,
  type CreditPage,
  type PatronFines,
} from "./answers";

/** The five calls of brief 022, and the two of brief 030, through the one API client (FE-005). */

export function loadPatronFines(
  id: string,
  signal: AbortSignal,
): Promise<Outcome<PatronFines>> {
  return settle(
    () =>
      api.GET("/api/v1/patrons/{id}/fines", {
        params: { path: { id } },
        signal,
      }),
    isPatronFines,
  );
}

export function loadCharges(
  id: string,
  page: number,
  pageSize: number,
  signal: AbortSignal,
): Promise<Outcome<ChargePage>> {
  return settle(
    () =>
      api.GET("/api/v1/patrons/{id}/fines/charges", {
        params: { path: { id }, query: { page, pageSize } },
        signal,
      }),
    isChargePage,
  );
}

export function loadCredits(
  id: string,
  page: number,
  pageSize: number,
  signal: AbortSignal,
): Promise<Outcome<CreditPage>> {
  return settle(
    () =>
      api.GET("/api/v1/patrons/{id}/fines/credits", {
        params: { path: { id }, query: { page, pageSize } },
        signal,
      }),
    isCreditPage,
  );
}

/**
 * Records a payment of the whole amount owed; `amount` is the amount that
 * staff saw on "Pay" (brief 022, rule 4). Like every write, it takes no abort
 * signal, so that a request that Koha may already be working on always runs
 * to its end and the page can tell staff its outcome.
 */
export function payFines(
  id: string,
  amount: number,
): Promise<Outcome<undefined>> {
  return settle(
    () =>
      api.POST("/api/v1/patrons/{id}/fines/payment", {
        params: { path: { id } },
        body: { amount },
      }),
    isNoContent,
  );
}

/** Waives one whole charge (brief 022, rule 5). It takes no abort signal, as `payFines`. */
export function waiveCharge(
  id: string,
  chargeId: string,
): Promise<Outcome<undefined>> {
  return settle(
    () =>
      api.POST("/api/v1/patrons/{id}/fines/charges/{chargeId}/waiver", {
        params: { path: { id, chargeId } },
      }),
    isNoContent,
  );
}

/**
 * Defers one charge, or undoes its deferral when `deferred` is false (brief
 * 030, rule 5). It takes no abort signal, as `payFines`.
 */
export function setChargeDeferral(
  id: string,
  chargeId: string,
  deferred: boolean,
): Promise<Outcome<undefined>> {
  const params = { path: { id, chargeId } };
  return settle(
    () =>
      deferred
        ? api.POST("/api/v1/patrons/{id}/fines/charges/{chargeId}/deferral", {
            params,
          })
        : api.DELETE("/api/v1/patrons/{id}/fines/charges/{chargeId}/deferral", {
            params,
          }),
    isNoContent,
  );
}
