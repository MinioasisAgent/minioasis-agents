import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { dateTimeText } from "@/lib/dateTime";
import { formatCount } from "@/lib/paging";
import { dash, formatCardNumber } from "@/patrons/display";
import { titlePath } from "@/titles/saveTitle";
import type {
  HistoryChoice,
  HistoryEvent,
  HistoryKind,
  HistoryOrder,
  HistoryPage,
  HistoryPatron,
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
 * the order; and two dates `YYYY-MM-DD` or "" for none.
 */
export interface HistoryFilters {
  events: readonly HistoryChoice[];
  order: HistoryOrder;
  from: string;
  to: string;
}

export const noFilters: HistoryFilters = {
  events: [],
  order: "newestFirst",
  from: "",
  to: "",
};

export function sameFilters(a: HistoryFilters, b: HistoryFilters): boolean {
  return (
    a.events.length === b.events.length &&
    a.events.every((event, index) => event === b.events[index]) &&
    a.order === b.order &&
    a.from === b.from &&
    a.to === b.to
  );
}

/** The request for one page of the history with the filters `filters`. No events means every event; an empty date is sent as null. */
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
    page,
    pageSize,
  };
}

/** "Total: 1,284 events" above the table (step 2). */
export function historyTotalLine(total: number): string {
  return `Total: ${formatCount(total)} ${total === 1 ? "event" : "events"}`;
}

/** One page of the history, as the backend answered it. */
export interface HistoryShown {
  page: number;
  pageSize: number;
  total: number;
  events: HistoryEvent[];
}

/**
 * The state of the table. While a load runs, the table keeps the page that
 * was loaded last; `shown` is undefined before the first page arrives, and
 * after a refusal or a failure.
 * - `invalid`: a 400 answer, such as the refusal of a "From" date after the
 *   "To" date (part 3, rule 2), shown under the filters (step 4).
 * - `failed`: any other failure, shown with "Try again" (step 5).
 */
export type HistoryList =
  | { state: "loading"; shown: HistoryShown | undefined }
  | { state: "loaded"; shown: HistoryShown }
  | { state: "invalid"; failure: Failure & { kind: "problem" } }
  | { state: "failed"; failure: Failure };

export type HistoryListEvent =
  | { kind: "load-started" }
  | {
      kind: "load-ended";
      query: { page: number; pageSize: number };
      outcome: Outcome<HistoryPage>;
    };

export const loadingHistory: HistoryList = {
  state: "loading",
  shown: undefined,
};

export function nextHistory(
  list: HistoryList,
  event: HistoryListEvent,
): HistoryList {
  if (event.kind === "load-started") {
    return {
      state: "loading",
      shown:
        list.state === "loading" || list.state === "loaded"
          ? list.shown
          : undefined,
    };
  }
  const { outcome, query } = event;
  if (outcome.ok) {
    return {
      state: "loaded",
      shown: {
        ...query,
        total: outcome.data.total,
        events: outcome.data.events,
      },
    };
  }
  const { failure } = outcome;
  return failure.kind === "problem" && failure.status === 400
    ? { state: "invalid", failure }
    : { state: "failed", failure };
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

/** The column Title: the title, which opens the title's page while Koha still holds it (step 2). */
export function titleCell(event: HistoryEvent): LinkCell {
  return {
    link: event.titleId === null ? undefined : titlePath(event.titleId),
    text: shown(event.title),
  };
}

/**
 * The column Patron: "{card number} {last name}, {first name}", with the card
 * number shown with at least four digits, which opens the patron's page
 * (step 2). The backend sends the name as "{last name}, {first name}".
 */
export function patronCell(patron: HistoryPatron | null): LinkCell {
  if (patron === null) {
    return { link: undefined, text: dash };
  }
  const card =
    patron.cardNumber === null || patron.cardNumber === ""
      ? ""
      : formatCardNumber(patron.cardNumber);
  const text = [card, patron.name?.trim() ?? ""]
    .filter((part) => part !== "")
    .join(" ");
  return {
    link: `/patrons/${encodeURIComponent(patron.id)}`,
    text: text === "" ? dash : text,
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
    patron: patronCell(event.patron),
  }));
}
