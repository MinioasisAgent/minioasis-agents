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
import { lendBook, loadMemberLoans } from "./loanApi";
import {
  emptyBarcodeMessage,
  isEmptyBarcode,
  keepsBarcode,
  lendView,
  loadingLoans,
  loanRows,
  loansHeading,
  mayHaveBeenLentSentence,
  nextLoans,
  noLoansMessage,
  reloadsLoans,
  type LendView,
  type LoansList,
} from "./loans";

/**
 * The sections "Lend a book" and "Books on loan" of the member's page
 * (brief 007, part 2). The page gives each member a new instance, so that
 * nothing of another member stays.
 */
export function MemberLoans({ memberId }: { memberId: string }) {
  const [list, dispatch] = useReducer(nextLoans, loadingLoans);
  // Each load of "Books on loan" has its own number; a new number loads again.
  const [load, setLoad] = useState(0);

  useEffect(() => {
    // A new load, and leaving the page, abort the load that runs, so that
    // only the answer of the latest load is shown.
    const controller = new AbortController();
    void loadMemberLoans(memberId, controller.signal).then((outcome) => {
      if (!controller.signal.aborted) {
        dispatch({ kind: "load-ended", outcome });
      }
    });
    return () => {
      controller.abort();
    };
  }, [memberId, load]);

  function reload() {
    dispatch({ kind: "load-started" });
    setLoad((count) => count + 1);
  }

  return (
    <>
      <LendBook memberId={memberId} onLoansChanged={reload} />
      <BooksOnLoan list={list} onTryAgain={reload} />
    </>
  );
}

function LendBook({
  memberId,
  onLoansChanged,
}: {
  memberId: string;
  onLoansChanged: () => void;
}) {
  const headingId = useId();
  const inputId = useId();
  const messageId = `${inputId}-message`;
  const [barcode, setBarcode] = useState("");
  const [view, setView] = useState<LendView>({ kind: "none" });
  const [lending, setLending] = useState(false);
  const input = useRef<HTMLInputElement>(null);
  // Set at once, so that one press is one request (step 4, FE-007).
  const running = useRef(false);

  async function lend() {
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
    setLending(true);
    const outcome = await lendBook(memberId, barcode);
    running.current = false;
    setLending(false);
    const next = lendView(outcome);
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
    void lend();
  }

  const empty = view.kind === "empty";

  return (
    <section
      aria-labelledby={headingId}
      className="flex max-w-2xl flex-col gap-4"
    >
      <h2 id={headingId} className="text-section-title">
        Lend a book
      </h2>
      <form
        noValidate
        onSubmit={submit}
        className="flex max-w-xl flex-col gap-1.5"
      >
        <Label htmlFor={inputId}>Barcode</Label>
        <div className="flex items-center gap-3">
          <Input
            ref={input}
            id={inputId}
            type="text"
            autoFocus
            autoComplete="off"
            // While a request runs, the field keeps the barcode that was sent.
            readOnly={lending}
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
          <Button type="submit">Lend</Button>
        </div>
        {empty && (
          <p id={messageId} className="text-small text-destructive">
            {emptyBarcodeMessage}
          </p>
        )}
        {lending && (
          <p role="status" className="text-muted-foreground">
            Lending…
          </p>
        )}
      </form>

      {view.kind === "lent" && (
        <Alert role="status" variant="success">
          <CircleCheckIcon aria-hidden="true" />
          <AlertTitle>{view.line}</AlertTitle>
        </Alert>
      )}
      {view.kind === "refused" && <FailureAlert failure={view.failure} />}
      {view.kind === "failed" && (
        <FailureAlert failure={view.failure}>
          <AlertDescription>{mayHaveBeenLentSentence}</AlertDescription>
        </FailureAlert>
      )}
    </section>
  );
}

/** "Books on loan": the member's current loans, in the order of the answer (step 8). */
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
          <TableHead>Cover</TableHead>
          <TableHead className="text-right">#</TableHead>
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
            <TableCell>
              <CoverThumbnail titleId={row.titleId} />
            </TableCell>
            <TableCell className="text-right tabular-nums">
              {row.number}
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
