import { useRef, useState } from "react";
import { Link } from "react-router";
import { LoadFailure } from "@/components/LoadFailure";
import { PagingLine } from "@/components/PagingLine";
import { ResizableTable, type TableColumn } from "@/components/ResizableTable";
import { TableBody, TableCell, TableRow } from "@/components/ui/table";
import { shownData } from "@/lib/load";
import { usePagedLoad } from "@/lib/useLoad";
import { useWindowPageSize } from "@/lib/useWindowPageSize";
import type { ReadyReservationPage } from "@/reservations/answers";
import { loadReadyReservations } from "@/reservations/reservationApi";
import {
  noReadyMessage,
  readyIntro,
  readyRows,
  readyTotalLine,
} from "@/reservations/reservations";

/**
 * A row holds one line of text: the line (20px), the cell's 6px above and
 * below it (brief 015, part 2, step 2), and the row's 1px line.
 */
const rowHeight = 20 + 2 * 6 + 1;

/** The columns of "Ready for pickup", each as wide as its content (FE-009). */
const readyColumns: TableColumn[] = [
  { key: "title", header: "Title" },
  { key: "barcode", header: "Barcode" },
  { key: "patron", header: "Patron" },
  { key: "mobile", header: "Mobile" },
  { key: "readySince", header: "Ready since" },
  { key: "lastDay", header: "Last day" },
];

function loadReadyPage(page: number, pageSize: number, signal: AbortSignal) {
  return loadReadyReservations({ page, pageSize }, signal);
}

/**
 * The page "Ready for pickup", `/ready-for-pickup` (brief 023, part 2,
 * steps 7 to 9): one page of the books that Koha has set aside, earliest
 * last day first, sized to the window (FE-008).
 */
export function ReadyForPickupPage() {
  const [pageSize, setPageSize] = useState<number>();
  const listArea = useRef<HTMLDivElement>(null);
  const { state, setPage, reload } = usePagedLoad(loadReadyPage, pageSize);

  // The page size fits the window; a changed size starts again at page 1 (FE-008).
  useWindowPageSize(listArea, rowHeight, (size) => {
    if (size !== pageSize) {
      setPageSize(size);
      setPage(1);
    }
  });

  const shown = shownData(state);

  let content;
  if (state.state === "failed") {
    content = <LoadFailure failure={state.failure} onTryAgain={reload} />;
  } else if (shown === undefined) {
    // Before the first page arrives, the table shows its headings and no row.
    content = <ReadyTable shown={undefined} busy />;
  } else if (shown.total === 0) {
    content = <p className="text-body">{noReadyMessage}</p>;
  } else {
    content = (
      <div className="flex flex-col gap-3">
        <ReadyTable shown={shown} busy={state.state === "loading"} />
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
  shown: ReadyReservationPage | undefined;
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
