import {
  useEffect,
  useId,
  useReducer,
  useRef,
  useState,
  type RefObject,
  type SyntheticEvent,
} from "react";
import { CircleCheckIcon } from "lucide-react";
import { FailureAlert } from "@/components/FailureAlert";
import { PagingLine } from "@/components/PagingLine";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { ResizableTable, type TableColumn } from "@/components/ResizableTable";
import { TableBody, TableCell, TableRow } from "@/components/ui/table";
import { CoverThumbnail } from "@/covers/CoverThumbnail";
import { thumbnailRowHeight } from "@/photos/thumbnailSize";
import { formatCount, rowNumber } from "@/lib/paging";
import { useWindowPageSize } from "@/lib/useWindowPageSize";
import { emptyBarcodeMessage, isEmptyBarcode } from "@/loans/loans";
import type { BookReturn } from "@/returns/answers";
import { loadRecentReturns, returnBook } from "@/returns/returnApi";
import {
  createReturnSender,
  loadingReturns,
  mayHaveBeenReturnedSentence,
  nextReturns,
  noReturnsMessage,
  reloadsReturns,
  returnedPanel,
  returnRows,
  type ReturnView,
  type ReturnsList,
  type ReturnsPage,
} from "@/returns/returns";

/** Every row holds a cover thumbnail, the row's tallest cell (brief 020, part 2, step 8). */
const rowHeight = thumbnailRowHeight;

/** The columns of "Recent returns", with their normal widths (FE-009). */
const returnColumns: TableColumn[] = [
  { key: "number", header: "#", width: 56, className: "text-right" },
  { key: "cover", header: "Cover", width: 114 },
  { key: "returned", header: "Returned", width: 160 },
  { key: "title", header: "Title", width: 320 },
  { key: "barcode", header: "Barcode", width: 208 },
  { key: "patron", header: "Patron", width: 256 },
  { key: "dueDate", header: "Due date", width: 120 },
];

/** The return page, `/returns` (brief 008, part 2, and brief 016, part 2, step 10). */
export function ReturnBooksPage() {
  const [list, dispatch] = useReducer(nextReturns, loadingReturns);
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState<number>();
  // Each load of Recent returns has its own number; a new number loads again.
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
    void loadRecentReturns(query, controller.signal).then((outcome) => {
      if (!controller.signal.aborted) {
        dispatch({ kind: "load-ended", query, outcome });
      }
    });
    return () => {
      controller.abort();
    };
  }, [page, pageSize, load]);

  return (
    <div className="flex flex-col gap-6">
      <h1 className="text-page-title">Return books</h1>
      <ReturnForm
        onReturnsChanged={() => {
          // After a return, the list loads again at page 1 (step 10).
          setPage(1);
          setLoad((count) => count + 1);
        }}
      />
      <RecentReturns
        list={list}
        listArea={listArea}
        onPage={setPage}
        onTryAgain={() => {
          setLoad((count) => count + 1);
        }}
      />
    </div>
  );
}

