import type { components } from "@/api/generated/schema";

/**
 * The API's types for the publisher, source, series, and tag lists (FE-005,
 * brief 026, part 3, and brief 032, part 3), and the checks that an answer
 * has the shape the pages rely on. A success of another shape counts as no
 * usable answer (brief 003, part 2, step 9).
 */

export type CatalogueListSearch = components["schemas"]["CatalogueListSearch"];
export type CatalogueListPage = components["schemas"]["CatalogueListPage"];
export type CatalogueEntry = components["schemas"]["CatalogueEntry"];
export type NewCatalogueEntry = components["schemas"]["NewCatalogueEntry"];
/** The value that a title or a copy holds in the place of a list (brief 032, part 3, rule 5). */
export type ListValue = components["schemas"]["ListValue"];

/** The two lists of the page "Catalogue lists" (brief 026, part 1). */
export type CatalogueList = "publishers" | "sources";

/** The lists that a box chooses from: those of the page, and the series and tag lists (brief 032, part 2, steps 4 and 5). */
export type BoxList = CatalogueList | "series" | "tags";

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

export function isCatalogueEntry(data: unknown): data is CatalogueEntry {
  return (
    isObject(data) &&
    typeof data.id === "string" &&
    data.id !== "" &&
    typeof data.name === "string"
  );
}

export function isCatalogueListPage(data: unknown): data is CatalogueListPage {
  return (
    isObject(data) &&
    Number.isInteger(data.total) &&
    (data.total as number) >= 0 &&
    Array.isArray(data.entries) &&
    data.entries.every(isCatalogueEntry)
  );
}

export function isListValue(data: unknown): data is ListValue {
  return (
    isObject(data) &&
    typeof data.id === "string" &&
    typeof data.name === "string" &&
    typeof data.inList === "boolean"
  );
}
