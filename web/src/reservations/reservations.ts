import { isServerFailureOrNoAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { formatCount } from "@/lib/paging";
import {
  nextSearchList,
  searchListView,
  type SearchListEvent,
  type SearchListState,
  type SearchListView,
} from "@/lib/searchList";
import { searchesForSomething, type AdvancedForm } from "@/lib/searchQuery";
import { dash, formatCardNumber } from "@/patrons/display";
import type { TitleSearchResult } from "@/titles/answers";
import { noMatchMessage } from "@/titles/titlesList";
import type {
  PatronReservation,
  PatronReservations,
  ReadyPatron,
  ReadyReservation,
  ReadyReservationPage,
} from "./answers";

/**
 * What the tab "Reservations" of the patron's page and the page "Ready for
 * pickup" show (brief 023, part 2). This is presentation only: whether a
 * title may be reserved or a reservation cancelled, the order of the lists,
 * the place in the queue, and the last day are all the backend's.
 */

export const noReservationsMessage = "No reservations.";
export const checkReservationsSentence =
  "Check the reservations below before you try again.";
export const moreTitlesMessage = "More titles match. Type more words.";
export const readyIntro =
  "Koha cancels a reservation in the night after its last day and gives the book to the next patron in the queue. Put back on the shelf any book on the pickup shelf that this list no longer shows. If a book is still listed after its last day, tell the maintainer.";
export const noReadyMessage = "No books are ready for pickup.";

/** "Find a title" shows the first 50 titles that match (brief 025, step 9). */
export const findTitlesPageSize = 50;

function shown(value: string | null): string {
  return value === null || value === "" ? dash : value;
}

function placeText(place: number | null): string {
  return place === null ? dash : String(place);
}

/** The State column of the patron's reservations (step 1). */
export function stateText(reservation: PatronReservation): string {
  switch (reservation.state) {
    case "queued":
      return `Number ${placeText(reservation.queuePosition)} in the queue`;
    case "readyForPickup":
      return `Ready for pickup until ${shown(reservation.lastDay)} (${shown(reservation.barcode)})`;
    case "settingAside":
      return "Being set aside";
  }
}

/** One row of the table "Reservations", with every value as staff see it. */
export interface ReservationRow {
  id: string;
  number: number;
  title: string;
  reservedOn: string;
  state: string;
  /** Whether the row has "Cancel": only a reservation that waits in the queue (step 1). */
  cancellable: boolean;
}

/** The rows in the order of the answer, oldest first, numbered from 1 (step 1). */
export function reservationRows(
  reservations: PatronReservation[],
): ReservationRow[] {
  return reservations.map((reservation, index) => ({
    id: reservation.id,
    number: index + 1,
    title: shown(reservation.title),
    reservedOn: reservation.reservedOn,
    state: stateText(reservation),
    cancellable: reservation.state === "queued",
  }));
}

/**
 * The state of the table "Reservations". While a load runs, the table keeps
 * the rows of the last list that was loaded, so that it does not flicker
 * after each reservation; `reservations` is undefined before the first list
 * arrives, and after a failure.
 */
export type ReservationsList =
  | { state: "loading"; reservations: PatronReservation[] | undefined }
  | { state: "loaded"; reservations: PatronReservation[] }
  | { state: "failed"; failure: Failure };

export type ReservationsEvent =
  | { kind: "load-started" }
  | { kind: "load-ended"; outcome: Outcome<PatronReservations> };

export const loadingReservations: ReservationsList = {
  state: "loading",
  reservations: undefined,
};

export function nextReservations(
  list: ReservationsList,
  event: ReservationsEvent,
): ReservationsList {
  if (event.kind === "load-started") {
    return {
      state: "loading",
      reservations: list.state === "failed" ? undefined : list.reservations,
    };
  }
  return event.outcome.ok
    ? { state: "loaded", reservations: event.outcome.data.reservations }
    : { state: "failed", failure: event.outcome.failure };
}

/** "Reservations (N)" once a list has been loaded; "Reservations" before that, and after a failure. */
export function reservationsHeading(list: ReservationsList): string {
  return list.state === "failed" || list.reservations === undefined
    ? "Reservations"
    : `Reservations (${String(list.reservations.length)})`;
}

/** "Cancel" asks this first (step 4). */
export function cancelQuestion(title: string): string {
  return `Cancel the reservation of ${title}?`;
}

/**
 * The line after a reservation is placed (step 3). The title is the
 * backend's; `pressedTitle`, the title of the row that staff pressed, stands
 * in when the answer holds none.
 */
export function reservedLine(
  reservation: PatronReservation,
  pressedTitle: string,
): string {
  const title = reservation.title ?? pressedTitle;
  return `Reserved: ${shown(title)}. The patron is number ${placeText(reservation.queuePosition)} in the queue.`;
}

/** The line after a reservation is cancelled (step 4). */
export function cancelledLine(title: string): string {
  return `Reservation cancelled: ${title}.`;
}

/**
 * What the tab shows below "Find a title" after "Reserve" or "Cancel":
 * - `none`: nothing, before the first press and while a request runs.
 * - `done`: the line of step 3 or 4.
 * - `refused`: a Problem Details answer that says nothing changed, such as
 *   the 400, 404, and 409 answers of part 3, shown with its title and detail
 *   (step 5).
 * - `failed`: a server failure or no usable answer, after which the
 *   reservation may or may not have changed; shown with
 *   `checkReservationsSentence` (step 6).
 *
 * After every answer, the table loads again. Only `done` after "Reserve"
 * clears the field.
 */
export type ActionView =
  | { kind: "none" }
  | { kind: "done"; line: string }
  | { kind: "refused"; failure: Failure }
  | { kind: "failed"; failure: Failure };

export function actionView<T>(
  outcome: Outcome<T>,
  line: (data: T) => string,
): ActionView {
  if (outcome.ok) {
    return { kind: "done", line: line(outcome.data) };
  }
  const { failure } = outcome;
  return isServerFailureOrNoAnswer(failure)
    ? { kind: "failed", failure }
    : { kind: "refused", failure };
}

/** One title that "Find a title" shows (step 2), with every value as staff see it. */
export interface FoundTitle {
  id: string;
  title: string;
  author: string;
  isbn: string;
  copies: string;
}

/** The titles that match the text `text`, at most 50, and whether more match. */
export interface FoundTitles {
  text: string;
  hasMore: boolean;
  titles: FoundTitle[];
}

/** What "Find a title" shows after the answer `outcome` to a search for `text` (step 2). */
export function foundTitlesView(
  text: string,
  outcome: Outcome<TitleSearchResult>,
): SearchListView<FoundTitles> {
  return searchListView(outcome, ({ hasMore, titles }) => ({
    text,
    hasMore,
    titles: titles.map((entry) => ({
      id: entry.id,
      title: shown(entry.title),
      author: shown(entry.author),
      isbn: shown(entry.isbn),
      copies: formatCount(entry.copyCount),
    })),
  }));
}

/**
 * Whether "Find a title" searches: not while its field is empty (step 2),
 * nor for an advanced search with no filled box (brief 025, step 9).
 */
export function searchesFor(search: {
  text: string;
  form?: AdvancedForm | undefined;
}): boolean {
  return searchesForSomething(search);
}

/** The titles of "Find a title" before any answer: the table's headings and no row. */
export const noFoundTitles: SearchListState<FoundTitles> = {
  view: { kind: "waiting" },
  loading: false,
};

/** A load of the titles, or `cleared` when the field becomes empty. */
export type FoundTitlesEvent =
  SearchListEvent<FoundTitles> | { kind: "cleared" };

/**
 * The next state of "Find a title". An empty field forgets the titles, so
 * that new text never shows, with working "Reserve" buttons, the titles of
 * the text before the field was emptied.
 */
export function nextFoundTitles(
  state: SearchListState<FoundTitles>,
  event: FoundTitlesEvent,
): SearchListState<FoundTitles> {
  return event.kind === "cleared"
    ? noFoundTitles
    : nextSearchList(state, event);
}

/** The line below the titles that "Find a title" shows, if any (step 2). */
export function foundTitlesLine(found: FoundTitles): string | undefined {
  if (found.titles.length === 0) {
    return noMatchMessage;
  }
  return found.hasMore ? moreTitlesMessage : undefined;
}

/** "Total: 4 books" above the list of step 7. */
export function readyTotalLine(total: number): string {
  return `Total: ${formatCount(total)} ${total === 1 ? "book" : "books"}`;
}

/** One page of "Ready for pickup", as the backend answered it. */
export interface ReadyPage {
  page: number;
  pageSize: number;
  total: number;
  reservations: ReadyReservation[];
}

/**
 * The state of "Ready for pickup". While a load runs, the table keeps the
 * page that was loaded last; `shown` is undefined before the first page
 * arrives, and after a failure.
 */
export type ReadyList =
  | { state: "loading"; shown: ReadyPage | undefined }
  | { state: "loaded"; shown: ReadyPage }
  | { state: "failed"; failure: Failure };

export type ReadyEvent =
  | { kind: "load-started" }
  | {
      kind: "load-ended";
      query: { page: number; pageSize: number };
      outcome: Outcome<ReadyReservationPage>;
    };

export const loadingReady: ReadyList = { state: "loading", shown: undefined };

export function nextReady(list: ReadyList, event: ReadyEvent): ReadyList {
  if (event.kind === "load-started") {
    return {
      state: "loading",
      shown: list.state === "failed" ? undefined : list.shown,
    };
  }
  const { outcome, query } = event;
  return outcome.ok
    ? {
        state: "loaded",
        shown: {
          ...query,
          total: outcome.data.total,
          reservations: outcome.data.reservations,
        },
      }
    : { state: "failed", failure: outcome.failure };
}

/**
 * The Patron column of step 7: the name, which opens the patron's page, and
 * the card number with at least four digits. Without a patron, there is no
 * link and the column shows a dash.
 */
export interface ReadyPatronCell {
  /** The patron's page, or undefined without a patron. */
  link: string | undefined;
  /** The text of the link: the name, or the card number for a patron without a name. */
  name: string;
  /** " (0123)" after a name, or "". */
  card: string;
}

export function readyPatronCell(patron: ReadyPatron | null): ReadyPatronCell {
  if (patron === null) {
    return { link: undefined, name: dash, card: "" };
  }
  const name = patron.name.trim();
  const card =
    patron.cardNumber === null || patron.cardNumber === ""
      ? ""
      : formatCardNumber(patron.cardNumber);
  return {
    link: `/patrons/${encodeURIComponent(patron.id)}`,
    name: name === "" ? card || dash : name,
    card: name === "" || card === "" ? "" : ` (${card})`,
  };
}

/** One row of "Ready for pickup", with every value as staff see it (step 7). */
export interface ReadyRow {
  key: string;
  title: string;
  barcode: string;
  patron: ReadyPatronCell;
  mobile: string;
  readySince: string;
  lastDay: string;
}

/** The rows in the order of the answer, earliest last day first. */
export function readyRows(reservations: ReadyReservation[]): ReadyRow[] {
  return reservations.map((reservation) => ({
    key: reservation.id,
    title: shown(reservation.title),
    barcode: shown(reservation.barcode),
    patron: readyPatronCell(reservation.patron),
    mobile: shown(reservation.patron?.mobile ?? null),
    readySince: shown(reservation.readySince),
    lastDay: shown(reservation.lastDay),
  }));
}
