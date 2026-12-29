import type { components } from "@/api/generated/schema";

/** The API's types for titles and copies (FE-005). */

export type MaterialType = components["schemas"]["MaterialType"];
export type Language = components["schemas"]["Language"];
export type NewTitle = components["schemas"]["NewTitle"];
export type TitleCreated = components["schemas"]["TitleCreated"];
export type TitleSearch = components["schemas"]["TitleSearch"];
export type TitleAdvancedSearch = components["schemas"]["TitleAdvancedSearch"];
export type TitleSearchResult = components["schemas"]["TitleSearchResult"];
export type TitleCountRequest = components["schemas"]["TitleCountRequest"];
export type TitleCount = components["schemas"]["TitleCount"];
export type TitleOfCopy = components["schemas"]["TitleOfCopy"];
export type TitleListEntry = components["schemas"]["TitleListEntry"];
export type NewCopy = components["schemas"]["NewCopy"];
export type Copy = components["schemas"]["Copy"];
export type AddedCopy = components["schemas"]["AddedCopy"];
export type TitleRecord = components["schemas"]["Title"];
export type Binding = NonNullable<NewTitle["binding"]>;
