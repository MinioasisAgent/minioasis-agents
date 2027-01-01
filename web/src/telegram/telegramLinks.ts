import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { dateTimeText } from "@/lib/dateTime";
import { plainText, type LinkCell } from "@/lib/links";
import { formatCount, pageCount } from "@/lib/paging";
import { dash, patronLink, patronText } from "@/patrons/display";
import type { TelegramLink, TelegramLinkSearch } from "./answers";

/**
 * What the page "Telegram" shows (brief 062, part 2). This is presentation
 * only: which links match, their order, and the total are the backend's.
 */

/** Step 4. */
export const notNumberMessage =
  "Type a card number or a chat ID in digits only.";

/** The most characters that staff can type in the search field, as the contract says. */
export const searchMaxLength = 30;

/**
 * What Enter in the search field does (steps 3 and 4): `not-number` sends
 * nothing and shows `notNumberMessage`; `applied` searches for the text
 * without the white space around it, "" for every link. The backend ignores
 * the leading zeros of a card number.
 */
export type SearchEnter =
  { kind: "not-number" } | { kind: "applied"; text: string };

export function enterSearch(typed: string): SearchEnter {
  const text = typed.trim();
  return text === "" || /^-?[0-9]+$/.test(text)
    ? { kind: "applied", text }
    : { kind: "not-number" };
}

/** The request for one page of the links that match `text`, or of every link for "". */
export function telegramLinkSearch(
  text: string,
  page: number,
  pageSize: number,
): TelegramLinkSearch {
  return { text: text === "" ? null : text, page, pageSize };
}

/** "Total: 212 chats" above the list (step 2). */
export function telegramTotalLine(total: number): string {
  return `Total: ${formatCount(total)} ${total === 1 ? "chat" : "chats"}`;
}

/** What the page shows in place of the list when no link matches `text` (steps 2 and 3). */
export function noLinksMessage(text: string): string {
  return text === ""
    ? "No Telegram chat is registered yet."
    : "No Telegram chat matches this search.";
}

/** One row of the list, with every value as staff see it (step 2). */
export interface TelegramLinkRow {
  chatId: string;
  patron: LinkCell;
  reminder: string;
  registered: string;
  /** The text of the question "Remove this Telegram chat?" (steps 5 and 6). */
  removeText: string;
  /** What the green panel says once the link is removed (step 6). */
  removedLine: string;
}

export function telegramLinkRow(link: TelegramLink): TelegramLinkRow {
  const { chatId, patron } = link;
  const who = patronText(patron);
  return {
    chatId,
    patron:
      patron === null ? plainText("Patron not found") : patronLink(patron),
    reminder: link.reminder ? "On" : "Off",
    registered: dateTimeText(link.registeredAt),
    ...(who === dash
      ? {
          removeText: `Chat ${chatId} will no longer receive reminders and notices.`,
          removedLine: `Removed: chat ${chatId}.`,
        }
      : {
          removeText: `${who}, chat ${chatId}, will no longer receive reminders and notices. The patron can register again with /register.`,
          removedLine: `Removed: ${who}, chat ${chatId}.`,
        }),
  };
}

/**
 * What the last "Remove" did (steps 6, 8, and 9). `reloads` says whether the
 * list loads again: after a removal, and when the link was already gone.
 * After any other failure the list stays, so that staff can press "Remove"
 * again.
 */
export type RemovalView =
  | { kind: "none" }
  | { kind: "removed"; line: string; reloads: boolean }
  | { kind: "failed"; failure: Failure; reloads: boolean };

export function removalView(
  outcome: Outcome<undefined>,
  row: TelegramLinkRow,
): Exclude<RemovalView, { kind: "none" }> {
  if (outcome.ok) {
    return { kind: "removed", line: row.removedLine, reloads: true };
  }
  const { failure } = outcome;
  return {
    kind: "failed",
    failure,
    reloads:
      failure.kind === "problem" && failure.code === "telegram_links.not_found",
  };
}

/**
 * The page to show instead of a page past the end of the list, or undefined
 * when the page exists. Removing the only link on the last page leaves the
 * list past its end (step 6).
 */
export function pageInsteadOf(list: {
  page: number;
  pageSize: number;
  total: number;
}): number | undefined {
  const last = pageCount(list.total, list.pageSize);
  return list.page > last ? last : undefined;
}
