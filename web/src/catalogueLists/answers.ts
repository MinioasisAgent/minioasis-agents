import type { components } from "@/api/generated/schema";

/**
 * The API's types for the publisher, source, series, and tag lists (FE-005,
 * brief 026, part 3, and brief 032, part 3).
 */

export type CatalogueListSearch = components["schemas"]["CatalogueListSearch"];
export type CatalogueListPage = components["schemas"]["CatalogueListPage"];
export type CatalogueEntry = components["schemas"]["CatalogueEntry"];
export type NewCatalogueEntry = components["schemas"]["NewCatalogueEntry"];
/** The value that a title or a copy holds in the place of a list (brief 032, part 3, rule 5). */
export type ListValue = components["schemas"]["ListValue"];

/**
 * The four lists of the page "Catalogue lists" (brief 033, part 2, step 1),
 * which are also the lists that a box chooses from (brief 032, part 2, steps
 * 4 and 5).
 */
export type CatalogueList = "publishers" | "sources" | "series" | "tags";
