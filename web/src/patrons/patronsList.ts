import type { Outcome } from "@/api/settle";
import { formatCount } from "@/lib/paging";
import {
  listMemory,
  searchListView,
  type Search,
  type SearchListView,
} from "@/lib/searchList";
import { searchesForSomething } from "@/lib/searchQuery";
import type { PatronSearchResult, PatronState, PatronSummary } from "./answers";
import { dash, formatCardNumber, formatGender, patronPath } from "./display";
import { linkCell, type LinkCell } from "@/lib/links";

/**
 * What the patrons list, `/patrons`, shows (brief 016, part 2). This is
 * presentation only: which patrons match, their order, the total, the patron
 * type's name, and each patron's status are all the backend's.
 */

/** The label of the list's field, which "Find a patron" on the home page repeats (brief 043, part 2, step 2). */
export const patronSearchLabel = "Card number, name, ID or mobile";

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

/** What the colours of the rows mean (brief 030, part 2, step 6). */
const rowColoursLine =
  "A yellow row is a suspended patron. A red row is a terminated patron.";

/** The line after the total, which says the order of the list (step 2) and what the colours of the rows mean. */
export function orderLine(search: Search): string {
  return listsEveryPatron(search)
    ? `Newest first. ${rowColoursLine}`
    : `In name order. ${rowColoursLine}`;
}

/** One row of the table, with every value as staff see it (step 4). */
export interface PatronRow {
  id: string;
  /**
   * "{last name}, {first name} {Chinese name} ({card number})", which opens
   * the patron's page (brief 052, part 2, step 5).
   */
  name: LinkCell;
  /**
   * The heading of the enlarged portrait: the patron's name without the card
   * number, as the patron's page and the home page show it, or a dash
   * (brief 018, part 2, step 10).
   */
  portraitHeading: string;
  /** Gender, a middle dot, and the ID. */
  genderAndIdNumber: string;
  mobile: string;
  patronType: string;
  membership: string;
  /** The whole note, or undefined when Koha holds none. */
  note: string | undefined;
  /** The status, which colours the row and fills the column "Status" (brief 030, part 2, step 6). */
  state: PatronState;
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
  const names = [lastAndFirst, patron.chineseName].filter(held).join(" ");
  // Without a card number, no brackets; without a name, the card number alone.
  const card = held(patron.cardNumber)
    ? formatCardNumber(patron.cardNumber)
    : "";
  const name =
    names !== "" && card !== "" ? `${names} (${card})` : names || card;
  return {
    id: patron.id,
    name: linkCell(patronPath(patron.id), name === "" ? dash : name),
    portraitHeading: names === "" ? dash : names,
    genderAndIdNumber: `${formatGender(patron.gender)} · ${shown(patron.idNumber)}`,
    mobile: shown(patron.mobile),
    patronType: shown(patron.patronTypeName),
    membership: `${shown(patron.dateEnrolled)} to ${shown(patron.expiryDate)}`,
    note: held(patron.note) ? patron.note : undefined,
    state: patron.state,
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
