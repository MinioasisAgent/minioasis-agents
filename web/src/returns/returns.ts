import { isServerFailureOrNoAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { plainText, titlePageLink, type LinkCell } from "@/lib/links";
import { isEmptyBarcode } from "@/loans/loans";
import { dash, patronLink } from "@/patrons/display";
import type { BookReturn, RecentReturn, Reservation } from "./answers";

/**
 * What the return page shows (brief 008, part 2). This is presentation only:
 * whether a book may be returned, whether it is reserved, and the order of
 * the recent returns are all the backend's.
 */

export const mayHaveBeenReturnedSentence =
  "The book may have been checked in. Look for it in Recent check-ins. If it is not there, scan it again.";

/**
 * The sentence after a server failure on the home page, whose card has no
 * list of recent returns (brief 043, part 2, step 2).
 */
export const mayHaveBeenReturnedHomeSentence =
  "The book may have been checked in. Look for it in Recent check-ins on the page Check in. If it is not there, scan it again.";

/** The sentence after a failure when Damaged was ticked (brief 044, part 2, step 6). */
export const mayHaveBeenReturnedDamagedSentence =
  "The book may have been checked in and marked damaged. Look for it in Recent check-ins. If it is not there, tick Damaged and scan it again.";

/** The sentence after a failure on the home page when Damaged was ticked (brief 047, part 2, step 4). */
export const mayHaveBeenReturnedDamagedHomeSentence =
  "The book may have been checked in and marked damaged. Look for it in Recent check-ins on the page Check in. If it is not there, tick Damaged and scan it again.";

/**
 * The place that holds the return form: the page "Check in", the home page's
 * card "Check in" (brief 043, part 2, step 2), or the tab "Check in" of the
 * patron's page (brief 017, part 2, step 13).
 */
export type ReturnPlace = "returnBooks" | "home" | "patron";

/**
 * The sentence that follows a server failure, by the place and by whether
 * Damaged was ticked when the return was sent. Only the page "Check in" shows
 * Recent check-ins, so the home page and the patron's page name that page
 * (brief 017, part 2, step 13).
 */
export function mayHaveBeenReturnedSentenceFor(
  place: ReturnPlace,
  damaged: boolean,
): string {
  if (place !== "returnBooks") {
    return damaged
      ? mayHaveBeenReturnedDamagedHomeSentence
      : mayHaveBeenReturnedHomeSentence;
  }
  return damaged
    ? mayHaveBeenReturnedDamagedSentence
    : mayHaveBeenReturnedSentence;
}

/** The line of a return whose copy is damaged (brief 044, part 2, steps 3 and 4). */
export const markedDamagedLine = "The copy is marked damaged.";

/** "Late by 1 day." or "Late by {n} days." (brief 044, part 2, step 3). */
export function lateByLine(daysLate: number): string {
  return `Late by ${String(daysLate)} ${daysLate === 1 ? "day" : "days"}.`;
}

export const noReturnsMessage = "No check-ins yet.";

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

function shown(value: string | null): string {
  return value === null || value === "" ? dash : value;
}

/**
 * What the panel says about a reservation (step 6):
 * - `set-aside`: Koha set the book aside; shown in bold. `parts` are the
 *   line's texts in order: "Reserved for ", the reader, which opens the
 *   reader's page (brief 052, decision 5), and ". Put it on the reservation
 *   shelf.".
 * - `not-set-aside`: Koha found a reservation and did not set the book aside;
 *   shown in bold red, as an internal error with the trace identifier.
 */
export type ReservationLine =
  | { kind: "set-aside"; parts: LinkCell[] }
  | { kind: "not-set-aside"; text: string };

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
  const reader = patronLink(reservation.reader);
  return {
    kind: "set-aside",
    parts:
      reader.text === dash
        ? [plainText("Reserved. Put it on the reservation shelf.")]
        : [
            plainText("Reserved for "),
            reader,
            plainText(". Put it on the reservation shelf."),
          ],
  };
}

/** One labelled value of the panel "Checked in". */
export interface PanelRow {
  label: string;
  /** The value, which opens the page of its title or patron when the answer holds its id (brief 052, part 2, step 4). */
  value: LinkCell;
}

/**
 * The colour of the panel "Checked in" (brief 044, part 2, step 3): green for
 * a return on time of a copy that is not damaged, yellow for a return on time
 * of a damaged copy, and red for a late return.
 */
export type ReturnedTone = "on-time" | "damaged" | "late";

/** The panel "Checked in" (brief 008, steps 5 and 6, and brief 044, part 2, steps 3 and 4). */
export interface ReturnedPanel {
  tone: ReturnedTone;
  heading: "Checked in" | "Checked in late";
  /** The extra lines under the heading, in order. */
  notes: string[];
  rows: PanelRow[];
  reservation: ReservationLine | undefined;
}

/** The row "Patron", which opens the patron's page (brief 049, part 2, step 2). */
function patronRow(patron: BookReturn["patron"]): PanelRow {
  return { label: "Patron", value: patronLink(patron) };
}

/**
 * The panel follows only the answer's `daysLate` and `damaged`: the backend
 * decides whether a return is late and whether the copy is damaged (brief
 * 044, decision 6).
 */
