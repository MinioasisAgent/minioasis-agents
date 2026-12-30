import type {
  HistoryEvent,
  HistoryKind,
  HistorySearch,
} from "@/history/answers";
import { eventWords, titleCell } from "@/history/history";
import type { LinkCell } from "@/lib/links";
import { timeOfDateTime } from "@/lib/dateTime";
import type { Loaded } from "@/lib/load";
import { formatCount } from "@/lib/paging";
import { dash, patronLink } from "@/patrons/display";
import type { ReadyReservation } from "@/reservations/answers";

/**
 * What the home page, `/`, shows (brief 043, part 2). This is presentation
 * only: which events happened today, the totals, and which books are ready
 * for pickup are all the backend's.
 */

/** The rows of "Today at the desk" (step 4). */
export const deskRowCount = 8;

/** The rows of "Ready for pickup" (step 5). */
export const readyRowCount = 5;

export const nothingYetTodayMessage = "Nothing yet today.";

/** What a count shows while it loads (step 3). */
export const countLoadingText = dash;

/** What a count shows when it cannot be loaded (step 3). */
export const countNotAvailableText = "Not available";

/**
 * Today's date on the staff computer's clock, `YYYY-MM-DD` (part 3, rule 1).
 * The backend reads it as a whole day in the library's time zone.
 */
export function todayText(now: Date): string {
  const month = String(now.getMonth() + 1).padStart(2, "0");
  const day = String(now.getDate()).padStart(2, "0");
  return `${String(now.getFullYear())}-${month}-${day}`;
}

/** The date under the heading, such as "Saturday, 19 December 2026" (step 1). */
export function longDateText(now: Date): string {
  const parts = new Intl.DateTimeFormat("en-GB", {
    weekday: "long",
    day: "numeric",
    month: "long",
    year: "numeric",
  }).formatToParts(now);
  const part = (type: Intl.DateTimeFormatPartTypes) =>
    parts.find((each) => each.type === type)?.value ?? "";
  return `${part("weekday")}, ${part("day")} ${part("month")} ${part("year")}`;
}

/** The counts of step 3 that come from the history. */
export type CountedEvent = "checkedOut" | "returned";

/** The request whose total is the count of one event on the day `today`, for every patron and every copy (part 3, and brief 053, part 3). */
export function countSearch(event: CountedEvent, today: string): HistorySearch {
  return {
    events: [event],
    order: "newestFirst",
    from: today,
    to: today,
    cardNumber: null,
    title: null,
    barcode: null,
    page: 1,
    pageSize: 1,
  };
}

/** The request for "Today at the desk" on the day `today`, for every patron and every copy (part 3, brief 049, part 3, and brief 053, part 3). */
export function deskSearch(today: string): HistorySearch {
  return {
    events: ["checkedOut", "returned", "renewed"],
    order: "newestFirst",
    from: today,
    to: today,
    cardNumber: null,
    title: null,
    barcode: null,
    page: 1,
    pageSize: deskRowCount,
  };
}

/** What a count card shows: a dash while it loads, the number, or "Not available" (step 3). */
export function countText(count: Loaded<number>): string {
  if (count.state === "failed") {
    return countNotAvailableText;
  }
  return count.data === undefined ? countLoadingText : formatCount(count.data);
}

/** One row of "Today at the desk", with every value as staff see it (step 4). */
export interface DeskRow {
  key: string;
  time: string;
  /** Which icon stands beside the event (brief 015, part 2, step 7). */
  kind: HistoryKind;
  event: string;
  title: LinkCell;
  patron: LinkCell;
}

/** The rows in the order of the answer, newest first. A row's key is its place in the table, as on History. */
export function deskRows(events: readonly HistoryEvent[]): DeskRow[] {
  return events.map((event, index) => ({
    key: `${String(index)}|${event.at}`,
    time: timeOfDateTime(event.at),
    kind: event.kind,
    event: eventWords[event.kind],
    title: titleCell(event),
    patron: patronLink(event.patron),
  }));
}

/** One row of the card "Ready for pickup", with every value as staff see it (step 5). */
export interface ReadyHomeRow {
  key: string;
  title: LinkCell;
  /** "{name} ({card number})", which opens the patron's page (brief 049, part 2, step 5). */
  patron: LinkCell;
  mobile: string;
  pickUpBy: string;
}

function shown(value: string | null | undefined): string {
  return value === null || value === undefined || value === "" ? dash : value;
}

/** The rows in the order of the page "Ready for pickup", earliest last day first. */
export function readyHomeRows(
  reservations: readonly ReadyReservation[],
): ReadyHomeRow[] {
  return reservations.map((reservation) => ({
    key: reservation.id,
    title: titleCell(reservation),
    patron: patronLink(reservation.patron),
    mobile: shown(reservation.patron?.mobile),
    pickUpBy: shown(reservation.lastDay),
  }));
}

/** The link in the heading of "Ready for pickup", "See all {N}" (step 5). */
export function seeAllText(total: number): string {
  return `See all ${formatCount(total)}`;
}

/**
 * The text that "Find a title" hands to its list, or `undefined` when the
 * field is empty or holds only white space, which opens nothing (part 3,
 * rule 3). The text goes as staff typed it, as it would in the list's own
 * field. "Find a patron" searches by card number instead (brief 047).
 */
export function findText(text: string): string | undefined {
  return text.trim() === "" ? undefined : text;
}
