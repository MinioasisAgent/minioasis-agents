import { useEffect, useId, useReducer, useRef, useState } from "react";
import { Link } from "react-router";
import { FailureAlert } from "@/components/FailureAlert";
import { PagingLine } from "@/components/PagingLine";
import { ResizableTable, type TableColumn } from "@/components/ResizableTable";
import { ChoicesBox } from "@/components/ChoicesBox";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import {
  NativeSelect,
  NativeSelectOption,
} from "@/components/ui/native-select";
import { TableBody, TableCell, TableRow } from "@/components/ui/table";
import { searchHistory } from "@/history/historyApi";
import {
  allEventsText,
  chosenEvents,
  eventChoices,
  historyRows,
  historySearch,
  historyTotalLine,
  loadingHistory,
  nextHistory,
  noEventsMessage,
  noEventMatchText,
  noFilters,
  orderChoice,
  orderChoices,
  sameFilters,
  type HistoryFilters,
  type HistoryShown,
  type LinkCell,
} from "@/history/history";
import { rowNumber } from "@/lib/paging";
import { typingDelayMs } from "@/lib/searchList";
import { useWindowPageSize } from "@/lib/useWindowPageSize";

/**
 * A row holds one line of text: the line (20px), the cell's 6px above and
 * below it (brief 015, part 2, step 2), and the row's 1px line.
 */
const rowHeight = 20 + 2 * 6 + 1;

/** The columns of the history, each as wide as its content (FE-009). */
const historyColumns: TableColumn[] = [
  { key: "number", header: "#", className: "text-right" },
  { key: "when", header: "When" },
  { key: "event", header: "Event" },
  { key: "title", header: "Title" },
  { key: "barcode", header: "Barcode" },
  { key: "patron", header: "Patron" },
];

const linkClassName =
  "font-medium text-brand underline-offset-4 hover:underline";

/**
 * The page "History", `/history` (brief 034, part 2, steps 1 to 5, and brief
 * 035, part 4): one page of what happened in the library, in the chosen
 * order, sized to the window (FE-008), with the filters "Event", "Order",
 * "From", and "To".
 */
