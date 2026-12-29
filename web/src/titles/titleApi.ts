import { api } from "@/api/api";
import type { ApiClient } from "@/api/client";
import { settle, type Outcome } from "@/api/settle";
import {
  type AddedCopy,
  type Language,
  type MaterialType,
  type NewCopy,
  type NewTitle,
  type TitleCount,
  type TitleCountRequest,
  type TitleCreated,
  type TitleOfCopy,
  type TitleRecord,
  type TitleSearch,
  type TitleSearchResult,
} from "./answers";

/** The calls of briefs 010, 013, and 014, through the one API client (FE-005). */

export function loadTitleLists(
  signal: AbortSignal,
): Promise<[Outcome<MaterialType[]>, Outcome<Language[]>]> {
  return Promise.all([
    loadMaterialTypes(signal),
    settle(() => api.GET("/api/v1/languages", { signal })),
  ]);
}

/** The material types, which Add title and the advanced search of titles offer (brief 025, step 6). */
export function loadMaterialTypes(
  signal: AbortSignal,
): Promise<Outcome<MaterialType[]>> {
  return settle(() => api.GET("/api/v1/material-types", { signal }));
}

/** The lists of the advanced search of titles (brief 025, step 6; brief 050, part 2, step 3). */
export interface TitleSearchLists {
  materialTypes: MaterialType[];
  languages: Language[];
}

/** The material types and the languages, for the advanced search of titles. It fails when either list fails. */
export async function loadTitleSearchLists(
  signal: AbortSignal,
): Promise<Outcome<TitleSearchLists>> {
  const [materialTypes, languages] = await loadTitleLists(signal);
  if (!materialTypes.ok) {
    return materialTypes;
  }
  if (!languages.ok) {
    return languages;
  }
  return {
    ok: true,
    data: { materialTypes: materialTypes.data, languages: languages.data },
  };
}

/** Reads one page of the titles that match the text or the advanced search, newest first (briefs 010 and 025). */
export function searchTitles(
  search: TitleSearch,
  signal: AbortSignal,
): Promise<Outcome<TitleSearchResult>> {
  return settle(() =>
    api.POST("/api/v1/titles/search", { body: search, signal }),
  );
}

/** Counts the titles that a text or advanced search matches (brief 010, part 3, rule 6). */
export function countTitles(
  search: TitleCountRequest,
  signal: AbortSignal,
): Promise<Outcome<TitleCount>> {
  return settle(() =>
    api.POST("/api/v1/titles/count", { body: search, signal }),
  );
}

/** Finds the title of the copy that has the whole barcode `barcode` (brief 059, part 3). */
export function findTitleByBarcode(
  barcode: string,
  signal: AbortSignal,
  client: ApiClient = api,
): Promise<Outcome<TitleOfCopy>> {
  return settle(() =>
    client.POST("/api/v1/titles/find-by-barcode", {
      body: { barcode },
      signal,
    }),
  );
}

export function loadTitle(
  id: string,
  signal: AbortSignal,
): Promise<Outcome<TitleRecord>> {
  return settle(() =>
    api.GET("/api/v1/titles/{id}", { params: { path: { id } }, signal }),
  );
}

/**
 * Sends the title. Like every write, it takes no abort signal: a request that
 * the browser abandons may still add the title in Koha, so it always runs to
 * its end, even when staff leave the page.
 */
export function addTitle(title: NewTitle): Promise<Outcome<TitleCreated>> {
  return settle(() => api.POST("/api/v1/titles", { body: title }));
}

/** Sends one copy of the title `titleId`. Like `addTitle`, it takes no abort signal. */
export function addCopy(
  titleId: string,
  copy: NewCopy,
): Promise<Outcome<AddedCopy>> {
  return settle(() =>
    api.POST("/api/v1/titles/{id}/copies", {
      params: { path: { id: titleId } },
      body: copy,
    }),
  );
}

/**
 * Changes the title `id` (brief 014, part 2, step 2). Like every write, it
 * takes no abort signal. Sending the same values again is safe.
 */
export function updateTitle(
  id: string,
  title: NewTitle,
): Promise<Outcome<undefined>> {
  return settle(() =>
    api.PUT("/api/v1/titles/{id}", {
      params: { path: { id } },
      body: title,
    }),
  );
}

/** Removes the title `id`, which must have no copies (brief 014, part 2, step 6). */
export function deleteTitle(id: string): Promise<Outcome<undefined>> {
  return settle(() =>
    api.DELETE("/api/v1/titles/{id}", { params: { path: { id } } }),
  );
}

/** Changes the barcode, shelf mark, source, and price of the copy `copyId` (brief 014, part 2, step 4). */
export function updateCopy(
  titleId: string,
  copyId: string,
  copy: NewCopy,
): Promise<Outcome<undefined>> {
  return settle(() =>
    api.PUT("/api/v1/titles/{id}/copies/{copyId}", {
      params: { path: { id: titleId, copyId } },
      body: copy,
    }),
  );
}

/** Removes the copy `copyId` from Koha (brief 014, part 2, step 5). */
export function deleteCopy(
  titleId: string,
  copyId: string,
): Promise<Outcome<undefined>> {
  return settle(() =>
    api.DELETE("/api/v1/titles/{id}/copies/{copyId}", {
      params: { path: { id: titleId, copyId } },
    }),
  );
}

/** Marks the copy `copyId` as lost (brief 031, part 2, step 2). Marking a lost copy again changes nothing. */
export function markCopyLost(
  titleId: string,
  copyId: string,
): Promise<Outcome<undefined>> {
  return settle(() =>
    api.POST("/api/v1/titles/{id}/copies/{copyId}/lost", {
      params: { path: { id: titleId, copyId } },
    }),
  );
}

/** Clears the damaged mark of the copy `copyId` (brief 044, part 2, step 8). A copy that is not damaged changes nothing. */
export function markCopyRepaired(
  titleId: string,
  copyId: string,
): Promise<Outcome<undefined>> {
  return settle(() =>
    api.DELETE("/api/v1/titles/{id}/copies/{copyId}/damaged", {
      params: { path: { id: titleId, copyId } },
    }),
  );
}

/** Marks the lost copy `copyId` as found (brief 031, part 2, step 3). Marking a copy that is not lost changes nothing. */
export function markCopyFound(
  titleId: string,
  copyId: string,
): Promise<Outcome<undefined>> {
  return settle(() =>
    api.DELETE("/api/v1/titles/{id}/copies/{copyId}/lost", {
      params: { path: { id: titleId, copyId } },
    }),
  );
}

/** Withdraws the copy `copyId` (brief 055, part 2, step 2). Withdrawing a withdrawn copy again changes nothing. */
export function withdrawCopy(
  titleId: string,
  copyId: string,
): Promise<Outcome<undefined>> {
  return settle(() =>
    api.POST("/api/v1/titles/{id}/copies/{copyId}/withdrawn", {
      params: { path: { id: titleId, copyId } },
    }),
  );
}

/** Puts the withdrawn copy `copyId` back into use (brief 055, part 2, step 2). A copy that is not withdrawn changes nothing. */
export function putBackCopy(
  titleId: string,
  copyId: string,
): Promise<Outcome<undefined>> {
  return settle(() =>
    api.DELETE("/api/v1/titles/{id}/copies/{copyId}/withdrawn", {
      params: { path: { id: titleId, copyId } },
    }),
  );
}
