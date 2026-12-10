import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { formatCount } from "@/lib/paging";
import type {
  PatronSearch,
  PatronSearchResult,
  PatronSummary,
} from "./answers";
import { dash, formatGender } from "./display";

/**
 * What the patrons list, `/patrons`, shows (brief 016, part 2). This is
 * presentation only: which patrons match, their order, the total, the patron
 * type's name, and whether a patron has expired are all the backend's.
 */

/** How long the page waits after the last key before it asks for the list (step 3). */
export const typingDelayMs = 300;

export const noMatchMessage = "No patron matches this search.";
export const noPatronsMessage = "No patrons yet.";

/** Whether the search lists every patron, newest first, rather than the patrons that match a text (step 2). */
export function listsEveryPatron(text: string): boolean {
  return text.trim() === "";
}

/** "Total: N patrons" beside the field (step 2). */
export function totalText(total: number): string {
  return `Total: ${formatCount(total)} ${total === 1 ? "patron" : "patrons"}`;
}

/** The line after the total, which says the order of the list (step 2). */
export function orderLine(text: string): string {
  return listsEveryPatron(text)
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
export interface PatronsPage extends PatronSearch {
  total: number;
  rows: PatronRow[];
}

/**
 * What the list area shows:
 * - `waiting`: the table's headings and no row, before an answer arrives.
 * - `list`: one page of patrons (steps 4 to 6).
 * - `invalid`: a 400 answer, shown below the field (step 7).
 * - `failed`: any other failure, shown with "Try again" (step 8).
 */
export type PatronsView =
  | { kind: "waiting" }
  | { kind: "list"; list: PatronsPage }
  | { kind: "invalid"; failure: Failure & { kind: "problem" } }
  | { kind: "failed"; failure: Failure };

export function patronsView(
  search: PatronSearch,
  outcome: Outcome<PatronSearchResult>,
): PatronsView {
  if (!outcome.ok) {
    const { failure } = outcome;
    return failure.kind === "problem" && failure.status === 400
      ? { kind: "invalid", failure }
      : { kind: "failed", failure };
  }
  const { total, patrons } = outcome.data;
  return {
    kind: "list",
    list: { ...search, total, rows: patrons.map(patronRow) },
  };
}

/**
 * The state of the list area. While a load runs, the table keeps the rows of
 * the last page, so that it does not flicker while staff type.
 */
export interface PatronsListState {
  view: PatronsView;
  loading: boolean;
}

export type PatronsListEvent =
  | { kind: "load-started" }
  | {
      kind: "load-ended";
      search: PatronSearch;
      outcome: Outcome<PatronSearchResult>;
    };

export function nextPatronsList(
  state: PatronsListState,
  event: PatronsListEvent,
): PatronsListState {
  if (event.kind === "load-started") {
    return {
      view: state.view.kind === "list" ? state.view : { kind: "waiting" },
      loading: true,
    };
  }
  return { view: patronsView(event.search, event.outcome), loading: false };
}

/**
 * The last list, kept in memory only, so that Back from a patron's page shows
 * the same text, the same page, and its rows again (step 9), while the text
 * stays out of the address, the browser's history, and its storage. It
 * belongs to one history entry: a new visit to the page starts empty.
 */
export interface RememberedPatrons {
  entry: string;
  /** The text in the field, which may be newer than the list's text. */
  text: string;
  list: PatronsPage | undefined;
}

let remembered: RememberedPatrons | undefined;

export function rememberPatrons(patrons: RememberedPatrons): void {
  remembered = patrons;
}

/** The list to show again on the history entry `entry`, if the page showed one there. */
export function rememberedPatrons(
  entry: string,
): RememberedPatrons | undefined {
  return remembered?.entry === entry ? remembered : undefined;
}
