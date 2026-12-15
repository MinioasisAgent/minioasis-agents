import { api } from "@/api/api";
import { settle, type Outcome } from "@/api/settle";
import { isNoContent } from "@/patronTypes/patronTypeApi";
import {
  isChargePage,
  isCreditPage,
  isPatronFines,
  type Charge,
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

/** The largest page of listPatronCharges. */
const largestChargePage = 100;

/**
 * Every owed charge of the patron, for the Check out notice (brief 037, part
 * 2, step 3). The backend lists the owed charges first, so the pages are read
 * at the largest size until one ends with a settled charge or no page is
 * left: one request for any patron with fewer than 100 owed charges.
 */
export async function loadOwedCharges(
  id: string,
  signal: AbortSignal,
): Promise<Outcome<Charge[]>> {
  const owed: Charge[] = [];
  for (let page = 1; ; page += 1) {
    const outcome = await loadCharges(id, page, largestChargePage, signal);
    if (!outcome.ok) {
      return outcome;
    }
    const { total, charges } = outcome.data;
    owed.push(...charges.filter((charge) => charge.owed > 0));
    const last = charges.at(-1);
    if (
      last === undefined ||
      last.owed === 0 ||
      page * largestChargePage >= total
    ) {
      return { ok: true, data: owed };
    }
  }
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
 * Records a payment of every charge that can be paid now; `amount` is the
 * amount that staff saw on "Pay", PatronFines.payable (brief 037, rule 5). Like every write, it takes no abort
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
