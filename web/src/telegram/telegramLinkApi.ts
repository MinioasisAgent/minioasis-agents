import { api } from "@/api/api";
import { settle, type Outcome } from "@/api/settle";
import type { TelegramLinkPage, TelegramLinkSearch } from "./answers";

/** The two calls of brief 062, through the one API client (FE-005). */

/** Reads one page of the links, the newest registration first. */
export function searchTelegramLinks(
  search: TelegramLinkSearch,
  signal: AbortSignal,
): Promise<Outcome<TelegramLinkPage>> {
  return settle(() =>
    api.POST("/api/v1/telegram-links/search", { body: search, signal }),
  );
}

/**
 * Removes the link of the chat `chatId`. Like every write, it takes no abort
 * signal: a request that the browser abandons may still remove the link.
 */
export function deleteTelegramLink(
  chatId: string,
): Promise<Outcome<undefined>> {
  return settle(() =>
    api.DELETE("/api/v1/telegram-links/{chatId}", {
      params: { path: { chatId } },
    }),
  );
}
