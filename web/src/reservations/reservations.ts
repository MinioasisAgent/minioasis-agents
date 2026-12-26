import { isServerFailureOrNoAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { shownData, type Loaded } from "@/lib/load";
import { titlePageLink, type LinkCell } from "@/lib/links";
import { formatCount } from "@/lib/paging";
import {
  nextSearchList,
  searchListView,
  type SearchListEvent,
  type SearchListState,
  type SearchListView,
} from "@/lib/searchList";
import { searchesForSomething, type AdvancedForm } from "@/lib/searchQuery";
import { dash, patronLink, patronText } from "@/patrons/display";
import type { TitleSearchResult } from "@/titles/answers";
import { noMatchMessage } from "@/titles/titlesList";
import type {
  PatronReservation,
  PatronReservations,
  PlacedReservation,
  ReadyReservation,
  ReservationToFetch,
  SetAsideCopy,
} from "./answers";

/**
 * What the tab "Reservations" of the patron's page and the page "Ready for
 * pickup" show (brief 023, part 2). This is presentation only: whether a
 * title may be reserved, a reservation cancelled, or a copy set aside, the
 * order of the lists, the place in the queue, which copies are on the shelf,
 * and the last day are all the backend's.
 */

export const noReservationsMessage = "No reservations.";
export const checkReservationsSentence =
  "Check the reservations below before you try again.";
export const moreTitlesMessage = "More titles match. Type more words.";
export const readyIntro =
  "A reservation ends in the night after its last day, and the book then goes to the next patron in the queue. Put back on the shelf any book on the pickup shelf that this list no longer shows. If a book is still listed after its last day, tell the maintainer.";
export const noReadyMessage = "No books are ready for pickup.";
export const copyOnShelfSentence =
  'A copy is on the shelf. Fetch it, then press "Set aside" on the page "Ready for pickup".';
export const toFetchIntro =
  "Take a copy off the shelf, then press Set aside beside its barcode.";
export const noToFetchMessage = "No books to fetch.";
export const takeCopyFirstSentence = "Take this copy off the shelf first.";
export const checkListsSentence = "Check the lists below before you try again.";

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
  /** The title, for the messages and the question of "Cancel". */
  title: string;
  /** The title, which opens the title's page (brief 052, part 2, step 4). */
  titleLink: LinkCell;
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
    titleLink: titlePageLink(reservation.titleId, shown(reservation.title)),
    reservedOn: reservation.reservedOn,
    state: stateText(reservation),
    cancellable: reservation.state === "queued",
  }));
}

/**
 * The state of the table "Reservations". While a load runs, the table keeps
 * the rows of the last list that was loaded, so that it does not flicker
 * after each reservation.
 */
export type ReservationsList = Loaded<PatronReservations>;

/** "Reservations (N)" once a list has been loaded; "Reservations" before that, and after a failure. */
export function reservationsHeading(list: ReservationsList): string {
  const reservations = shownData(list)?.reservations;
  return reservations === undefined
    ? "Reservations"
    : `Reservations (${String(reservations.length)})`;
}

/** "Cancel" asks this first (step 4). */
export function cancelQuestion(title: string): string {
  return `Cancel the reservation of ${title}?`;
}

/**
 * The line after a reservation is placed (step 3), with the sentence about
 * the shelf when the backend says that a copy is on the shelf. The title is
 * the backend's; `pressedTitle`, the title of the row that staff pressed,
 * stands in when the answer holds none.
 */
export function reservedLine(
  reservation: PlacedReservation,
  pressedTitle: string,
): string {
  const title = reservation.title ?? pressedTitle;
  const line = `Reserved: ${shown(title)}. The patron is number ${placeText(reservation.queuePosition)} in the queue.`;
  return reservation.copyOnShelf ? `${line} ${copyOnShelfSentence}` : line;
}

/** The line after a reservation is cancelled (step 4). */
export function cancelledLine(title: string): string {
  return `Reservation cancelled: ${title}.`;
}

