import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { sameForm, type AdvancedForm, type SearchQuery } from "./searchQuery";

/**
 * The state of a list that staff search by typing and read one page at a
 * time, such as the patrons list (brief 016, part 2) and the titles list
 * (brief 010, part 2). This is presentation only: which records match, their
 * order, and the paging are the backend's.
 */

/** How long the page waits after the last key before it asks for the list (brief 016, step 3). */
export const typingDelayMs = 300;

/**
 * One request for the list: the text, the page counted from 1, and the page
 * size. `form` holds the boxes of an advanced search (brief 025), whose text
 * is empty.
 */
export interface Search {
  text: string;
  form?: AdvancedForm | undefined;
  page: number;
  pageSize: number;
}

/** Whether two requests ask for the same page of the same search. */
export function sameSearch(a: Search, b: Search): boolean {
  return (
    a.text === b.text &&
    a.page === b.page &&
    a.pageSize === b.pageSize &&
    sameForm(a.form, b.form)
  );
}

/**
 * What the list area shows:
 * - `waiting`: the table's headings and no row, before an answer arrives.
 * - `list`: one page of the list.
 * - `invalid`: a 400 answer, shown below the field.
 * - `failed`: any other failure, shown with "Try again".
 */
export type SearchListView<List> =
  | { kind: "waiting" }
  | { kind: "list"; list: List }
  | { kind: "invalid"; failure: Failure & { kind: "problem" } }
  | { kind: "failed"; failure: Failure };

/** The view for the answer `outcome`; `toList` turns a success into the page to show. */
export function searchListView<Result, List>(
  outcome: Outcome<Result>,
  toList: (data: Result) => List,
): SearchListView<List> {
  if (!outcome.ok) {
    const { failure } = outcome;
    return failure.kind === "problem" && failure.status === 400
      ? { kind: "invalid", failure }
      : { kind: "failed", failure };
  }
  return { kind: "list", list: toList(outcome.data) };
}

/**
 * The state of the list area. While a load runs, the table keeps the rows of
 * the last page, so that it does not flicker while staff type.
 */
export interface SearchListState<List> {
  view: SearchListView<List>;
  loading: boolean;
}

export type SearchListEvent<List> =
  { kind: "load-started" } | { kind: "load-ended"; view: SearchListView<List> };

export function nextSearchList<List>(
  state: SearchListState<List>,
  event: SearchListEvent<List>,
): SearchListState<List> {
  if (event.kind === "load-started") {
    return {
      view: state.view.kind === "list" ? state.view : { kind: "waiting" },
      loading: true,
    };
  }
  return { view: event.view, loading: false };
}

/**
 * The last list of a page, kept in memory only, so that Back from a record's
 * page shows the same text or form, the same page, and its rows again, while
 * what staff searched for stays out of the address, the browser's history,
 * and its storage (brief 016, step 7, and brief 025, step 8). It belongs to
 * one history entry: a new visit to the page starts empty.
 */
export interface RememberedList<List> {
  entry: string;
  /** The field or the form, which may be newer than the list's search. */
  query: SearchQuery;
  list: List | undefined;
}

export interface ListMemory<List> {
  remember: (remembered: RememberedList<List>) => void;
  /** The list to show again on the history entry `entry`, if the page showed one there. */
  recall: (entry: string) => RememberedList<List> | undefined;
  /**
   * Keeps a text that another page hands to the list, such as "Find a
   * patron" on the home page (brief 043, part 2, step 2), and returns the
   * navigation state to open the list with. The state holds only a number,
   * so that the text stays out of the address, the browser's history, and
   * its storage, as a text typed in the list does.
   */
  handOver: (text: string) => ListHandOver;
  /** The text handed over with the navigation state `state`, if it is the last text handed over. */
  handedOver: (state: unknown) => string | undefined;
}

/** The navigation state that opens a list with a text handed over. */
export interface ListHandOver {
  listHandOver: number;
}

/** A memory for the last list of one page. */
export function listMemory<List>(): ListMemory<List> {
  let remembered: RememberedList<List> | undefined;
  let handed: { number: number; text: string } | undefined;
  return {
    remember: (list) => {
      remembered = list;
    },
    recall: (entry) => (remembered?.entry === entry ? remembered : undefined),
    handOver: (text) => {
      handed = { number: (handed?.number ?? 0) + 1, text };
      return { listHandOver: handed.number };
    },
    handedOver: (state) =>
      handed !== undefined &&
      typeof state === "object" &&
      state !== null &&
      "listHandOver" in state &&
      state.listHandOver === handed.number
        ? handed.text
        : undefined,
  };
}
