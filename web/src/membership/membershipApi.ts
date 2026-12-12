import { api } from "@/api/api";
import { settle, type Outcome } from "@/api/settle";
import { loadPatronFines } from "@/fines/fineApi";
import { loadPatronLoans } from "@/loans/loanApi";
import { loadPatronReservations } from "@/reservations/reservationApi";
import {
  isRenewalOptions,
  isRenewalResult,
  isTerminationResult,
  isUpgradeOptions,
  isUpgradeResult,
  type MembershipChange,
  type RenewalOptions,
  type RenewalResult,
  type Termination,
  type TerminationResult,
  type UpgradeOptions,
  type UpgradeResult,
} from "./answers";
import type { TerminationFacts } from "./termination";

/** The four calls of brief 029, and the termination of brief 030, through the one API client (FE-005). */

export function loadUpgradeOptions(
  id: string,
  signal: AbortSignal,
): Promise<Outcome<UpgradeOptions>> {
  return settle(
    () =>
      api.GET("/api/v1/patrons/{id}/membership/upgrade-options", {
        params: { path: { id } },
        signal,
      }),
    isUpgradeOptions,
  );
}

export function loadRenewalOptions(
  id: string,
  signal: AbortSignal,
): Promise<Outcome<RenewalOptions>> {
  return settle(
    () =>
      api.GET("/api/v1/patrons/{id}/membership/renewal-options", {
        params: { path: { id } },
        signal,
      }),
    isRenewalOptions,
  );
}

/**
 * Sends the upgrade, with the amount and the expiration date that the dialog
 * showed (brief 029, rule 4). Like every write that handles money, it takes
 * no abort signal, so that a request that Koha may already be working on
 * always runs to its end and the dialog can tell staff where it stopped.
 */
export function upgradeMembership(
  id: string,
  change: MembershipChange,
): Promise<Outcome<UpgradeResult>> {
  return settle(
    () =>
      api.POST("/api/v1/patrons/{id}/membership/upgrade", {
        params: { path: { id } },
        body: change,
      }),
    isUpgradeResult,
  );
}

/** Sends the renewal, as `upgradeMembership` sends the upgrade. */
export function renewMembership(
  id: string,
  change: MembershipChange,
): Promise<Outcome<RenewalResult>> {
  return settle(
    () =>
      api.POST("/api/v1/patrons/{id}/membership/renewal", {
        params: { path: { id } },
        body: change,
      }),
    isRenewalResult,
  );
}

/**
 * Reads what the dialog "Terminate" shows (brief 030, part 2, step 8): the
 * amounts, the loans, and the reservations, which fail together.
 */
export async function loadTerminationFacts(
  id: string,
  signal: AbortSignal,
): Promise<Outcome<TerminationFacts>> {
  const [fines, loans, reservations] = await Promise.all([
    loadPatronFines(id, signal),
    loadPatronLoans(id, signal),
    loadPatronReservations(id, signal),
  ]);
  if (!fines.ok) {
    return fines;
  }
  if (!loans.ok) {
    return loans;
  }
  if (!reservations.ok) {
    return reservations;
  }
  return {
    ok: true,
    data: {
      fines: fines.data,
      loansOrReservations:
        loans.data.loans.length > 0 ||
        reservations.data.reservations.length > 0,
    },
  };
}

/**
 * Terminates the patron, with the amount owed that the dialog showed (brief
 * 030, rule 7). It takes no abort signal, as `upgradeMembership`.
 */
export function terminatePatron(
  id: string,
  termination: Termination,
): Promise<Outcome<TerminationResult>> {
  return settle(
    () =>
      api.POST("/api/v1/patrons/{id}/termination", {
        params: { path: { id } },
        body: termination,
      }),
    isTerminationResult,
  );
}
