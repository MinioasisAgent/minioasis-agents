import { isServerFailureOrNoAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { isEmptyBarcode } from "@/loans/loans";
import { dash, formatCardNumber } from "@/patrons/display";
import type {
  BookReturn,
  RecentReturn,
  RecentReturnPage,
  Reservation,
  ReturnPerson,
} from "./answers";

/**
 * What the return page shows (brief 008, part 2). This is presentation only:
 * whether a book may be returned, whether it is reserved, and the order of
 * the recent returns are all the backend's.
 */

export const mayHaveBeenReturnedSentence =
  "The book may have been returned. Look for it in Recent returns. If it is not there, scan it again.";

export const noReturnsMessage = "No returns yet.";

/**
 * A date and time as `YYYY-MM-DD HH:mm`, in the browser's time zone (part 3,
 * rule 7). `timeZone` replaces the browser's, for tests. A value that is not a
 * date is shown as it is.
 */
export function formatDateTime(value: string, timeZone?: string): string {
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) {
    return value;
  }
  const part = partsOf(date, timeZone, true);
  return `${part("year")}-${part("month")}-${part("day")} ${part("hour")}:${part("minute")}`;
}

/** The date of a date and time as `YYYY-MM-DD`, in the browser's time zone. */
export function formatDate(value: string, timeZone?: string): string {
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) {
    return value;
  }
  const part = partsOf(date, timeZone, false);
  return `${part("year")}-${part("month")}-${part("day")}`;
}

/** Reads the parts of a date in one time zone, as two-digit numbers (four for the year). */
function partsOf(
  date: Date,
  timeZone: string | undefined,
  withTime: boolean,
): (type: Intl.DateTimeFormatPartTypes) => string {
  const parts = new Intl.DateTimeFormat("en-US", {
    ...(timeZone === undefined ? {} : { timeZone }),
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
    ...(withTime
      ? { hour: "2-digit", minute: "2-digit", hourCycle: "h23" }
      : {}),
  }).formatToParts(date);
  return (type) => parts.find((part) => part.type === type)?.value ?? "";
}

/** A patron or a reader as "{name} ({card number})". A part that Koha does not hold is left out; no patron at all is a dash. */
export function personText(person: ReturnPerson | null): string {
  if (person === null) {
    return dash;
  }
  const name = person.name.trim();
  const card =
    person.cardNumber === null || person.cardNumber === ""
      ? ""
      : formatCardNumber(person.cardNumber);
  if (name === "" && card === "") {
    return dash;
  }
  if (card === "") {
    return name;
  }
  return name === "" ? card : `${name} (${card})`;
}

function shown(value: string | null): string {
  return value === null || value === "" ? dash : value;
}

/**
 * What the panel says about a reservation (step 6):
 * - `set-aside`: Koha set the book aside; shown in bold.
 * - `not-set-aside`: Koha found a reservation and did not set the book aside;
 *   shown in bold red, as an internal error with the trace identifier.
 */
export type ReservationLine =
  { kind: "set-aside"; text: string } | { kind: "not-set-aside"; text: string };

export function reservationLine(
  reservation: Reservation | null,
): ReservationLine | undefined {
  if (reservation === null) {
    return undefined;
  }
  if (!reservation.setAside) {
    return {
      kind: "not-set-aside",
      text: `Internal Error: ${shown(reservation.errorCode)}. Trace ID ${shown(reservation.traceId)}. Tell the maintainer.`,
    };
  }
  const reader = personText(reservation.reader);
  return {
    kind: "set-aside",
    text:
      reader === dash
        ? "Reserved. Put it on the reservation shelf."
        : `Reserved for ${reader}. Put it on the reservation shelf.`,
  };
}

/** One labelled value of the panel "Returned". */
export interface PanelRow {
  label: string;
  value: string;
}

/** The panel "Returned" (steps 5 and 6). */
export interface ReturnedPanel {
  rows: PanelRow[];
  reservation: ReservationLine | undefined;
}

export function returnedPanel(
  bookReturn: BookReturn,
  timeZone?: string,
): ReturnedPanel {
  return {
    rows: [
      { label: "Title", value: shown(bookReturn.title) },
      { label: "Barcode", value: shown(bookReturn.barcode) },
      { label: "Patron", value: personText(bookReturn.patron) },
      { label: "Due date", value: formatDate(bookReturn.dueDate, timeZone) },
    ],
    reservation: reservationLine(bookReturn.reservation),
  };
}

/**
 * The result panel above Recent returns:
 * - `none`: nothing, before the first return and while a request runs.
 * - `returned`: the book was returned (steps 5 and 6).
 * - `refused`: a Problem Details answer that says nothing was returned, such
 *   as "Not on loan", "Book not found", and "Return refused" (step 7).
 * - `failed`: a server failure or no usable answer, after which the book may
 *   have been returned (step 8).
 */
