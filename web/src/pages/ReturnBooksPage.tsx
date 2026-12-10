import {
  useEffect,
  useId,
  useReducer,
  useRef,
  useState,
  type SyntheticEvent,
} from "react";
import { CircleCheckIcon } from "lucide-react";
import { FailureAlert } from "@/components/FailureAlert";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { CoverThumbnail } from "@/covers/CoverThumbnail";
import { emptyBarcodeMessage, isEmptyBarcode } from "@/loans/loans";
import type { BookReturn, RecentReturn } from "@/returns/answers";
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
} from "@/returns/returns";

/** The return page, `/returns` (brief 008, part 2). */
export function ReturnBooksPage() {
  const [list, dispatch] = useReducer(nextReturns, loadingReturns);
  // Each load of Recent returns has its own number; a new number loads again.
  const [load, setLoad] = useState(0);

  useEffect(() => {
    // A new load, and leaving the page, abort the load that runs, so that
    // only the answer of the latest load is shown.
    const controller = new AbortController();
    void loadRecentReturns(controller.signal).then((outcome) => {
      if (!controller.signal.aborted) {
        dispatch({ kind: "load-ended", outcome });
      }
    });
    return () => {
      controller.abort();
    };
  }, [load]);

  function reload() {
    dispatch({ kind: "load-started" });
    setLoad((count) => count + 1);
  }

  return (
    <div className="flex flex-col gap-6">
      <h1 className="text-page-title">Return books</h1>
      <ReturnForm onReturnsChanged={reload} />
      <RecentReturns list={list} onTryAgain={reload} />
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

/** Recent returns: the 20 most recent returns, newest first (step 2). */
function RecentReturns({
  list,
  onTryAgain,
}: {
  list: ReturnsList;
  onTryAgain: () => void;
}) {
  const headingId = useId();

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
  } else if (list.returns !== undefined && list.returns.length === 0) {
    content = <p className="text-body">{noReturnsMessage}</p>;
  } else {
    // Before the first list arrives, the table shows its headings and no row.
    content = (
      <ReturnsTable
        returns={list.returns ?? []}
        busy={list.state === "loading"}
      />
    );
  }

  return (
    <section aria-labelledby={headingId} className="flex flex-col gap-4">
      <h2 id={headingId} className="text-section-title">
        Recent returns
      </h2>
      {content}
    </section>
  );
}

function ReturnsTable({
  returns,
  busy,
}: {
  returns: RecentReturn[];
  busy: boolean;
}) {
  return (
    <Table aria-busy={busy || undefined}>
      <TableHeader>
        <TableRow>
          <TableHead>Cover</TableHead>
          <TableHead>Returned</TableHead>
          <TableHead>Title</TableHead>
          <TableHead>Barcode</TableHead>
          <TableHead>Patron</TableHead>
          <TableHead>Due date</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {returnRows(returns).map((row) => (
          <TableRow key={row.key}>
            <TableCell>
              <CoverThumbnail titleId={row.titleId} />
            </TableCell>
            <TableCell className="tabular-nums">{row.returnedAt}</TableCell>
            <TableCell className="font-medium whitespace-normal">
              {row.title}
            </TableCell>
            <TableCell>{row.barcode}</TableCell>
            <TableCell>{row.patron}</TableCell>
            <TableCell className="tabular-nums">{row.dueDate}</TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  );
}
