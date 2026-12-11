import { useEffect, useReducer, useRef, useState } from "react";
import { Link } from "react-router";
import { FailureAlert } from "@/components/FailureAlert";
import { PagingLine } from "@/components/PagingLine";
import { ResizableTable, type TableColumn } from "@/components/ResizableTable";
import { Button } from "@/components/ui/button";
import { TableBody, TableCell, TableRow } from "@/components/ui/table";
import { useWindowPageSize } from "@/lib/useWindowPageSize";
import { loadReadyReservations } from "@/reservations/reservationApi";
import {
  loadingReady,
  nextReady,
  noReadyMessage,
  readyIntro,
  readyRows,
  readyTotalLine,
  type ReadyPage,
} from "@/reservations/reservations";

/**
 * A row holds one line of text: the line (20px), the cell's 6px above and
 * below it (brief 015, part 2, step 2), and the row's 1px line.
 */
const rowHeight = 20 + 2 * 6 + 1;

/** The columns of "Ready for pickup", with their normal widths (FE-009). */
const readyColumns: TableColumn[] = [
  { key: "title", header: "Title", width: 320 },
  { key: "barcode", header: "Barcode", width: 160 },
  { key: "patron", header: "Patron", width: 256 },
  { key: "mobile", header: "Mobile", width: 140 },
  { key: "readySince", header: "Ready since", width: 120 },
  { key: "lastDay", header: "Last day", width: 120 },
];

/**
 * The page "Ready for pickup", `/ready-for-pickup` (brief 023, part 2,
 * steps 7 to 9): one page of the books that Koha has set aside, earliest
 * last day first, sized to the window (FE-008).
 */
export function ReadyForPickupPage() {
  const [list, dispatch] = useReducer(nextReady, loadingReady);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState<number>();
  // Each "Try again" has its own number, which loads the page again.
  const [load, setLoad] = useState(0);
  const listArea = useRef<HTMLDivElement>(null);

  // The page size fits the window; a changed size starts again at page 1 (FE-008).
  useWindowPageSize(listArea, rowHeight, (size) => {
    if (size !== pageSize) {
      setPageSize(size);
      setPage(1);
    }
  });

  useEffect(() => {
    if (pageSize === undefined) {
      return undefined;
    }
    // A new load, and leaving the page, abort the load that runs, so that
    // only the answer of the latest load is shown.
    const query = { page, pageSize };
    const controller = new AbortController();
    dispatch({ kind: "load-started" });
    void loadReadyReservations(query, controller.signal).then((outcome) => {
      if (!controller.signal.aborted) {
        dispatch({ kind: "load-ended", query, outcome });
      }
    });
    return () => {
      controller.abort();
    };
  }, [page, pageSize, load]);

  const shown = list.state === "failed" ? undefined : list.shown;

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
  } else if (shown === undefined) {
    // Before the first page arrives, the table shows its headings and no row.
    content = <ReadyTable shown={undefined} busy />;
  } else if (shown.total === 0) {
    content = <p className="text-body">{noReadyMessage}</p>;
  } else {
    content = (
      <div className="flex flex-col gap-3">
        <ReadyTable shown={shown} busy={list.state === "loading"} />
        <PagingLine
          list={{ ...shown, rowCount: shown.reservations.length }}
          onPage={setPage}
        />
      </div>
    );
  }

  return (
    <div className="flex flex-col gap-4">
      <div className="flex items-baseline gap-4">
        <h1 className="text-page-title">Ready for pickup</h1>
        {shown !== undefined && (
          <p className="text-body font-medium tabular-nums">
            {readyTotalLine(shown.total)}
          </p>
        )}
      </div>
      <p className="max-w-3xl text-body text-muted-foreground">{readyIntro}</p>
      <div ref={listArea}>{content}</div>
    </div>
  );
}

function ReadyTable({
  shown,
  busy,
}: {
  shown: ReadyPage | undefined;
  busy: boolean;
}) {
  return (
    <ResizableTable
      storageKey="readyForPickup"
      columns={readyColumns}
      aria-busy={busy || undefined}
    >
      <TableBody>
        {shown !== undefined &&
          readyRows(shown.reservations).map((row) => (
            <TableRow key={row.key}>
              <TableCell className="font-medium">{row.title}</TableCell>
              <TableCell>{row.barcode}</TableCell>
              <TableCell>
                {row.patron.link === undefined ? (
                  row.patron.name
                ) : (
                  <>
                    <Link
                      to={row.patron.link}
                      className="font-medium text-brand underline-offset-4 hover:underline"
                    >
                      {row.patron.name}
                    </Link>
                    <span className="tabular-nums">{row.patron.card}</span>
                  </>
                )}
              </TableCell>
              <TableCell className="tabular-nums">{row.mobile}</TableCell>
              <TableCell className="tabular-nums">{row.readySince}</TableCell>
              <TableCell className="tabular-nums">{row.lastDay}</TableCell>
            </TableRow>
          ))}
      </TableBody>
    </ResizableTable>
  );
}
