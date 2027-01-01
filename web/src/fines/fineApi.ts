import { api } from "@/api/api";
import { settle, type Outcome } from "@/api/settle";
import { type ChargePage, type CreditPage, type PatronFines } from "./answers";
import type { ConfirmedAction } from "./fines";

/** The five calls of brief 022 and the two of brief 060, through the one API client (FE-005). */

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

/**
 * Collects or hands back the deposit difference; `difference` is the deposit
 * due minus the deposit held, as staff saw it on the button (brief 060, part
 * 3). It takes no abort signal, as `payFines`.
 */
export function settleDeposit(
  id: string,
  difference: number,
): Promise<Outcome<undefined>> {
  return settle(() =>
    api.POST("/api/v1/patrons/{id}/deposit/settlement", {
      params: { path: { id } },
      body: { difference },
    }),
  );
}

/** Finishes a deposit movement that stopped half-way (brief 060, rule 7). It takes no abort signal, as `payFines`. */
export function finishDeposit(id: string): Promise<Outcome<undefined>> {
  return settle(() =>
    api.POST("/api/v1/patrons/{id}/deposit/completion", {
      params: { path: { id } },
    }),
  );
}

/** Sends what staff confirmed in a dialog of the Fines tab, with the amount that the dialog showed. `reason` is the trimmed reason of a waiver; the other actions have none. */
export function sendConfirmedAction(
  id: string,
  action: ConfirmedAction,
  reason: string,
): Promise<Outcome<undefined>> {
  switch (action.kind) {
    case "payment":
      return payFines(id, action.amount);
    case "waiver":
      return waiveCharge(id, action.chargeId, reason);
    case "settlement":
      return settleDeposit(id, action.difference);
  }
}
