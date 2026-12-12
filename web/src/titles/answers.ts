import type { components } from "@/api/generated/schema";

/**
 * The API's types for titles and copies (FE-005), and the checks that an
 * answer has the shape the pages rely on. A success of another shape counts
 * as no usable answer (brief 003, part 2, step 9). These checks hold no
 * library rule: they only keep a page from showing something it cannot read.
 */

export type MaterialType = components["schemas"]["MaterialType"];
export type Language = components["schemas"]["Language"];
export type NewTitle = components["schemas"]["NewTitle"];
export type TitleCreated = components["schemas"]["TitleCreated"];
export type TitleSearch = components["schemas"]["TitleSearch"];
export type TitleSearchResult = components["schemas"]["TitleSearchResult"];
export type TitleListEntry = components["schemas"]["TitleListEntry"];
export type TitleRecord = components["schemas"]["Title"];
export type NewCopy = components["schemas"]["NewCopy"];
export type Copy = components["schemas"]["Copy"];
export type Binding = NonNullable<NewTitle["binding"]>;

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

function isTextOrNull(value: unknown): value is string | null {
  return typeof value === "string" || value === null;
}

function isId(value: unknown): value is string {
  return typeof value === "string" && value !== "";
}

/** An entry of the material types or the languages: a code and a description. */
function isCodeAndName(value: unknown): value is { id: string; name: string } {
  return (
    isObject(value) &&
    typeof value.id === "string" &&
    typeof value.name === "string"
  );
}

export function isMaterialTypeList(data: unknown): data is MaterialType[] {
  return Array.isArray(data) && data.every(isCodeAndName);
}

export function isLanguageList(data: unknown): data is Language[] {
  return Array.isArray(data) && data.every(isCodeAndName);
}

export function isTitleCreated(data: unknown): data is TitleCreated {
  return isObject(data) && isId(data.id);
}

function isTitleListEntry(data: unknown): data is TitleListEntry {
  return (
    isObject(data) &&
    isId(data.id) &&
    isTextOrNull(data.title) &&
    isTextOrNull(data.author) &&
    isTextOrNull(data.isbn) &&
    isTextOrNull(data.materialTypeName) &&
    Number.isInteger(data.copyCount) &&
    isTextOrNull(data.dateAdded)
  );
}

export function isTitleSearchResult(data: unknown): data is TitleSearchResult {
  return (
    isObject(data) &&
    typeof data.hasMore === "boolean" &&
    Array.isArray(data.titles) &&
    data.titles.every(isTitleListEntry)
  );
}

export function isCopy(data: unknown): data is Copy {
  return (
    isObject(data) &&
    isId(data.id) &&
    isTextOrNull(data.barcode) &&
    isTextOrNull(data.shelfMark) &&
    isTextOrNull(data.source)
  );
}

export function isTitleRecord(data: unknown): data is TitleRecord {
  return (
    isObject(data) &&
    isId(data.id) &&
    isTextOrNull(data.title) &&
    (data.materialType === null || isCodeAndName(data.materialType)) &&
    isTextOrNull(data.isbn) &&
    isTextOrNull(data.classMark) &&
    isTextOrNull(data.author) &&
    isTextOrNull(data.publisher) &&
    isTextOrNull(data.subject) &&
    (data.language === null || isCodeAndName(data.language)) &&
    isTextOrNull(data.binding) &&
    Array.isArray(data.copies) &&
    data.copies.every(isCopy)
  );
}
