import {
  useCallback,
  useId,
  useRef,
  useState,
  type SyntheticEvent,
} from "react";
import { CircleCheckIcon, TriangleAlertIcon } from "lucide-react";
import { BooksOnLoanIcon } from "@/components/ColourIcons";
import { SectionHeading } from "@/components/IconHeading";
import { FailureAlert } from "@/components/FailureAlert";
import { LinkedText } from "@/components/LinkedText";
import { LoadFailure } from "@/components/LoadFailure";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogClose,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { ResizableTable, type TableColumn } from "@/components/ResizableTable";
import { TableBody, TableCell, TableRow } from "@/components/ui/table";
import { CoverThumbnail } from "@/covers/CoverThumbnail";
import { owesNotice, type FinesState } from "@/fines/fines";
import { shownData } from "@/lib/load";
import { useLoad } from "@/lib/useLoad";
import { cn } from "@/lib/utils";
import {
  LostLoanAbove,
  LostLoanBelow,
  LostLoanQuestion,
  type LostLoans,
} from "./LostLoans";
import { RenewalMessagesView, type Renewals } from "./Renewals";
import { renewAllButtonText, rowButtonText } from "./renewals";
import { checkOutBook, loadPatronLoans } from "./loanApi";
import {
  checkOutAnywayButtonText,
  checkOutAnywayQuestion,
  emptyBarcodeMessage,
  isEmptyBarcode,
  keepsBarcode,
  checkOutView,
  loanRows,
  loansHeading,
  mayHaveBeenCheckedOutSentence,
  noLoansMessage,
  reloadsLoans,
  type CheckOutRequest,
  type CheckOutView,
  type LoanRow,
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
  const load = useCallback(
    (signal: AbortSignal) => loadPatronLoans(patronId, signal),
    [patronId],
  );
  const { state, reload } = useLoad(load);
  return { list: state, reload };
}

/**
 * The barcode form of brief 007, part 2, with brief 015's wording, which the
 * tab "Check out" of the patron's page holds (brief 017, part 2, step 10).
 * A refusal with `loans.reserved` offers "Check out anyway" (brief 045, part 2).
 */
