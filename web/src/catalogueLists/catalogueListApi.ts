import { api } from "@/api/api";
import { settle, type Outcome } from "@/api/settle";
import { isNoContent } from "@/patronTypes/patronTypeApi";
import {
  isCatalogueEntry,
  isCatalogueListPage,
  type BoxList,
  type CatalogueEntry,
  type CatalogueList,
  type CatalogueListPage,
  type CatalogueListSearch,
} from "./answers";

/** The calls of brief 026, part 3, and brief 032, part 3, through the one API client (FE-005). */

/** Reads one page of the entries whose name contains every word of the text, in alphabetical order. */
export function searchCatalogueList(
  list: BoxList,
  search: CatalogueListSearch,
  signal: AbortSignal,
): Promise<Outcome<CatalogueListPage>> {
  const options = { body: search, signal };
  return settle(() => {
    switch (list) {
      case "publishers":
        return api.POST("/api/v1/publishers/search", options);
      case "sources":
        return api.POST("/api/v1/sources/search", options);
      case "series":
        return api.POST("/api/v1/series/search", options);
      case "tags":
        return api.POST("/api/v1/tags/search", options);
    }
  }, isCatalogueListPage);
}

/**
 * Adds an entry. Like every write, it takes no abort signal: a request that
 * the browser abandons may still add the entry in Koha, so it always runs to
 * its end.
 */
export function addCatalogueEntry(
  list: BoxList,
  name: string,
): Promise<Outcome<CatalogueEntry>> {
  const options = { body: { name } };
  return settle(() => {
    switch (list) {
      case "publishers":
        return api.POST("/api/v1/publishers", options);
      case "sources":
        return api.POST("/api/v1/sources", options);
      case "series":
        return api.POST("/api/v1/series", options);
      case "tags":
        return api.POST("/api/v1/tags", options);
    }
  }, isCatalogueEntry);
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
