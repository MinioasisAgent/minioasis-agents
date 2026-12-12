import { api } from "@/api/api";
import { settle, type Outcome } from "@/api/settle";
import { isNoContent } from "@/patronTypes/patronTypeApi";
import {
  isCatalogueEntry,
  isCatalogueListPage,
  type CatalogueEntry,
  type CatalogueList,
  type CatalogueListPage,
  type CatalogueListSearch,
} from "./answers";

/** The calls of brief 026, part 3, through the one API client (FE-005). */

/** Reads one page of the entries whose name contains every word of the text, in alphabetical order. */
export function searchCatalogueList(
  list: CatalogueList,
  search: CatalogueListSearch,
  signal: AbortSignal,
): Promise<Outcome<CatalogueListPage>> {
  return settle(
    () =>
      list === "publishers"
        ? api.POST("/api/v1/publishers/search", { body: search, signal })
        : api.POST("/api/v1/sources/search", { body: search, signal }),
    isCatalogueListPage,
  );
}

/**
 * Adds an entry. Like every write, it takes no abort signal: a request that
 * the browser abandons may still add the entry in Koha, so it always runs to
 * its end.
 */
export function addCatalogueEntry(
  list: CatalogueList,
  name: string,
): Promise<Outcome<CatalogueEntry>> {
  const body = { name };
  return settle(
    () =>
      list === "publishers"
        ? api.POST("/api/v1/publishers", { body })
        : api.POST("/api/v1/sources", { body }),
    isCatalogueEntry,
  );
}

/** Removes the entry `id`. Like `addCatalogueEntry`, it takes no abort signal. */
export function deleteCatalogueEntry(
  list: CatalogueList,
  id: string,
): Promise<Outcome<undefined>> {
  const params = { path: { id } };
  return settle(
    () =>
      list === "publishers"
        ? api.DELETE("/api/v1/publishers/{id}", { params })
        : api.DELETE("/api/v1/sources/{id}", { params }),
    isNoContent,
  );
}