export type ReturnView =
  | { kind: "none" }
  | { kind: "returned"; bookReturn: BookReturn }
  | { kind: "refused"; failure: Failure }
  | { kind: "failed"; failure: Failure };

export function returnView(outcome: Outcome<BookReturn>): ReturnView {
  if (outcome.ok) {
    return { kind: "returned", bookReturn: outcome.data };
  }
  const { failure } = outcome;
  return isServerFailureOrNoAnswer(failure)
    ? { kind: "failed", failure }
    : { kind: "refused", failure };
}

/** Whether Recent returns loads again after a press: after a return, and when the book may have been returned (steps 5 and 8). */
export function reloadsReturns(view: ReturnView): boolean {
  return view.kind === "returned" || view.kind === "failed";
}

/**
 * What one press of Enter or "Return" does (steps 3 and 4):
 * - `ignored`: a request still runs, so nothing is sent.
 * - `empty`: the box is empty or holds only spaces, so nothing is sent.
 * - `sent`: the barcode was sent; `answer` is what the panel shows.
 */
export type Press =
  | { kind: "ignored" }
  | { kind: "empty" }
  | { kind: "sent"; answer: Promise<ReturnView> };

/**
 * Sends returns one at a time. The decision is made at once, at the press, so
 * that a second Enter before the answer arrives sends nothing (step 4).
 */
export function createReturnSender(
  send: (barcode: string) => Promise<Outcome<BookReturn>>,
): (barcode: string) => Press {
  let running = false;
  return (barcode) => {
    if (running) {
      return { kind: "ignored" };
    }
    if (isEmptyBarcode(barcode)) {
      return { kind: "empty" };
    }
    running = true;
    // settle() turns every failure into an outcome, so the answer always arrives.
    const answer = send(barcode).then((outcome) => {
      running = false;
      return returnView(outcome);
    });
    return { kind: "sent", answer };
  };
}

/** One page of Recent returns, as the backend answered it (brief 016, part 2, step 10). */
export interface ReturnsPage {
  page: number;
  pageSize: number;
  total: number;
  returns: RecentReturn[];
}

/**
 * The state of Recent returns. While a load runs, the table keeps the page
 * that was loaded last, so that it does not flicker after each return;
 * `shown` is undefined before the first page arrives, and after a failure.
 */
export type ReturnsList =
  | { state: "loading"; shown: ReturnsPage | undefined }
  | { state: "loaded"; shown: ReturnsPage }
  | { state: "failed"; failure: Failure };

export type ReturnsEvent =
  | { kind: "load-started" }
  | {
      kind: "load-ended";
      query: { page: number; pageSize: number };
      outcome: Outcome<RecentReturnPage>;
    };

export const loadingReturns: ReturnsList = {
  state: "loading",
  shown: undefined,
};

export function nextReturns(
  list: ReturnsList,
  event: ReturnsEvent,
): ReturnsList {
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
          returns: outcome.data.returns,
        },
      }
    : { state: "failed", failure: outcome.failure };
}

/** One row of Recent returns, with every value as staff see it (step 2). */
export interface ReturnRow {
  key: string;
  /** The title's Koha number, for the cover cell (brief 012). */
  titleId: string | null;
  returnedAt: string;
  title: string;
  barcode: string;
  patron: string;
  dueDate: string;
}

/**
 * The rows in the order of the answer, newest first as the backend gives them.
 * A return has no identifier in the answer, so its key is made from its own
 * values, and stays the same when newer returns are added on top: React then
 * keeps the earlier rows and their covers. Two returns with the same values
 * are told apart by a count.
 */
export function returnRows(
  returns: RecentReturn[],
  timeZone?: string,
): ReturnRow[] {
  const seen = new Map<string, number>();
  return returns.map((recent) => {
    const values = [
      recent.returnedAt,
      recent.barcode ?? "",
      recent.bibliographicRecordId ?? "",
      recent.patron?.id ?? "",
    ].join("|");
    const count = seen.get(values) ?? 0;
    seen.set(values, count + 1);
    return returnRow(recent, `${values}|${String(count)}`, timeZone);
  });
}

function returnRow(
  recent: RecentReturn,
  key: string,
  timeZone: string | undefined,
): ReturnRow {
  return {
    key,
    titleId: recent.bibliographicRecordId,
    returnedAt: formatDateTime(recent.returnedAt, timeZone),
    title: shown(recent.title),
    barcode: shown(recent.barcode),
    patron: personText(recent.patron),
    dueDate: formatDate(recent.dueDate, timeZone),
  };
}
