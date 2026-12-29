import type { Failure } from "@/api/failure";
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

/**
 * What the titles list, `/titles`, shows (brief 010, part 2). This is
 * presentation only: which titles match, their order, whether more follow,
 * the material type's name, the numbers of copies and of copies on the shelf,
 * and the checkouts are all the backend's. Brief 027, part 2, step 3, adds the last change and the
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

/** The number of titles that one request loads, whatever the size of the window (step 5, and decision 6). */
export const titlesPageSize = 50;

/** One card of the list, with every value as staff see it (step 4). */
export interface TitleCard {
  id: string;
  /** The title, which opens the title's page; a dash is plain text (brief 052, rule 2). */
  title: LinkCell;
  /** The author, a middle dot, and the ISBN. */
  authorAndIsbn: string;
  materialType: string;
  copies: string;
  /** The label for the copies on the shelf, or undefined for a title without copies. */
  onShelf: { text: string; some: boolean } | undefined;
  checkouts: string;
  lastModified: string;
}

function shown(value: string | null): string {
  return value === null || value === "" ? dash : value;
}

function copiesText(count: number): string {
  if (count === 0) {
    return "No copies";
  }
  return count === 1 ? "1 copy" : `${formatCount(count)} copies`;
}

function onShelfLabel({
  copyCount,
  onShelfCount,
}: TitleListEntry): TitleCard["onShelf"] {
  if (copyCount === 0) {
    return undefined;
  }
  return onShelfCount === 0
    ? { text: "None on the shelf", some: false }
    : { text: `${formatCount(onShelfCount)} on the shelf`, some: true };
}

function checkoutsText({
  checkoutCount,
  lastCheckout,
}: TitleListEntry): string {
  if (checkoutCount === 0) {
    return "Never checked out";
  }
  const checkouts =
    checkoutCount === 1
      ? "1 checkout"
      : `${formatCount(checkoutCount)} checkouts`;
  return `${checkouts}, last ${shown(lastCheckout)}`;
}

export function titleCard(entry: TitleListEntry): TitleCard {
  return {
    id: entry.id,
    title: titlePageLink(entry.id, shown(entry.title)),
    authorAndIsbn: `${shown(entry.author)} · ${shown(entry.isbn)}`,
    materialType: shown(entry.materialTypeName),
    copies: copiesText(entry.copyCount),
    onShelf: onShelfLabel(entry),
    checkouts: checkoutsText(entry),
    lastModified: `Last modified ${dateOfDateTime(entry.lastModified)}`,
  };
}

/**
 * The loaded titles of one search. `page` is the last page loaded, `rows`
 * holds the cards of every page up to it, and `hasMore` says whether more
 * titles follow.
 */
export interface TitlesPage extends Search {
  hasMore: boolean;
  rows: TitleCard[];
  /** The failure of the last load of more titles (step 5). */
  nextFailed?: Failure | undefined;
}

/** What the list area shows after the answer `outcome` to the search `search` (steps 4 to 8). */
export function titlesView(
  search: Search,
  outcome: Outcome<TitleSearchResult>,
): SearchListView<TitlesPage> {
  return searchListView(outcome, ({ hasMore, titles }) => ({
    ...search,
    hasMore,
    rows: titles.map(titleCard),
  }));
}

/** The request for the titles that follow `list`. After a failed load it is the same request again. */
export function nextTitles({ text, form, page, pageSize }: Search): Search {
  return { text, form, page: page + 1, pageSize };
}

/**
 * `list` after the answer `outcome` to `nextTitles(list)` (step 5). A title
 * that is already shown is skipped, because a title that was added in the
 * meantime moves the others by one place. A failure keeps every card.
 */
export function withNextTitles(
  list: TitlesPage,
  outcome: Outcome<TitleSearchResult>,
): TitlesPage {
  if (!outcome.ok) {
    return { ...list, nextFailed: outcome.failure };
  }
  const { hasMore, titles } = outcome.data;
  const shownIds = new Set(list.rows.map((row) => row.id));
  return {
    ...nextTitles(list),
    hasMore,
    rows: [
      ...list.rows,
      ...titles.filter(({ id }) => !shownIds.has(id)).map(titleCard),
    ],
  };
}

/** A list that grew as staff scrolled, and the first 50 titles that it grew from. */
export interface GrownTitles {
  first: TitlesPage;
  list: TitlesPage;
}

/**
 * The titles to show: the first titles of the search, or the list that grew
 * from exactly these. A list that grew from an older search is ignored, so a
 * late answer never adds cards to a newer search (step 5).
 */
export function shownTitles(
  first: TitlesPage | undefined,
  grown: GrownTitles | undefined,
): TitlesPage | undefined {
  return first !== undefined && grown?.first === first ? grown.list : first;
}

/**
 * Whether `pixels` is more than one screen, the window's height (step 5): how
 * far staff have scrolled down, for "Back to top", or the height of the cards,
 * for "No more titles."
 */
export function moreThanOneScreen(
  pixels: number,
  windowHeight: number,
): boolean {
  return pixels > windowHeight;
}

/** The line below the cards, or undefined for none (step 5). `longList` says that the cards take more than one screen. */
export function endLine(
  { hasMore }: TitlesPage,
  loadingMore: boolean,
  longList: boolean,
): string | undefined {
  if (loadingMore) {
    return "Loading more titles…";
  }
  return !hasMore && longList ? "No more titles." : undefined;
}

/**
 * The text that replaces the cards when no title matches (step 7). The
 * backend matches every title when the text is empty or only white space,
 * and when an advanced search has no filled box (brief 025, step 5).
 */
export function emptyListMessage(list: TitlesPage): string | undefined {
  if (list.rows.length > 0) {
    return undefined;
  }
  return searchesForSomething(list) ? noMatchMessage : noTitlesMessage;
}

/** The last search and its first titles, so that Back from another page shows them again (step 8). */
export const titlesMemory = listMemory<TitlesPage>();

/** Where staff were in the list on one history entry: the titles loaded by scrolling, and the window's scroll position. */
interface TitlesPlace {
  entry: string;
  grown: GrownTitles | undefined;
  scrollY: number;
}

let place: TitlesPlace | undefined;

/** The last place in the list, kept with `titlesMemory`, so that Back shows the same cards at the same place (step 8). */
export const titlesPlaceMemory = {
  remember: (last: TitlesPlace) => {
    place = last;
  },
  recall: (entry: string): TitlesPlace | undefined =>
    place?.entry === entry ? place : undefined,
};