export function HistoryPage() {
  const [list, dispatch] = useReducer(nextHistory, loadingHistory);
  // What the filters show, and what the table was last asked for. A change of
  // "Event" or "Order" applies at once; a change of a date applies once staff
  // stop typing, so that a date that is only half typed is not sent.
  const [filters, setFilters] = useState<HistoryFilters>(noFilters);
  const [applied, setApplied] = useState<HistoryFilters>(noFilters);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState<number>();
  // Each "Try again" has its own number, which loads the page again.
  const [load, setLoad] = useState(0);
  const listArea = useRef<HTMLDivElement>(null);
  const formId = useId();
  const refusalId = `${formId}-refusal`;

  // The page size fits the window; a changed size starts again at page 1 (FE-008).
  useWindowPageSize(listArea, rowHeight, (size) => {
    if (size !== pageSize) {
      setPageSize(size);
      setPage(1);
    }
  });

  // A change of "Event" or "Order" applies at once and shows page 1 (brief
  // 034, step 4, and brief 035, step 9).
  function change(next: HistoryFilters) {
    setFilters(next);
    setApplied(next);
    setPage(1);
  }

  useEffect(() => {
    if (sameFilters(filters, applied)) {
      return undefined;
    }
    const timer = setTimeout(() => {
      setApplied(filters);
      setPage(1);
    }, typingDelayMs);
    return () => {
      clearTimeout(timer);
    };
  }, [filters, applied]);

  useEffect(() => {
    if (pageSize === undefined) {
      return undefined;
    }
    // A new load, and leaving the page, abort the load that runs, so that
    // only the answer of the latest load is shown.
    const query = { page, pageSize };
    const controller = new AbortController();
    dispatch({ kind: "load-started" });
    void searchHistory(
      historySearch(applied, page, pageSize),
      controller.signal,
    ).then((outcome) => {
      if (!controller.signal.aborted) {
        dispatch({ kind: "load-ended", query, outcome });
      }
    });
    return () => {
      controller.abort();
    };
  }, [applied, page, pageSize, load]);

  const shown =
    list.state === "loading" || list.state === "loaded"
      ? list.shown
      : undefined;
  const refusal = list.state === "invalid" ? list.failure : undefined;

  let content;
  if (list.state === "failed") {
    content = (
      <div className="flex flex-col items-start gap-4">
        <FailureAlert failure={list.failure} />
        <Button
          variant="outline"
          onClick={() => {
            setLoad((count) => count + 1);
          }}
        >
          Try again
        </Button>
      </div>
    );
  } else if (list.state === "invalid") {
    // The refusal shows under the filters, and the table shows nothing.
    content = undefined;
  } else if (shown === undefined) {
    // Before the first page arrives, the table shows its headings and no row.
    content = <HistoryTable shown={undefined} busy />;
  } else if (shown.total === 0) {
    content = <p className="text-body">{noEventsMessage}</p>;
  } else {
    content = (
      <div className="flex flex-col gap-3">
        <HistoryTable shown={shown} busy={list.state === "loading"} />
        <PagingLine
          list={{ ...shown, rowCount: shown.events.length }}
          onPage={setPage}
        />
      </div>
    );
  }

  return (
    <div className="flex flex-col gap-4">
      <div className="flex items-baseline gap-4">
        <h1 className="text-page-title">History</h1>
        {shown !== undefined && (
          <p className="text-body font-medium tabular-nums">
            {historyTotalLine(shown.total)}
          </p>
        )}
      </div>

      <div
        role="search"
        aria-label="Filter the history"
        className="flex flex-col gap-1.5"
      >
        <div className="flex flex-wrap items-end gap-4">
          <div className="flex flex-col gap-1.5">
            <Label htmlFor={`${formId}-event`}>Event</Label>
            <ChoicesBox
              className="w-80"
              choices={eventChoices}
              values={filters.events}
              onChange={(ids) => {
                change({ ...filters, events: chosenEvents(ids) });
              }}
              input={{ id: `${formId}-event` }}
              // "All events" shows only while no event is chosen (step 7).
              placeholder={
                filters.events.length === 0 ? allEventsText : undefined
              }
              noMatchText={noEventMatchText}
            />
          </div>
          <div className="flex flex-col gap-1.5">
            <Label htmlFor={`${formId}-order`}>Order</Label>
            <NativeSelect
              id={`${formId}-order`}
              className="w-40"
              value={filters.order}
              onChange={(event) => {
                change({ ...filters, order: orderChoice(event.target.value) });
              }}
            >
              {orderChoices.map((choice) => (
                <NativeSelectOption key={choice.value} value={choice.value}>
                  {choice.label}
                </NativeSelectOption>
              ))}
            </NativeSelect>
          </div>
          <div className="flex flex-col gap-1.5">
            <Label htmlFor={`${formId}-from`}>From</Label>
            <Input
              id={`${formId}-from`}
              type="date"
              value={filters.from}
              aria-invalid={refusal !== undefined || undefined}
              aria-describedby={refusal === undefined ? undefined : refusalId}
              onChange={(event) => {
                setFilters({ ...filters, from: event.target.value });
              }}
            />
          </div>
          <div className="flex flex-col gap-1.5">
            <Label htmlFor={`${formId}-to`}>To</Label>
            <Input
              id={`${formId}-to`}
              type="date"
              value={filters.to}
              aria-invalid={refusal !== undefined || undefined}
              aria-describedby={refusal === undefined ? undefined : refusalId}
              onChange={(event) => {
                setFilters({ ...filters, to: event.target.value });
              }}
            />
          </div>
        </div>
        {refusal !== undefined && (
          <p id={refusalId} className="text-small text-destructive">
            <span className="font-medium">{refusal.title}</span>
            {refusal.detail !== undefined && ` ${refusal.detail}`}
          </p>
        )}
      </div>

      <div ref={listArea}>{content}</div>
    </div>
  );
}

function LinkedText({ cell }: { cell: LinkCell }) {
  return cell.link === undefined ? (
    cell.text
  ) : (
    <Link to={cell.link} className={linkClassName}>
      {cell.text}
    </Link>
  );
}

function HistoryTable({
  shown,
  busy,
}: {
  shown: HistoryShown | undefined;
  busy: boolean;
}) {
  return (
    <ResizableTable
      storageKey="history"
      columns={historyColumns}
      aria-busy={busy || undefined}
    >
      <TableBody>
        {shown !== undefined &&
          historyRows(shown.events).map((row, index) => (
            <TableRow key={row.key}>
              <TableCell className="text-right text-muted-foreground tabular-nums">
                {rowNumber(shown, index)}
              </TableCell>
              <TableCell className="tabular-nums">{row.when}</TableCell>
              <TableCell>{row.event}</TableCell>
              <TableCell>
                <LinkedText cell={row.title} />
              </TableCell>
              <TableCell>{row.barcode}</TableCell>
              <TableCell className="tabular-nums">
                <LinkedText cell={row.patron} />
              </TableCell>
            </TableRow>
          ))}
      </TableBody>
    </ResizableTable>
  );
}
