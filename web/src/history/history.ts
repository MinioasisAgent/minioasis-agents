import type { Failure } from "@/api/failure";
import { dateTimeText } from "@/lib/dateTime";
import { formatCount } from "@/lib/paging";
import { dash, patronLink } from "@/patrons/display";
import { titlePath } from "@/titles/saveTitle";
import type {
  HistoryChoice,
  HistoryEvent,
  HistoryKind,
  HistoryOrder,
  HistorySearch,
} from "./answers";

/**
 * What the page "History" shows (brief 034, part 2, steps 1 to 5, and brief
 * 035, part 4). This is presentation only: which log rows are events, their
 * order, the total, and the check of the dates are the backend's.
 */

export const noEventsMessage = "No events match.";

/** The words of each event (step 3). */
export const eventWords: Readonly<Record<HistoryKind, string>> = {
  checkedOut: "Checked out",
  returned: "Returned",
  renewed: "Renewed",
  titleAdded: "Title added",
  copyAdded: "Copy added",
  markedLost: "Marked lost",
  markedFound: "Marked found",
  copyRemoved: "Copy removed",
  titleRemoved: "Title removed",
};

/** What the box "Event" shows in grey while no event is chosen (brief 035, step 7). */
export const allEventsText = "All events";

/** What the open list of "Event" shows when no choice matches the typed text. */
export const noEventMatchText = "No event matches this search.";

/**
 * The choices of the box "Event" (brief 034, step 4, and brief 035, step 7):
 * the events of step 3, with "Marked lost" and "Marked found" as one choice.
 */
export const eventChoices: readonly { id: HistoryChoice; name: string }[] = [
  { id: "checkedOut", name: eventWords.checkedOut },
  { id: "returned", name: eventWords.returned },
  { id: "renewed", name: eventWords.renewed },
  { id: "titleAdded", name: eventWords.titleAdded },
  { id: "copyAdded", name: eventWords.copyAdded },
  { id: "lostOrFound", name: "Lost or found" },
  { id: "copyRemoved", name: eventWords.copyRemoved },
  { id: "titleRemoved", name: eventWords.titleRemoved },
];

/** The chosen events among `ids`, in the order chosen; an id that is not a choice is left out. */
export function chosenEvents(ids: readonly string[]): HistoryChoice[] {
  return ids.flatMap((id) => {
    const choice = eventChoices.find((each) => each.id === id);
    return choice === undefined ? [] : [choice.id];
  });
}

/** The choices of the list "Order" (brief 035, step 8); the first is chosen when the page opens. */
export const orderChoices: readonly { value: HistoryOrder; label: string }[] = [
  { value: "newestFirst", label: "Newest first" },
  { value: "oldestFirst", label: "Oldest first" },
];

/** The choice of the list "Order" whose value is `value`, or "Newest first" for a value that the list does not hold. */
export function orderChoice(value: string): HistoryOrder {
  return (
    orderChoices.find((choice) => choice.value === value)?.value ??
    "newestFirst"
  );
}

/**
 * The filters as staff set them: the chosen events, none for every event;
 * the order; two dates `YYYY-MM-DD` or "" for none; and the card number last
 * applied with Enter, or "" for every patron (brief 049, part 2, step 8).
 */
export interface HistoryFilters {
  events: readonly HistoryChoice[];
  order: HistoryOrder;
  from: string;
  to: string;
  cardNumber: string;
}

export const noFilters: HistoryFilters = {
  events: [],
  order: "newestFirst",
  from: "",
  to: "",
  cardNumber: "",
};

export function sameFilters(a: HistoryFilters, b: HistoryFilters): boolean {
  return (
    a.events.length === b.events.length &&
    a.events.every((event, index) => event === b.events[index]) &&
    a.order === b.order &&
    a.from === b.from &&
    a.to === b.to &&
    a.cardNumber === b.cardNumber
  );
}

/**
 * The request for one page of the history with the filters `filters`. No
 * events means every event; an empty date is sent as null, and so is an
 * empty card number, for every patron (brief 049, part 3).
 */
export function historySearch(
  filters: HistoryFilters,
  page: number,
  pageSize: number,
): HistorySearch {
  return {
    events: [...filters.events],
    order: filters.order,
    from: filters.from === "" ? null : filters.from,
    to: filters.to === "" ? null : filters.to,
    cardNumber: filters.cardNumber === "" ? null : filters.cardNumber,
    page,
    pageSize,
  };
}

/** The line under the field "Card number" (brief 049, part 2, step 6). */
export const cardNumberHint =
  "Shows only this patron's checkouts, returns, and renewals.";

/**
 * What Enter in the field "Card number" does (brief 049, part 2, steps 7 to
 * 9, and rule 6):
 * - `not-digits`: the text, without the white space around it, holds
 *   something other than the digits 0 to 9, so nothing is sent and the
 *   field shows `notDigitsMessage`.
 * - `applied`: the filters with the trimmed text as their card number, ""
 *   for an empty field, which shows every patron again. The page then shows
 *   page 1. The backend removes the leading zeros.
 */
export type CardNumberEnter =
  { kind: "not-digits" } | { kind: "applied"; filters: HistoryFilters };

export function enterCardNumber(
  filters: HistoryFilters,
  text: string,
): CardNumberEnter {
  const cardNumber = text.trim();
  if (cardNumber !== "" && !/^[0-9]+$/.test(cardNumber)) {
    return { kind: "not-digits" };
  }
  return { kind: "applied", filters: { ...filters, cardNumber } };
}

/**
 * Whether the backend answered that no patron has the card number (brief
 * 049, part 2, step 10): the field then shows the backend's text, and the
 * table no rows and "Total: 0 events".
 */
export function isNoPatron(
  failure: Failure,
): failure is Failure & { kind: "problem" } {
  return (
    failure.kind === "problem" &&
    failure.status === 404 &&
    failure.code === "history.patron_not_found"
  );
}

/** "Total: 1,284 events" above the table (step 2). */
export function historyTotalLine(total: number): string {
  return `Total: ${formatCount(total)} ${total === 1 ? "event" : "events"}`;
}

/** A cell that links to a page when the record is known, and shows a dash for a value that is not known. */
export interface LinkCell {
  /** The page that the cell opens, or undefined for no link. */
  link: string | undefined;
  text: string;
}

function shown(value: string | null): string {
  return value === null || value === "" ? dash : value;
}

/**
 * The column Title: the title, which opens the title's page while Koha still
 * holds it (step 2). The home page's tables use it too (brief 043, part 2,
 * steps 4 and 5).
 */
export function titleCell(
  event: Pick<HistoryEvent, "titleId" | "title">,
): LinkCell {
  return {
    link: event.titleId === null ? undefined : titlePath(event.titleId),
    text: shown(event.title),
  };
}

/** One row of the table, with every value as staff see it (step 2). */
export interface HistoryRow {
  key: string;
  when: string;
  event: string;
  title: LinkCell;
  barcode: string;
  patron: LinkCell;
}

/**
 * The rows in the order of the answer, which is the chosen order (brief
 * 035, step 8). An event has no identifier in the answer, and a new page
 * replaces every row, so a row's key is its place on the page.
 */
export function historyRows(events: readonly HistoryEvent[]): HistoryRow[] {
  return events.map((event, index) => ({
    key: `${String(index)}|${event.at}`,
    when: dateTimeText(event.at),
    event: eventWords[event.kind],
    title: titleCell(event),
    barcode: shown(event.barcode),
    patron: patronLink(event.patron),
  }));
}
