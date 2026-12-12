import type { Outcome } from "@/api/settle";
import { formatCount } from "@/lib/paging";
import {
  listMemory,
  searchListView,
  type Search,
  type SearchListView,
} from "@/lib/searchList";
import { searchesForSomething } from "@/lib/searchQuery";
import type { PatronSearchResult, PatronSummary } from "./answers";
import { dash, formatGender } from "./display";

/**
 * What the patrons list, `/patrons`, shows (brief 016, part 2). This is
 * presentation only: which patrons match, their order, the total, the patron
 * type's name, and whether a patron has expired are all the backend's.
 */

export const noMatchMessage = "No patron matches this search.";
export const noPatronsMessage = "No patrons yet.";

/**
 * Whether the search lists every patron, newest first, rather than the
 * patrons that match a text or the filled boxes of an advanced search (step
 * 2, and brief 025, step 5).
 */
export function listsEveryPatron(search: Search): boolean {
  return !searchesForSomething(search);
}

/** "Total: N patrons" beside the field (step 2). */
export function totalText(total: number): string {
  return `Total: ${formatCount(total)} ${total === 1 ? "patron" : "patrons"}`;
}

/** The line after the total, which says the order of the list (step 2). */
export function orderLine(search: Search): string {
  return listsEveryPatron(search)
    ? "Newest first. A red row is a patron whose membership has expired."
    : "In name order. A red row is a patron whose membership has expired.";
}

/** One row of the table, with every value as staff see it (step 4). */
export interface PatronRow {
  id: string;
  /** Last name, first name, and Chinese name; the link to the patron's page. */
  name: string;
  /** Gender, a middle dot, and the IC. */
  genderAndIc: string;
  mobile: string;
  patronType: string;
  membership: string;
  /** The whole note, or undefined when Koha holds none. */
  note: string | undefined;
  expired: boolean;
}

function held(value: string | null): value is string {
  return value !== null && value !== "";
}

function shown(value: string | null): string {
  return held(value) ? value : dash;
}

export function patronRow(patron: PatronSummary): PatronRow {
  const lastAndFirst = [patron.lastName, patron.firstName]
    .filter(held)
    .join(", ");
  const name = [lastAndFirst, patron.chineseName].filter(held).join(" ");
  return {
    id: patron.id,
    name: name === "" ? dash : name,
    genderAndIc: `${formatGender(patron.gender)} · ${shown(patron.ic)}`,
    mobile: shown(patron.mobile),
    patronType: shown(patron.patronTypeName),
    membership: `${shown(patron.dateEnrolled)} to ${shown(patron.expiryDate)}`,
    note: held(patron.note) ? patron.note : undefined,
    expired: patron.expired,
  };
}

/** One page of the list, as the backend answered the search `search`. */
export interface PatronsPage extends Search {
  total: number;
  rows: PatronRow[];
}

/** What the list area shows after the answer `outcome` to the search `search` (steps 4 to 8). */
export function patronsView(
  search: Search,
  outcome: Outcome<PatronSearchResult>,
): SearchListView<PatronsPage> {
  return searchListView(outcome, ({ total, patrons }) => ({
    ...search,
    total,
    rows: patrons.map(patronRow),
  }));
}

/** The last list, so that Back from a patron's page shows it again (step 9). */
export const patronsMemory = listMemory<PatronsPage>();
