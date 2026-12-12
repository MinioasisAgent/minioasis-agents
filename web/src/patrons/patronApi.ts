import { api } from "@/api/api";
import { settle, type Outcome } from "@/api/settle";
import { isNoContent } from "@/patronTypes/patronTypeApi";
import {
  isAddedPatron,
  isPatronRecord,
  isPatronSearchResult,
  isPatronTypeList,
  type AddedPatron,
  type PatronRecord,
  type PatronSearch,
  type PatronSearchResult,
  type PatronType,
  type NewPatron,
  type PatronUpdate,
} from "./answers";

/** The calls of brief 003, the search of briefs 006 and 016, and the edit of brief 009, through the one API client (FE-005). */

/** The patron types, which Add patron, the patron's page, and the advanced search of the patrons list offer or name. */
export function loadPatronTypeList(
  signal: AbortSignal,
): Promise<Outcome<PatronType[]>> {
  return settle(
    () => api.GET("/api/v1/patron-types", { signal }),
    isPatronTypeList,
  );
}

export function loadPatron(
  id: string,
  signal: AbortSignal,
): Promise<Outcome<PatronRecord>> {
  return settle(
    () => api.GET("/api/v1/patrons/{id}", { params: { path: { id } }, signal }),
    isPatronRecord,
  );
}

/**
 * Sends the add request. It takes no abort signal on purpose: a request that
 * the browser abandons after Koha created the patron stops the backend's work,
 * and the payment of the enrolment fee is then not recorded (brief 003,
 * part 8). So the request always runs to its end, even when staff leave the
 * page.
 */
export function addPatron(patron: NewPatron): Promise<Outcome<AddedPatron>> {
  return settle(
    () => api.POST("/api/v1/patrons", { body: patron }),
    isAddedPatron,
  );
}

/**
 * Sends the edit of a patron (brief 009), without the patron type and the
 * dates, which the edit cannot change (brief 028). The answer, a 204, has no body. Like
 * the add, it takes no abort signal, so that a request that Koha may already
 * be working on always runs to its end.
 */
export function updatePatron(
  id: string,
  patron: PatronUpdate,
): Promise<Outcome<undefined>> {
  return settle(
    () =>
      api.PUT("/api/v1/patrons/{id}", {
        params: { path: { id } },
        body: patron,
      }),
    isNoContent,
  );
}

/**
 * Reads one page of the patrons whose card number, name, IC, or mobile
 * matches the text; an empty text lists every patron (brief 016). The text
 * goes in the body, never in the address (brief 006, part 4).
 */
export function searchPatrons(
  search: PatronSearch,
  signal: AbortSignal,
): Promise<Outcome<PatronSearchResult>> {
  return settle(
    () => api.POST("/api/v1/patrons/search", { body: search, signal }),
    isPatronSearchResult,
  );
}
