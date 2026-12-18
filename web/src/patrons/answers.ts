import type { components } from "@/api/generated/schema";

/** The API's types for patrons (FE-005). */

export type PatronType = components["schemas"]["PatronType"];
export type PatronAdvancedSearch =
  components["schemas"]["PatronAdvancedSearch"];
export type NewPatron = components["schemas"]["NewPatron"];
export type PatronUpdate = components["schemas"]["PatronUpdate"];
export type AddedPatron = components["schemas"]["Patron"];
export type PatronRecord = components["schemas"]["PatronRecord"];
export type EnrolmentFeePayment = AddedPatron["enrolmentFeePayment"];
export type PatronSearch = components["schemas"]["PatronSearch"];
export type PatronSearchResult = components["schemas"]["PatronSearchResult"];
export type PatronSummary = components["schemas"]["PatronSummary"];
export type PatronStatus = components["schemas"]["PatronStatus"];
export type PatronState = PatronStatus["state"];
