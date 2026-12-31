import { dash } from "@/patrons/display";
import { titlePath } from "@/titles/saveTitle";

/**
 * The links to records that pages show (brief 052, part 2, steps 1 to 3).
 * This is presentation only: which record a value belongs to is in the
 * backend's answer.
 */

/** A text that opens a page when the record is known, and is plain text otherwise. */
export interface LinkCell {
  /** The page that the text opens, or undefined for plain text. */
  link: string | undefined;
  text: string;
}

/**
 * The one style of a link to a record (brief 052, part 2, step 1): the brand
 * colour, medium weight, and an underline while the pointer is over it, on
 * the whole text.
 */
export const recordLinkClassName =
  "font-medium text-brand underline-offset-4 hover:underline";

/**
 * What makes a link to the page of a title or a patron open that page in a
 * new browser tab, so that the page staff clicked on stays open as it was
 * (brief 052, part 2, step 10, and decision 9). The menu, the home page cards
 * that open a list, and the buttons do not use it. "Find a patron" on the home
 * page is a search and not a link; it opens its new tab itself
 * (`showFoundPatron`, brief 047, part 3, rules 4 and 7).
 */
export const newTab = { target: "_blank", rel: "noopener noreferrer" } as const;

/** `text`, which opens `path`; plain text without a path. A dash is never a link (step 3). */
export function linkCell(path: string | undefined, text: string): LinkCell {
  return { link: text === dash ? undefined : path, text };
}

/**
 * `text`, which opens the page of the title `titleId`, or plain text when the
 * answer holds no title id (step 3). A title, a copy's barcode, and the
 * Fines tab's "{title} ({barcode})" all open the title's page, where
 * "Copies" lists each copy (step 2, and decisions 1 and 2).
 */
export function titlePageLink(titleId: string | null, text: string): LinkCell {
  return linkCell(titleId === null ? undefined : titlePath(titleId), text);
}

/** A plain text, which opens no page. */
export function plainText(text: string): LinkCell {
  return { link: undefined, text };
}
