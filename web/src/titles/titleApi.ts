import { api } from "@/api/api";
import { settle, type Outcome } from "@/api/settle";
import {
  isCopy,
  isLanguageList,
  isMaterialTypeList,
  isTitleCreated,
  isTitleRecord,
  isTitleSummaryList,
  type Copy,
  type Language,
  type MaterialType,
  type NewCopy,
  type NewTitle,
  type TitleCreated,
  type TitleRecord,
  type TitleSummary,
} from "./answers";

/** The six calls of brief 013, through the one API client (FE-005). */

export function loadTitleLists(
  signal: AbortSignal,
): Promise<[Outcome<MaterialType[]>, Outcome<Language[]>]> {
  return Promise.all([
    settle(
      () => api.GET("/api/v1/material-types", { signal }),
      isMaterialTypeList,
    ),
    settle(() => api.GET("/api/v1/languages", { signal }), isLanguageList),
  ]);
}

export function loadRecentTitles(
  signal: AbortSignal,
): Promise<Outcome<TitleSummary[]>> {
  return settle(
    () => api.GET("/api/v1/titles/recent", { signal }),
    isTitleSummaryList,
  );
}

export function loadTitle(
  id: string,
  signal: AbortSignal,
): Promise<Outcome<TitleRecord>> {
  return settle(
    () => api.GET("/api/v1/titles/{id}", { params: { path: { id } }, signal }),
    isTitleRecord,
  );
}

/**
 * Sends the title. Like every write, it takes no abort signal: a request that
 * the browser abandons may still add the title in Koha, so it always runs to
 * its end, even when staff leave the page.
 */
export function addTitle(title: NewTitle): Promise<Outcome<TitleCreated>> {
  return settle(
    () => api.POST("/api/v1/titles", { body: title }),
    isTitleCreated,
  );
}

/** Sends one copy of the title `titleId`. Like `addTitle`, it takes no abort signal. */
export function addCopy(
  titleId: string,
  copy: NewCopy,
): Promise<Outcome<Copy>> {
  return settle(
    () =>
      api.POST("/api/v1/titles/{id}/copies", {
        params: { path: { id: titleId } },
        body: copy,
      }),
    isCopy,
  );
}
