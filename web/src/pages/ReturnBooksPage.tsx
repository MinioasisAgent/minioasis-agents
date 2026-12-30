import { useId, useRef, useState, type RefObject } from "react";
import { CheckInIcon } from "@/components/ColourIcons";
import { PageHeading, SectionHeading } from "@/components/IconHeading";
import { LinkedText } from "@/components/LinkedText";
import { LoadFailure } from "@/components/LoadFailure";
import { PagingLine } from "@/components/PagingLine";
import { ResizableTable, type TableColumn } from "@/components/ResizableTable";
import { TableBody, TableCell, TableRow } from "@/components/ui/table";
import { CoverThumbnail } from "@/covers/CoverThumbnail";
import { thumbnailRowHeight } from "@/photos/thumbnailSize";
import { cn } from "@/lib/utils";
import { formatCount, rowNumber } from "@/lib/paging";
import { shownData, type Loaded } from "@/lib/load";
import { usePagedLoad, type Paged } from "@/lib/useLoad";
import { useWindowPageSize } from "@/lib/useWindowPageSize";
import type { RecentReturnPage } from "@/returns/answers";
import { loadRecentReturns } from "@/returns/returnApi";
import { ReturnForm } from "@/returns/ReturnForm";
import {
  noReturnsMessage,
  reloadsReturns,
  returnRows,
} from "@/returns/returns";

/** Every row holds a cover thumbnail, the row's tallest cell (brief 020, part 2, step 8). */
const rowHeight = thumbnailRowHeight;

/** The columns of "Recent check-ins", each as wide as its content (FE-009). */
const returnColumns: TableColumn[] = [
  { key: "number", header: "#", className: "text-right" },
  { key: "cover", header: "Cover" },
  { key: "returned", header: "Checked in" },
  { key: "title", header: "Title" },
  { key: "barcode", header: "Barcode" },
  { key: "patron", header: "Patron" },
  { key: "dueDate", header: "Due date" },
];

function loadReturnsPage(page: number, pageSize: number, signal: AbortSignal) {
  return loadRecentReturns({ page, pageSize }, signal);
}

/** The page "Check in", `/returns` (brief 008, part 2, and brief 016, part 2, step 10). */
export function ReturnBooksPage() {
  const [pageSize, setPageSize] = useState<number>();
  const listArea = useRef<HTMLDivElement>(null);
  const { state, setPage, reload } = usePagedLoad(loadReturnsPage, pageSize);

  // The page size fits the window; a changed size starts again at page 1 (FE-008).
  useWindowPageSize(listArea, rowHeight, (size) => {
    if (size !== pageSize) {
      setPageSize(size);
      setPage(1);
    }
  });

  return (
    <div className="flex flex-col gap-6">
      <PageHeading icon={CheckInIcon}>Check in</PageHeading>
      <ReturnForm
        place="returnBooks"
        onAnswer={(view) => {
          // After a return, and when the book may have been returned, the
          // list loads again at page 1 (brief 008, steps 5 and 8, and brief
          // 016, step 10).
          if (reloadsReturns(view)) {
            setPage(1);
            reload();
          }
        }}
      />
      <RecentReturns
        list={state}
        listArea={listArea}
        onPage={setPage}
        onTryAgain={reload}
      />
    </div>
  );
}

/** Recent check-ins: one page of the returns, newest first (brief 008, step 2, and brief 016, step 10). */
function RecentReturns({
  list,
  listArea,
  onPage,
  onTryAgain,
}: {
  list: Loaded<Paged<RecentReturnPage>>;
  listArea: RefObject<HTMLDivElement | null>;
  onPage: (page: number) => void;
  onTryAgain: () => void;
}) {
  const headingId = useId();
  const shown = shownData(list);

  let content;
  if (list.state === "failed") {
    content = <LoadFailure failure={list.failure} onTryAgain={onTryAgain} />;
  } else if (shown === undefined) {
    // Before the first page arrives, the table shows its headings and no row.
    content = <ReturnsTable shown={undefined} busy />;
  } else if (shown.total === 0) {
    content = <p className="text-body">{noReturnsMessage}</p>;
  } else {
    content = (
      <div className="flex flex-col gap-3">
        <ReturnsTable shown={shown} busy={list.state === "loading"} />
        <PagingLine
          list={{ ...shown, rowCount: shown.returns.length }}
          onPage={onPage}
        />
      </div>
    );
  }

  return (
    <section aria-labelledby={headingId} className="flex flex-col gap-4">
      <div className="flex items-baseline gap-4">
        <SectionHeading id={headingId} icon={CheckInIcon}>
          Recent check-ins
        </SectionHeading>
        {shown !== undefined && (
          <p className="text-body font-medium tabular-nums">
            Total: {formatCount(shown.total)}
          </p>
        )}
      </div>
      <div ref={listArea}>{content}</div>
    </section>
  );
}

export function ReturnsTable({
  shown,
  busy,
}: {
  shown: Paged<RecentReturnPage> | undefined;
  busy: boolean;
}) {
  return (
    <ResizableTable
      storageKey="recentReturns"
      columns={returnColumns}
      aria-busy={busy || undefined}
    >
      <TableBody>
        {shown !== undefined &&
          returnRows(shown.returns).map((row, index) => (
            <TableRow
              key={row.key}
              className={cn(
                // The row of a book returned late is light red, as a late
                // book is on the patron's page (brief 044, part 2, step 7,
                // and brief 024, step 3).
                row.late && "bg-destructive/10 hover:bg-destructive/15",
              )}
            >
              <TableCell className="text-right text-muted-foreground tabular-nums">
                {rowNumber(shown, index)}
              </TableCell>
              <TableCell>
                <CoverThumbnail titleId={row.titleId} title={row.title.text} />
              </TableCell>
              <TableCell className="tabular-nums">{row.returnedAt}</TableCell>
              <TableCell className="font-medium">
                <LinkedText cell={row.title} />
              </TableCell>
              <TableCell>
                <LinkedText cell={row.barcode} />
              </TableCell>
              <TableCell>
                <LinkedText cell={row.patron} />
              </TableCell>
              <TableCell className="tabular-nums">{row.dueDate}</TableCell>
            </TableRow>
          ))}
      </TableBody>
    </ResizableTable>
  );
}