function ReturnForm({ onReturnsChanged }: { onReturnsChanged: () => void }) {
  const inputId = useId();
  const messageId = `${inputId}-message`;
  const [barcode, setBarcode] = useState("");
  const [empty, setEmpty] = useState(false);
  const [view, setView] = useState<ReturnView>({ kind: "none" });
  const [returning, setReturning] = useState(false);
  const input = useRef<HTMLInputElement>(null);
  // One sender for the page's life: it ignores a press while a return runs (step 4).
  const [press] = useState(() => createReturnSender(returnBook));

  async function submit(event: SyntheticEvent<HTMLFormElement>) {
    event.preventDefault();
    const pressed = press(barcode);
    if (pressed.kind === "ignored") {
      return;
    }
    input.current?.focus();
    if (pressed.kind === "empty") {
      setEmpty(true);
      return;
    }

    // The box empties at once and keeps the focus (step 4).
    setBarcode("");
    setEmpty(false);
    setView({ kind: "none" });
    setReturning(true);
    const next = await pressed.answer;
    setReturning(false);
    setView(next);
    input.current?.focus();
    if (reloadsReturns(next)) {
      onReturnsChanged();
    }
  }

  return (
    <>
      <form
        noValidate
        aria-label="Return a book"
        onSubmit={(event) => {
          void submit(event);
        }}
        className="flex flex-col gap-1.5"
      >
        <Label htmlFor={inputId}>Barcode</Label>
        <div className="flex items-center gap-3">
          <Input
            ref={input}
            // A barcode field keeps 320px (brief 015, part 2, step 2).
            className="w-80"
            id={inputId}
            type="text"
            autoFocus
            autoComplete="off"
            value={barcode}
            onChange={(event) => {
              setBarcode(event.target.value);
              // The message for an empty box goes as soon as it holds text (FE-007).
              if (empty && !isEmptyBarcode(event.target.value)) {
                setEmpty(false);
              }
            }}
            aria-invalid={empty || undefined}
            aria-describedby={empty ? messageId : undefined}
          />
          <Button type="submit">Return</Button>
        </div>
        {empty && (
          <p id={messageId} className="text-small text-destructive">
            {emptyBarcodeMessage}
          </p>
        )}
        {returning && (
          <p role="status" className="text-muted-foreground">
            Returning…
          </p>
        )}
      </form>

      {view.kind === "returned" && (
        <ReturnedAlert bookReturn={view.bookReturn} />
      )}
      {view.kind === "refused" && <FailureAlert failure={view.failure} />}
      {view.kind === "failed" && (
        <FailureAlert failure={view.failure}>
          <AlertDescription>{mayHaveBeenReturnedSentence}</AlertDescription>
        </FailureAlert>
      )}
    </>
  );
}

/** The panel "Returned" (steps 5 and 6). */
function ReturnedAlert({ bookReturn }: { bookReturn: BookReturn }) {
  const { rows, reservation } = returnedPanel(bookReturn);

  return (
    <Alert role="status" variant="success" className="max-w-xl">
      <CircleCheckIcon aria-hidden="true" />
      <AlertTitle>Returned</AlertTitle>
      <AlertDescription>
        <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1">
          {rows.map((row) => (
            <div key={row.label} className="contents">
              <dt className="text-muted-foreground">{row.label}</dt>
              <dd>{row.value}</dd>
            </div>
          ))}
        </dl>
      </AlertDescription>
      {reservation !== undefined && (
        <AlertDescription
          className={
            reservation.kind === "set-aside"
              ? "font-bold"
              : "font-bold text-destructive"
          }
        >
          {reservation.text}
        </AlertDescription>
      )}
    </Alert>
  );
}

/** Recent returns: one page of the returns, newest first (brief 008, step 2, and brief 016, step 10). */
function RecentReturns({
  list,
  listArea,
  onPage,
  onTryAgain,
}: {
  list: ReturnsList;
  listArea: RefObject<HTMLDivElement | null>;
  onPage: (page: number) => void;
  onTryAgain: () => void;
}) {
  const headingId = useId();
  const shown = list.state === "failed" ? undefined : list.shown;

  let content;
  if (list.state === "failed") {
    content = (
      <div className="flex flex-col items-start gap-4">
        <FailureAlert failure={list.failure} />
        <Button variant="outline" onClick={onTryAgain}>
          Try again
        </Button>
      </div>
    );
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
        <h2 id={headingId} className="text-section-title">
          Recent returns
        </h2>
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

function ReturnsTable({
  shown,
  busy,
}: {
  shown: ReturnsPage | undefined;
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
            <TableRow key={row.key}>
              <TableCell className="text-right text-muted-foreground tabular-nums">
                {rowNumber(shown, index)}
              </TableCell>
              <TableCell>
                <CoverThumbnail titleId={row.titleId} />
              </TableCell>
              <TableCell className="tabular-nums">{row.returnedAt}</TableCell>
              <TableCell className="font-medium">{row.title}</TableCell>
              <TableCell>{row.barcode}</TableCell>
              <TableCell>{row.patron}</TableCell>
              <TableCell className="tabular-nums">{row.dueDate}</TableCell>
            </TableRow>
          ))}
      </TableBody>
    </ResizableTable>
  );
}
