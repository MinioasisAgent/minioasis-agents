import type { components } from "@/api/generated/schema";

/** The API's types for reservations (FE-005). */

export type PatronReservation = components["schemas"]["PatronReservation"];
export type PatronReservations = components["schemas"]["PatronReservations"];
export type PlacedReservation = components["schemas"]["PlacedReservation"];
export type ReadyReservation = components["schemas"]["ReadyReservation"];
export type ReadyReservationPage =
  components["schemas"]["ReadyReservationPage"];
export type ReadyPatron = components["schemas"]["ReadyPatron"];
export type ReservationToFetch = components["schemas"]["ReservationToFetch"];
export type ReservationsToFetchPage =
  components["schemas"]["ReservationsToFetchPage"];
export type SetAsideCopy = components["schemas"]["SetAsideCopy"];
