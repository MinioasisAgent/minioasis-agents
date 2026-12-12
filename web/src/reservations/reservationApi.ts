import { api } from "@/api/api";
import { settle, type Outcome } from "@/api/settle";
import { isNoContent } from "@/patronTypes/patronTypeApi";
import {
  isPatronReservation,
  isPatronReservations,
  isReadyReservationPage,
  type PatronReservation,
  type PatronReservations,
  type ReadyReservationPage,
} from "./answers";

/** The four calls of brief 023, through the one API client (FE-005). */

/** Reads the patron's current reservations, oldest first (step 1). */
export function loadPatronReservations(
  id: string,
  signal: AbortSignal,
): Promise<Outcome<PatronReservations>> {
  return settle(
    () =>
      api.GET("/api/v1/patrons/{id}/reservations", {
        params: { path: { id } },
        signal,
      }),
    isPatronReservations,
  );
}

/**
 * Reserves the title `titleId` for the patron `id` (step 3). Like every
 * write, it takes no abort signal: a request that the browser abandons may
 * still place the reservation in Koha, so it always runs to its end.
 */
export function placeReservation(
  id: string,
  titleId: string,
): Promise<Outcome<PatronReservation>> {
  return settle(
    () =>
      api.POST("/api/v1/patrons/{id}/reservations", {
        params: { path: { id } },
        body: { titleId },
      }),
    isPatronReservation,
  );
}

/** Cancels the reservation `reservationId` of the patron `id` (step 4). Like `placeReservation`, it takes no abort signal. */
export function cancelReservation(
  id: string,
  reservationId: string,
): Promise<Outcome<undefined>> {
  return settle(
    () =>
      api.DELETE("/api/v1/patrons/{id}/reservations/{reservationId}", {
        params: { path: { id, reservationId } },
      }),
    isNoContent,
  );
}

/** Reads one page of the books that are ready for pickup, earliest last day first (step 7). */
export function loadReadyReservations(
  query: { page: number; pageSize: number },
  signal: AbortSignal,
): Promise<Outcome<ReadyReservationPage>> {
  return settle(
    () => api.GET("/api/v1/reservations/ready", { params: { query }, signal }),
    isReadyReservationPage,
  );
}
