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
import type { Loan } from "./answers";
import { checkOutBook, loadPatronLoans } from "./loanApi";
import {
  emptyBarcodeMessage,
  isEmptyBarcode,
  keepsBarcode,
  checkOutView,
  loadingLoans,
  loanRows,
  loansHeading,
  mayHaveBeenCheckedOutSentence,
  nextLoans,
  noLoansMessage,
  reloadsLoans,
  type CheckOutView,
  type LoansList,
} from "./loans";

/**
 * The current loans of a patron, for "Books on loan" and the count at the top
 * of the patron's page (brief 017, part 2, steps 1 and 11). `reload` loads
 * them again. The page gives each patron a new instance, so that nothing of
 * another patron stays.
 */
export function usePatronLoans(patronId: string): {
  list: LoansList;
  reload: () => void;
} {
  const [list, dispatch] = useReducer(nextLoans, loadingLoans);
  // Each load of "Books on loan" has its own number; a new number loads again.
  const [load, setLoad] = useState(0);

  useEffect(() => {
    // A new load, and leaving the page, abort the load that runs, so that
    // only the answer of the latest load is shown.
    const controller = new AbortController();
    void loadPatronLoans(patronId, controller.signal).then((outcome) => {
      if (!controller.signal.aborted) {
        dispatch({ kind: "load-ended", outcome });
      }
    });
    return () => {
      controller.abort();
    };
  }, [patronId, load]);

  function reload() {
    dispatch({ kind: "load-started" });
    setLoad((count) => count + 1);
  }

  return { list, reload };
}

/**
 * The barcode form of brief 007, part 2, with brief 015's wording, which the
 * tab "Check out" of the patron's page holds (brief 017, part 2, step 10).
 */
export function CheckOutBook({
  patronId,
  onLoansChanged,
}: {
  patronId: string;
  onLoansChanged: () => void;
}) {
  const inputId = useId();
  const messageId = `${inputId}-message`;
  const [barcode, setBarcode] = useState("");
  const [view, setView] = useState<CheckOutView>({ kind: "none" });
  const [checkingOut, setCheckingOut] = useState(false);
  const input = useRef<HTMLInputElement>(null);
  // Set at once, so that one press is one request (step 4, FE-007).
  const running = useRef(false);

  async function checkOut() {
    if (running.current) {
      return;
    }
    if (isEmptyBarcode(barcode)) {
      setView({ kind: "empty" });
      input.current?.focus();
      return;
    }

    running.current = true;
    setView({ kind: "none" });
    setCheckingOut(true);
    const outcome = await checkOutBook(patronId, barcode);
    running.current = false;
    setCheckingOut(false);
    const next = checkOutView(outcome);
    setView(next);
    if (keepsBarcode(next)) {
      // Selected, so that the next scan replaces it (step 6).
      input.current?.focus();
      input.current?.select();
    } else {
      setBarcode("");
      input.current?.focus();
    }
    if (reloadsLoans(next)) {
      onLoansChanged();
    }
  }

  function submit(event: SyntheticEvent<HTMLFormElement>) {
    event.preventDefault();
    void checkOut();
  }

  const empty = view.kind === "empty";

  return (
    <div className="flex flex-col gap-4">
      <form noValidate onSubmit={submit} className="flex flex-col gap-1.5">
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
            // While a request runs, the field keeps the barcode that was sent.
            readOnly={checkingOut}
            value={barcode}
            onChange={(event) => {
              setBarcode(event.target.value);
              // The message for an empty field goes as soon as it holds text (FE-007).
              if (empty && !isEmptyBarcode(event.target.value)) {
                setView({ kind: "none" });
              }
            }}
            aria-invalid={empty || undefined}
            aria-describedby={empty ? messageId : undefined}
          />
          <Button type="submit">Check out</Button>
        </div>
        {empty && (
          <p id={messageId} className="text-small text-destructive">
            {emptyBarcodeMessage}
          </p>
        )}
        {checkingOut && (
          <p role="status" className="text-muted-foreground">
            Checking out…
          </p>
        )}
      </form>

      {view.kind === "checked-out" && (
        <Alert role="status" variant="success" className="max-w-2xl">
          <CircleCheckIcon aria-hidden="true" />
          <AlertTitle>{view.line}</AlertTitle>
        </Alert>
      )}
      {view.kind === "refused" && <FailureAlert failure={view.failure} />}
      {view.kind === "failed" && (
        <FailureAlert failure={view.failure}>
          <AlertDescription>{mayHaveBeenCheckedOutSentence}</AlertDescription>
        </FailureAlert>
      )}
    </div>
  );
}

/**
 * "Books on loan": the patron's current loans, in the order of the answer
 * (brief 007, part 2, step 8). The loan limit bounds the list, so it is shown
 * whole (FE-008, brief 017, part 2, step 11).
 */
export function BooksOnLoan({
  list,
  onTryAgain,
}: {
  list: LoansList;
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
  } else if (list.loans !== undefined && list.loans.length === 0) {
    content = <p className="text-body">{noLoansMessage}</p>;
  } else {
    // Before the first list arrives, the table shows its headings and no row.
    content = (
      <LoansTable loans={list.loans ?? []} busy={list.state === "loading"} />
    );
  }

  return (
    <section aria-labelledby={headingId} className="flex flex-col gap-4">
      <h2 id={headingId} className="text-section-title">
        {loansHeading(list)}
      </h2>
      {content}
    </section>
  );
}

function LoansTable({ loans, busy }: { loans: Loan[]; busy: boolean }) {
  return (
    <Table aria-busy={busy || undefined}>
      <TableHeader>
        <TableRow>
          <TableHead className="text-right">#</TableHead>
          <TableHead>Cover</TableHead>
          <TableHead>Title</TableHead>
          <TableHead>Barcode</TableHead>
          <TableHead>Checkout date</TableHead>
          <TableHead>Due date</TableHead>
          <TableHead>State</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {loanRows(loans).map((row) => (
          <TableRow key={row.key}>
            <TableCell className="text-right tabular-nums">
              {row.number}
            </TableCell>
            <TableCell>
              <CoverThumbnail titleId={row.titleId} />
            </TableCell>
            <TableCell className="font-medium whitespace-normal">
              {row.title}
            </TableCell>
            <TableCell>{row.barcode}</TableCell>
            <TableCell className="tabular-nums">{row.checkoutDate}</TableCell>
            <TableCell className="tabular-nums">{row.dueDate}</TableCell>
            <TableCell>
              {row.overdue ? (
                <span className="rounded-md bg-destructive/10 px-1.5 py-0.5 text-small font-medium text-destructive">
                  {row.state}
                </span>
              ) : (
                row.state
              )}
            </TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  );
}