export function returnedPanel(
  bookReturn: BookReturn,
  timeZone?: string,
): ReturnedPanel {
  const late = bookReturn.daysLate > 0;
  const titleId = bookReturn.bibliographicRecordId;
  const notes: string[] = [];
  if (late) {
    notes.push(lateByLine(bookReturn.daysLate));
  }
  if (bookReturn.damaged) {
    notes.push(markedDamagedLine);
  }
  let tone: ReturnedTone = "on-time";
  if (late) {
    tone = "late";
  } else if (bookReturn.damaged) {
    tone = "damaged";
  }
  return {
    tone,
    heading: late ? "Checked in late" : "Checked in",
    notes,
    rows: [
      {
        label: "Title",
        value: titlePageLink(titleId, shown(bookReturn.title)),
      },
      {
        label: "Barcode",
        value: titlePageLink(titleId, shown(bookReturn.barcode)),
      },
      patronRow(bookReturn.patron),
      {
        label: "Due date",
        value: plainText(formatDate(bookReturn.dueDate, timeZone)),
      },
    ],
    reservation: reservationLine(bookReturn.reservation),
  };
}

/**
 * The result panel above Recent check-ins:
 * - `none`: nothing, before the first return and while a request runs.
 * - `returned`: the book was returned (steps 5 and 6).
 * - `refused`: a Problem Details answer that says nothing was returned, such
 *   as "Not on loan", "Book not found", and "Check-in refused" (step 7).
 * - `failed`: a server failure or no usable answer, after which the book may
 *   have been returned (step 8); `sentence` follows the failure (brief 044,
 *   part 2, step 6).
 */
export type ReturnView =
  | { kind: "none" }
  | { kind: "returned"; bookReturn: BookReturn }
  | { kind: "refused"; failure: Failure }
  | { kind: "failed"; failure: Failure; sentence: string };

/**
 * `damaged` is whether Damaged was ticked when the return was sent (brief
 * 044, part 2, step 6). `place` chooses the sentence after a server failure
 * (brief 043, part 2, step 2, and brief 047, part 2, step 4).
 */
export function returnView(
  outcome: Outcome<BookReturn>,
  damaged: boolean,
  place: ReturnPlace = "returnBooks",
): ReturnView {
  if (outcome.ok) {
    return { kind: "returned", bookReturn: outcome.data };
  }
  const { failure } = outcome;
  return isServerFailureOrNoAnswer(failure)
    ? {
        kind: "failed",
        failure,
        sentence: mayHaveBeenReturnedSentenceFor(place, damaged),
      }
    : { kind: "refused", failure };
}

/** Whether Recent check-ins loads again after a press: after a return, and when the book may have been returned (steps 5 and 8). */
export function reloadsReturns(view: ReturnView): boolean {
  return view.kind === "returned" || view.kind === "failed";
}

/**
 * What one press of Enter or "Check in" does (steps 3 and 4):
 * - `ignored`: a request still runs, so nothing is sent.
 * - `empty`: the box is empty or holds only spaces, so nothing is sent, and
 *   Damaged keeps its state (brief 044, part 2, step 2).
 * - `sent`: the barcode and the state of Damaged were sent; `answer` is what
 *   the panel shows. Damaged then unticks itself, whatever the answer.
 */
export type Press =
  | { kind: "ignored" }
  | { kind: "empty" }
  | { kind: "sent"; answer: Promise<ReturnView> };

/**
 * Sends returns one at a time. The decision is made at once, at the press, so
 * that a second Enter before the answer arrives sends nothing (step 4).
 * `place` is passed to `returnView`.
 */
export function createReturnSender(
  send: (barcode: string, damaged: boolean) => Promise<Outcome<BookReturn>>,
  place: ReturnPlace = "returnBooks",
): (barcode: string, damaged: boolean) => Press {
  let running = false;
  return (barcode, damaged) => {
    if (running) {
      return { kind: "ignored" };
    }
    if (isEmptyBarcode(barcode)) {
      return { kind: "empty" };
    }
    running = true;
    // settle() turns every failure into an outcome, so the answer always arrives.
    const answer = send(barcode, damaged).then((outcome) => {
      running = false;
      return returnView(outcome, damaged, place);
    });
    return { kind: "sent", answer };
  };
}

/**
 * The state of Damaged after a press: unticked after every return that is
 * sent, whatever its answer, so that the mark never carries over to the next
 * book; unchanged when nothing is sent (brief 044, part 2, step 2).
 */
export function damagedAfterPress(press: Press, damaged: boolean): boolean {
  return press.kind === "sent" ? false : damaged;
}

/** One row of Recent check-ins, with every value as staff see it (step 2). */
export interface ReturnRow {
  key: string;
  /** The title's Koha number, for the cover cell (brief 012). */
  titleId: string | null;
  returnedAt: string;
  /** The title and the barcode, which open the title's page (brief 052, part 2, step 2). */
  title: LinkCell;
  barcode: LinkCell;
  /** "{name} ({card number})", which opens the patron's page (brief 049, part 2, step 2). */
  patron: LinkCell;
  dueDate: string;
  /** Whether the book was returned late, so that its row is light red (brief 044, part 2, step 7). */
  late: boolean;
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
    title: titlePageLink(recent.bibliographicRecordId, shown(recent.title)),
    barcode: titlePageLink(recent.bibliographicRecordId, shown(recent.barcode)),
    patron: patronLink(recent.patron),
    dueDate: formatDate(recent.dueDate, timeZone),
    late: recent.daysLate > 0,
  };
}
