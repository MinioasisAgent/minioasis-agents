import { api } from "@/api/api";
import { settle, type Outcome } from "@/api/settle";
import type { PatronType } from "@/patrons/answers";
import type { PatronTypeLimits, NewPatronType } from "./patronTypes";

/** The three calls of brief 004, through the one API client (FE-005). */

export function loadPatronTypes(
  signal: AbortSignal,
): Promise<Outcome<PatronType[]>> {
  return settle(() => api.GET("/api/v1/patron-types", { signal }));
}

/**
 * Sends the add request. Like brief 003's add, it takes no abort signal, so
 * that a request that Koha may already be working on always runs to its end.
 */
export function addPatronType(
  patronType: NewPatronType,
): Promise<Outcome<PatronType>> {
  return settle(() => api.POST("/api/v1/patron-types", { body: patronType }));
}

/** Sends the change of the seven limits. The answer, a 204, has no body. */
export function setPatronTypeLimits(
  id: string,
  limits: PatronTypeLimits,
): Promise<Outcome<undefined>> {
  return settle(() =>
    api.PUT("/api/v1/patron-types/{id}/limits", {
      params: { path: { id } },
      body: limits,
    }),
  );
}
