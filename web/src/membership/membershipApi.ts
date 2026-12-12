import { api } from "@/api/api";
import { settle, type Outcome } from "@/api/settle";
import {
  isRenewalOptions,
  isRenewalResult,
  isUpgradeOptions,
  isUpgradeResult,
  type MembershipChange,
  type RenewalOptions,
  type RenewalResult,
  type UpgradeOptions,
  type UpgradeResult,
} from "./answers";

/** The four calls of brief 029, through the one API client (FE-005). */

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