export function CheckOutBook({
  patronId,
  patronName,
  fines,
  onLoansChanged,
}: {
  patronId: string;
  /** The patron's name, for the question of brief 045, part 2, step 2. */
  patronName: string;
  /** The patron's amounts, for the notice of brief 030, part 2, step 7. */
  fines: FinesState;
  onLoansChanged: () => void;
}) {
  const inputId = useId();
  const messageId = `${inputId}-message`;
  const [barcode, setBarcode] = useState("");
  const [view, setView] = useState<CheckOutView>({ kind: "none" });
  // Which request runs: one of the field, or one of "Check out anyway".
  const [checkingOut, setCheckingOut] = useState<
    "field" | "anyway" | undefined
  >();
  // The barcode that the question of brief 045, step 2, would check out.
  const [asking, setAsking] = useState<string | undefined>();
  const input = useRef<HTMLInputElement>(null);
  // Set at once, so that one press is one request (step 4, FE-007). It covers
  // both buttons, so that the field and "Check out anyway" never run together.
  const running = useRef(false);

  async function send(request: CheckOutRequest) {
    running.current = true;
    if (request.checkOutAnyway) {
      // The message stays, and its button reads "Checking out…" (brief 045, step 3).
      setCheckingOut("anyway");
    } else {
      setView({ kind: "none" });
      setCheckingOut("field");
    }
    const outcome = await checkOutBook(patronId, request);
    running.current = false;
    setCheckingOut(undefined);
    const next = checkOutView(outcome, request);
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

  function checkOut() {
    if (running.current) {
      return;
    }
    if (isEmptyBarcode(barcode)) {
      setView({ kind: "empty" });
      input.current?.focus();
      return;
    }
    void send({ barcode, checkOutAnyway: false });
  }

  function submit(event: SyntheticEvent<HTMLFormElement>) {
    event.preventDefault();
    checkOut();
  }

  const notice = owesNotice(fines);
  const empty = view.kind === "empty";

  return (
    <div className="flex flex-col gap-4">
      {notice !== undefined && (
        <Alert variant="warning" className="max-w-2xl" message={notice}>
          <TriangleAlertIcon aria-hidden="true" />
          <AlertTitle>{notice}</AlertTitle>
        </Alert>
      )}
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
            readOnly={checkingOut !== undefined}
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
        {checkingOut === "field" && (
          <p role="status" className="text-muted-foreground">
            Checking out…
          </p>
        )}
      </form>

      <CheckOutMessage
        view={view}
        anywayRunning={checkingOut === "anyway"}
        onCheckOutAnyway={(refused) => {
          if (!running.current) {
            setAsking(refused);
          }
        }}
      />
      <CheckOutAnywayQuestion
        question={
          asking === undefined ? undefined : checkOutAnywayQuestion(patronName)
        }
        onConfirm={() => {
          const chosen = asking;
          setAsking(undefined);
          if (chosen !== undefined && !running.current) {
            void send({ barcode: chosen, checkOutAnyway: true });
          }
        }}
        onBack={() => {
          setAsking(undefined);
        }}
      />
    </div>
  );
}

/**
 * The message below the form after a press (brief 007, part 2, steps 5 to 7).
 * A refusal that offers "Check out anyway" shows the button below its detail;
 * the button sends the barcode that was refused (brief 045, part 2, step 1).
 */
export function CheckOutMessage({
  view,
  anywayRunning,
  onCheckOutAnyway,
}: {
  view: CheckOutView;
  /** True while the request of "Check out anyway" runs (brief 045, step 3). */
  anywayRunning: boolean;
  onCheckOutAnyway: (barcode: string) => void;
}) {
  switch (view.kind) {
    case "none":
    case "empty":
      return null;
    case "checked-out":
      return (
        <Alert role="status" variant="success" className="max-w-2xl">
          <CircleCheckIcon aria-hidden="true" />
          <AlertTitle>{view.line}</AlertTitle>
        </Alert>
      );
    case "refused": {
      const { anywayBarcode } = view;
      return (
        // A refusal of "Check out anyway" follows a refusal without clearing
        // it, so the panel takes each answer as a new message (brief 040).
        <FailureAlert failure={view.failure} message={view}>
          {anywayBarcode !== undefined && (
            <AlertDescription className="pt-2">
              <Button
                type="button"
                variant="outline"
                size="sm"
                onClick={() => {
                  onCheckOutAnyway(anywayBarcode);
                }}
              >
                {checkOutAnywayButtonText(anywayRunning)}
              </Button>
            </AlertDescription>
          )}
        </FailureAlert>
      );
    }
    case "failed":
      return (
        <FailureAlert failure={view.failure} message={view}>
          <AlertDescription>{mayHaveBeenCheckedOutSentence}</AlertDescription>
        </FailureAlert>
      );
  }
}

/** The question of brief 045, part 2, step 2, with "Check out anyway" and "Back". It is open while `question` is set. */
function CheckOutAnywayQuestion({
  question,
  onConfirm,
  onBack,
}: {
  question: string | undefined;
  onConfirm: () => void;
  onBack: () => void;
}) {
  return (
    <Dialog
      open={question !== undefined}
      onOpenChange={(open) => {
        if (!open) {
          onBack();
        }
      }}
    >
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{question}</DialogTitle>
        </DialogHeader>
        <DialogFooter>
          <DialogClose render={<Button variant="outline" />}>Back</DialogClose>
          <Button onClick={onConfirm}>Check out anyway</Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

/**
 * "Books on loan": the patron's current loans, in the order of the answer
 * (brief 007, part 2, step 8). The loan limit bounds the list, so it is shown
 * whole (FE-008, brief 017, part 2, step 11). Above it show the messages of
 * the latest renewal; beside its heading is "Renew all", and each row has
 * "Renew" (brief 021, part 2, steps 2 and 3). After "Renew", each row has
 * "Lost", whose success line shows above the table and whose other messages
 * show under it (brief 039, part 2, steps 1 to 6).
 */
export function BooksOnLoan({
  list,
  onTryAgain,
  renewals,
  lost,
}: {
  list: LoansList;
  onTryAgain: () => void;
  renewals: Renewals;
  lost: LostLoans;
}) {
  const headingId = useId();
  const shown = shownData(list);
  const loans = shown?.loans;

  let content;
  if (list.state === "failed") {
    content = <LoadFailure failure={list.failure} onTryAgain={onTryAgain} />;
  } else if (loans !== undefined && loans.length === 0) {
    content = <p className="text-body">{noLoansMessage}</p>;
  } else {
    // Before the first list arrives, the table shows its headings and no row.
    content = (
      <LoansTable
        rows={loanRows(loans ?? [], shown?.renewalsAllowed ?? null)}
        busy={list.state === "loading"}
        renewals={renewals}
        lost={lost}
      />
    );
  }

  return (
    <>
      <RenewalMessagesView messages={renewals.messages} />
      <section aria-labelledby={headingId} className="flex flex-col gap-4">
        <div className="flex flex-wrap items-center gap-x-4 gap-y-2">
          <SectionHeading id={headingId} icon={BooksOnLoanIcon}>
            {loansHeading(list)}
          </SectionHeading>
          {loans !== undefined && loans.length > 0 && (
            <Button
              variant="outline"
              size="sm"
              onClick={() => {
                renewals.renewAll(loans);
              }}
            >
              {renewAllButtonText(renewals.busy)}
            </Button>
          )}
        </div>
        <LostLoanAbove view={lost.view} />
        {content}
        <LostLoanBelow lost={lost} />
      </section>
      <LostLoanQuestion lost={lost} />
    </>
  );
}

/**
 * The columns of "Books on loan", each as wide as its content (FE-009). The
 * last column, without a heading, holds "Renew" and "Lost".
 */
const loanColumns: TableColumn[] = [
  { key: "number", header: "#", className: "text-right" },
  { key: "cover", header: "Cover" },
  { key: "title", header: "Title" },
  { key: "barcode", header: "Barcode" },
  { key: "checkoutDate", header: "Checkout date" },
  { key: "dueDate", header: "Due date" },
  { key: "renewals", header: "Renewals" },
  { key: "state", header: "State" },
  { key: "renew", header: "" },
];

function LoansTable({
  rows,
  busy,
  renewals,
  lost,
}: {
  rows: LoanRow[];
  busy: boolean;
  renewals: Renewals;
  lost: LostLoans;
}) {
  return (
    <ResizableTable
      storageKey="booksOnLoan"
      columns={loanColumns}
      aria-busy={busy || undefined}
    >
      <TableBody>
        {rows.map((row) => (
          <TableRow
            key={row.key}
            className={cn(
              // Every cell of an overdue or lost loan's row is light red
              // (brief 024, step 3, and brief 031, part 2, step 5).
              row.state !== "On loan" &&
                "bg-destructive/10 hover:bg-destructive/15",
            )}
          >
            <TableCell className="text-right tabular-nums">
              {row.number}
            </TableCell>
            <TableCell>
              <CoverThumbnail titleId={row.titleId} title={row.title.text} />
            </TableCell>
            <TableCell className="font-medium">
              <LinkedText cell={row.title} />
            </TableCell>
            <TableCell>
              <LinkedText cell={row.barcode} />
            </TableCell>
            <TableCell className="tabular-nums">{row.checkoutDate}</TableCell>
            <TableCell className="tabular-nums">{row.dueDate}</TableCell>
            <TableCell className="tabular-nums">{row.renewals}</TableCell>
            <TableCell>
              {row.state !== "On loan" ? (
                <span className="rounded-md bg-destructive/10 px-1.5 py-0.5 text-small font-medium text-destructive">
                  {row.state}
                </span>
              ) : (
                row.state
              )}
            </TableCell>
            <TableCell>
              <div className="flex items-center gap-2">
                <Button
                  variant="outline"
                  size="sm"
                  onClick={() => {
                    renewals.renewRow(row.loan);
                  }}
                >
                  {rowButtonText(renewals.busy, row.key)}
                </Button>
                {/* Hidden for one minute after a failure (brief 039, part 2, step 6). */}
                {!lost.held.has(row.key) && (
                  <Button
                    variant="outline"
                    size="sm"
                    onClick={() => {
                      lost.press(row.loan);
                    }}
                  >
                    Lost
                  </Button>
                )}
              </div>
            </TableCell>
          </TableRow>
        ))}
      </TableBody>
    </ResizableTable>
  );
}
