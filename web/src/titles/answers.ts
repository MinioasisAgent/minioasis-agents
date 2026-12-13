import type { components } from "@/api/generated/schema";
import { isListValue } from "@/catalogueLists/answers";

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
export type TitleAdvancedSearch = components["schemas"]["TitleAdvancedSearch"];
export type TitleSearchResult = components["schemas"]["TitleSearchResult"];
export type TitleListEntry = components["schemas"]["TitleListEntry"];
export type NewCopy = components["schemas"]["NewCopy"];
export type Copy = components["schemas"]["Copy"];
export type AddedCopy = components["schemas"]["AddedCopy"];
export type TitleRecord = components["schemas"]["Title"];
export type Binding = NonNullable<NewTitle["binding"]>;

function isObject(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

function isTextOrNull(value: unknown): value is string | null {
  return typeof value === "string" || value === null;
}

function isCount(value: unknown): value is number {
  return Number.isInteger(value);
}

function isListValueOrNull(value: unknown): boolean {
  return value === null || isListValue(value);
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
    isCount(data.copyCount) &&
    isTextOrNull(data.lastModified) &&
    isCount(data.checkoutCount) &&
    isTextOrNull(data.lastCheckout)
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

/** The answer to addCopy: the copy without its status and checkouts, with its price (brief 031). */
export function isAddedCopy(data: unknown): data is AddedCopy {
  return (
    isObject(data) &&
    isId(data.id) &&
    isTextOrNull(data.barcode) &&
    isTextOrNull(data.shelfMark) &&
    isListValueOrNull(data.source) &&
    (typeof data.price === "number" || data.price === null)
  );
}

/** A copy as getTitle lists it, with its status and checkouts (brief 027) and its timestamps (brief 034). */
function isCopy(data: unknown): data is Copy {
  return (
    isObject(data) &&
    Array.isArray(data.status) &&
    data.status.every((code) => typeof code === "string") &&
    isCount(data.checkoutCount) &&
    isTextOrNull(data.lastCheckout) &&
    isTextOrNull(data.dateAdded) &&
    isTextOrNull(data.lastModified) &&
    isAddedCopy(data)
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
    isListValueOrNull(data.publisher) &&
    isListValueOrNull(data.series) &&
    isTextOrNull(data.subject) &&
    Array.isArray(data.languages) &&
    data.languages.every(isCodeAndName) &&
    Array.isArray(data.tags) &&
    data.tags.every(isListValue) &&
    isTextOrNull(data.binding) &&
    isTextOrNull(data.dateAdded) &&
    isTextOrNull(data.lastModified) &&
    isCount(data.checkoutCount) &&
    isTextOrNull(data.lastCheckout) &&
    Array.isArray(data.copies) &&
    data.copies.every(isCopy)
  );
}
