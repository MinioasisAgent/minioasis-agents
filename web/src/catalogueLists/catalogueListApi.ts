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

/** The calls of brief 026, brief 032, and brief 033, each in part 3, through the one API client (FE-005). */

/** Reads one page of the entries whose name contains every word of the text, in alphabetical order. */
export function searchCatalogueList(
  list: CatalogueList,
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
  list: CatalogueList,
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

/**
 * Renames the entry `id` (brief 033). Like `addCatalogueEntry`, it takes no
 * abort signal.
 */
export function renameCatalogueEntry(
  list: CatalogueList,
  id: string,
  name: string,
): Promise<Outcome<CatalogueEntry>> {
  const options = { params: { path: { id } }, body: { name } };
  return settle(() => {
    switch (list) {
      case "publishers":
        return api.PUT("/api/v1/publishers/{id}", options);
      case "sources":
        return api.PUT("/api/v1/sources/{id}", options);
      case "series":
        return api.PUT("/api/v1/series/{id}", options);
      case "tags":
        return api.PUT("/api/v1/tags/{id}", options);
    }
  }, isCatalogueEntry);
}

/** Removes the entry `id`. Like `addCatalogueEntry`, it takes no abort signal. */
export function deleteCatalogueEntry(
  list: CatalogueList,
  id: string,
): Promise<Outcome<undefined>> {
  const options = { params: { path: { id } } };
  return settle(() => {
    switch (list) {
      case "publishers":
        return api.DELETE("/api/v1/publishers/{id}", options);
      case "sources":
        return api.DELETE("/api/v1/sources/{id}", options);
      case "series":
        return api.DELETE("/api/v1/series/{id}", options);
      case "tags":
        return api.DELETE("/api/v1/tags/{id}", options);
    }
  }, isNoContent);
}