/**
 * What the tab shows below "Find a title" after "Reserve" or "Cancel", and
 * the page "Ready for pickup" after "Set aside":
 * - `none`: nothing, before the first press and while a request runs.
 * - `done`: the line of step 3, 4, or 12.
 * - `refused`: a Problem Details answer that says nothing changed, such as
 *   the 400, 404, and 409 answers of part 3, shown with its title and detail
 *   (step 5).
 * - `failed`: a server failure or no usable answer, after which the
 *   reservation may or may not have changed; shown with
 *   `checkReservationsSentence` (step 6), or `checkListsSentence` after
 *   "Set aside" (step 12).
 *
 * After every answer, the table, or both lists, load again. Only `done`
 * after "Reserve" clears the field.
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
  /** The title, for the line after "Reserve". */
  title: string;
  /** The title, which opens the title's page (brief 052, part 2, step 4). */
  titleLink: LinkCell;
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
      titleLink: titlePageLink(entry.id, shown(entry.title)),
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

/** One row of "Ready for pickup", with every value as staff see it (step 7). */
export interface ReadyRow {
  key: string;
  /** The title and the barcode, which open the title's page (brief 052, part 2, step 2). */
  title: LinkCell;
  barcode: LinkCell;
  /** "{name} ({card number})", which opens the patron's page. */
  patron: LinkCell;
  mobile: string;
  readySince: string;
  lastDay: string;
}

/** The rows in the order of the answer, earliest last day first. */
export function readyRows(reservations: ReadyReservation[]): ReadyRow[] {
  return reservations.map((reservation) => ({
    key: reservation.id,
    title: titlePageLink(reservation.titleId, shown(reservation.title)),
    barcode: titlePageLink(reservation.titleId, shown(reservation.barcode)),
    patron: patronLink(reservation.patron),
    mobile: shown(reservation.patron?.mobile ?? null),
    readySince: shown(reservation.readySince),
    lastDay: shown(reservation.lastDay),
  }));
}

/** "Total: 2 titles" above the list of step 11. */
export function toFetchTotalLine(total: number): string {
  return `Total: ${formatCount(total)} ${total === 1 ? "title" : "titles"}`;
}

/** One copy on the shelf, with its barcode as staff see it (step 11). */
export interface CopyToFetch {
  barcode: string;
  /** The barcode, which opens the title's page (brief 052, part 2, step 2). */
  barcodeLink: LinkCell;
}

/** One row of "To fetch from the shelf", with every value as staff see it (step 11). */
export interface ToFetchRow {
  key: string;
  /** The title, which opens the title's page (brief 052, part 2, step 2). */
  title: LinkCell;
  copies: CopyToFetch[];
  /** "{name} ({card number})", which opens the patron's page. */
  patron: LinkCell;
  reservedOn: string;
}

/** The rows in the order of the answer, oldest reservation first. */
export function toFetchRows(titles: ReservationToFetch[]): ToFetchRow[] {
  return titles.map((entry) => ({
    key: entry.titleId,
    title: titlePageLink(entry.titleId, shown(entry.title)),
    copies: entry.barcodes.map((barcode) => ({
      barcode,
      barcodeLink: titlePageLink(entry.titleId, shown(barcode)),
    })),
    patron: patronLink(entry.patron),
    reservedOn: shown(entry.reservedOn),
  }));
}

/**
 * "Set aside" asks this first (step 12), followed by
 * `takeCopyFirstSentence`. `patron` is the row's Patron, "{name} ({card
 * number})", or a dash when Koha no longer holds the patron.
 */
export function setAsideQuestion(barcode: string, patron: string): string {
  return `Set aside ${barcode} for ${patron}?`;
}

/** The line, shown in bold, after a copy is set aside (step 12). */
export function setAsideLine(copy: SetAsideCopy): string {
  const put = `Put ${copy.barcode} on the reservation shelf.`;
  return copy.patron === null
    ? `Set aside. ${put}`
    : `Set aside for ${patronText(copy.patron)}. ${put}`;
}
