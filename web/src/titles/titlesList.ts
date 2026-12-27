import type { Outcome } from "@/api/settle";
import { titlePageLink, type LinkCell } from "@/lib/links";
import { formatCount } from "@/lib/paging";
import {
  listMemory,
  searchListView,
  type Search,
  type SearchListView,
} from "@/lib/searchList";
import { searchesForSomething } from "@/lib/searchQuery";
import { dash } from "@/patrons/display";
import type { TitleListEntry, TitleSearchResult } from "./answers";
import { dateOfDateTime } from "@/lib/dateTime";
import { lastCheckoutText } from "./usage";

/**
 * What the titles list, `/titles`, shows (brief 010, part 2). This is
 * presentation only: which titles match, their order, whether more follow,
 * the material type's name, the number of copies, and the checkouts are all
 * the backend's. Brief 027, part 2, step 3, adds the last change and the
 * checkouts.
 */

export const orderLine =
  "Newest first, so a title that was just added is at the top.";
/** The label of the list's field, which "Find a title" on the home page follows (brief 043, part 2, step 2; brief 050, part 2, step 4). */
export const titleSearchLabel = "Title, author, ISBN, ISSN or barcode";

/** "Total: N titles" beside the field, as on the patrons list (step 2). */
export function totalText(total: number): string {
  return `Total: ${formatCount(total)} ${total === 1 ? "title" : "titles"}`;
}

export const noMatchMessage = "No title matches this search.";
export const noTitlesMessage = "No titles yet.";

/** One row of the table, with every value as staff see it (step 4). */
export interface TitleRow {
  id: string;
  /** The title, which opens the title's page; a dash is plain text (brief 052, rule 2). */
  title: LinkCell;
  /** The author, a middle dot, and the ISBN. */
  authorAndIsbn: string;
  materialType: string;
  copies: string;
  checkouts: string;
  lastCheckout: string;
  lastModified: string;
}

function shown(value: string | null): string {
  return value === null || value === "" ? dash : value;
}

export function titleRow(entry: TitleListEntry): TitleRow {
  return {
    id: entry.id,
    title: titlePageLink(entry.id, shown(entry.title)),
    authorAndIsbn: `${shown(entry.author)} · ${shown(entry.isbn)}`,
    materialType: shown(entry.materialTypeName),
    copies: formatCount(entry.copyCount),
    checkouts: formatCount(entry.checkoutCount),
    lastCheckout: lastCheckoutText(entry.lastCheckout),
    lastModified: dateOfDateTime(entry.lastModified),
  };
}

/** One page of the list, as the backend answered the search `search`. */
export interface TitlesPage extends Search {
  hasMore: boolean;
  rows: TitleRow[];
}

/** What the list area shows after the answer `outcome` to the search `search` (steps 4 to 7). */
export function titlesView(
  search: Search,
  outcome: Outcome<TitleSearchResult>,
): SearchListView<TitlesPage> {
  return searchListView(outcome, ({ hasMore, titles }) => ({
    ...search,
    hasMore,
    rows: titles.map(titleRow),
  }));
}

/**
 * The text that replaces the table when page 1 holds no title (step 6). The
 * backend matches every title when the text is empty or only white space,
 * and when an advanced search has no filled box (brief 025, step 5). A
 * later page without rows, which staff reach when titles were removed since
 * the last page, keeps the table and the paging line, so that "Previous"
 * still works.
 */
export function emptyListMessage(list: TitlesPage): string | undefined {
  if (list.rows.length > 0 || list.page > 1) {
    return undefined;
  }
  return searchesForSomething(list) ? noMatchMessage : noTitlesMessage;
}

/** The last list, so that Back from a title's page shows it again (step 7). */
export const titlesMemory = listMemory<TitlesPage>();
