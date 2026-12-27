import {
  useCallback,
  useEffect,
  useId,
  useRef,
  useState,
  type ReactNode,
  type RefObject,
} from "react";
import { CircleCheckIcon, TriangleAlertIcon } from "lucide-react";
import type { Failure } from "@/api/failure";
import { ConfirmByTyping } from "@/components/ConfirmByTyping";
import { FailureAlert } from "@/components/FailureAlert";
import { LinkedText } from "@/components/LinkedText";
import { LoadFailure } from "@/components/LoadFailure";
import { PagingLine } from "@/components/PagingLine";
import { ResizableTable, type TableColumn } from "@/components/ResizableTable";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { TableBody, TableCell, TableRow } from "@/components/ui/table";
import { shownData } from "@/lib/load";
import { useHolds } from "@/lib/holds";
import { useLoad, usePagedLoad } from "@/lib/useLoad";
import { useWindowPageSize } from "@/lib/useWindowPageSize";
import {
  loadCharges,
  loadCredits,
  loadOwedCharges,
  loadPatronFines,
  payFines,
  setChargeDeferral,
  waiveCharge,
} from "./fineApi";
import {
  chargeRows,
  chargesTotalLine,
  creditRows,
  creditsTotalLine,
  deferredPart,
  finesAnswerView,
  finesSummary,
  formatAmount,
  noticeAmountOfCharges,
  noticeAmountOfFines,
  notReturnedPart,
  owesNotice,
  paidAfterReturnLine,
  payableAmount,
  paymentQuestion,
  unappliedCreditWarning,
  waiverOffered,
  waiverQuestion,
  type ChargeRow,
  type FinesAction,
  type FinesAnswerView,
  type FinesState,
} from "./fines";

/**
 * The patron's amounts and the state of the Fines tab, kept by the patron's
 * page so that the summary card, the tab label, and the tab share them, and
 * so that the minute after a failure (step 7) survives a change of tab.
 *
 * - `answered` takes the answer to a payment or waiver: it shows it, loads
 *   the amounts and both tables again (steps 4 to 7), and after a failure
 *   hides "Pay" and "Waive" for one minute, then loads everything again.
 * - `tables` changes each time both tables must start again at page 1.
 * - `changed` loads the amounts and both tables again, after an upgrade or
 *   a renewal of the membership wrote to the patron's account (brief 029).
 *
 * `onAnswered` runs after each payment or waiver, so that the page can read
 * the patron's status again, which depends on what the patron owes (brief
 * 030, rule 2).
 */
export function usePatronFines(
  patronId: string,
  onAnswered: () => void,
): {
  fines: FinesState;
  reload: () => void;
  answer: FinesAnswerView | undefined;
  held: boolean;
  tables: number;
  answered: (view: FinesAnswerView) => void;
  changed: () => void;
} {
  const load = useCallback(
    (signal: AbortSignal) => loadPatronFines(patronId, signal),
    [patronId],
  );
  const { state: fines, reload } = useLoad(load);
  const [answer, setAnswer] = useState<FinesAnswerView | undefined>();
  const holds = useHolds<"fines">();
  const [tables, setTables] = useState(0);

  function reloadAll() {
    reload();
    setTables((count) => count + 1);
  }

  function answered(view: FinesAnswerView) {
    setAnswer(view);
    reloadAll();
    onAnswered();
    if (view.kind === "failed") {
      holds.hold("fines", reloadAll);
    }
  }

  return {
    fines,
    reload,
    answer,
    held: holds.held.has("fines"),
    tables,
    answered,
    changed: reloadAll,
  };
}

/**
 * The notice of the Check out tab (brief 030, part 2, step 7): the charges
 * that can be paid now and are not deferred (brief 037, part 2, step 3).
 * While nothing is deferred, the amounts give it. Otherwise this reads the
 * owed charges each time the amounts are loaded, and keeps the last amount
 * while it reads. When that read fails, there is no notice, as when the
 * amounts cannot be loaded.
 */
export function useOwesNotice(
  patronId: string,
  fines: FinesState,
): string | undefined {
  const [fromCharges, setFromCharges] = useState<number | undefined>();

  useEffect(() => {
    if (
      fines.state !== "loaded" ||
      noticeAmountOfFines(fines.data) !== undefined
    ) {
      return undefined;
    }
    const controller = new AbortController();
    void loadOwedCharges(patronId, controller.signal).then((outcome) => {
      if (!controller.signal.aborted) {
        setFromCharges(
          outcome.ok ? noticeAmountOfCharges(outcome.data) : undefined,
        );
      }
    });
    return () => {
      controller.abort();
    };
  }, [patronId, fines]);

  const shown = shownData(fines);
  if (shown === undefined) {
    return undefined;
  }
  return owesNotice(noticeAmountOfFines(shown) ?? fromCharges);
}

/** The row "Owes" of the summary card (step 1). Brief 024, step 2, removed the row "Late books". */
export function finesSummaryRows(fines: FinesState): [string, ReactNode][] {
  const summary = finesSummary(fines);
  return [
    [
      "Owes",
      summary.owing ? (
        <span className="font-medium text-destructive">{summary.owes}</span>
      ) : (
        summary.owes
      ),
    ],
  ];
}

/** The height of a row of "Charges", with the small button "Waive" (32px), the cell's 6px above and below, and the row's line. */
const chargeRowHeight = 32 + 2 * 6 + 1;

/**
 * The Fines tab (brief 022, part 2, steps 3 to 13). `payer` is the name in
 * the dialog "Take payment".
 */
export function FinesTab({
  patronId,
  payer,
  state,
}: {
  patronId: string;
  payer: string;
  state: ReturnType<typeof usePatronFines>;
}) {
  const { fines, held, answer, tables } = state;
  const [confirming, setConfirming] = useState<
    { action: FinesAction; title: string; question: string } | undefined
  >();
  const [running, setRunning] = useState(false);
  // Set at once, so that one press is one request (FE-007).
  const runningNow = useRef(false);
  // Both tables take the page size that fits below the top of "Charges" (FE-008).
  const [pageSize, setPageSize] = useState<number | undefined>();
  const listArea = useRef<HTMLDivElement>(null);
  useWindowPageSize(listArea, chargeRowHeight, (size) => {
    if (size !== pageSize) {
      setPageSize(size);
    }
  });

  const payable = payableAmount(fines, held);
  const waivable = waiverOffered(fines, held);
  const warning = unappliedCreditWarning(fines);
  const summary = finesSummary(fines);
  const afterReturn = paidAfterReturnLine(fines);

  async function confirm() {
    if (runningNow.current || confirming === undefined) {
      return;
    }
    runningNow.current = true;
    setRunning(true);
    const { action } = confirming;
    const outcome =
      action.kind === "payment"
        ? await payFines(patronId, action.amount)
        : await waiveCharge(patronId, action.chargeId);
    runningNow.current = false;
    setRunning(false);
    setConfirming(undefined);
    state.answered(finesAnswerView(action, outcome));
  }

  function askToWaive(row: ChargeRow) {
    setConfirming({
      action: { kind: "waiver", amount: row.owedAmount, chargeId: row.id },
      title: "Waive charge",
      question: waiverQuestion(row),
    });
  }

  // A new key starts both tables again at page 1 (step 11).
  const tablesKey = `${String(tables)}-${String(pageSize)}`;

  return (
    <div className="flex flex-col gap-6">
      {fines.state === "failed" ? (
        <LoadFailure failure={fines.failure} onTryAgain={state.reload} />
      ) : (
        <div className="flex flex-col gap-4">
          {warning !== undefined && (
            <Alert
              role="status"
              variant="warning"
              className="max-w-2xl"
              message={warning}
            >
              <TriangleAlertIcon aria-hidden="true" />
              <AlertTitle>{warning}</AlertTitle>
            </Alert>
          )}
          <div className="flex min-h-9 items-center gap-4">
            <p className="text-card-title tabular-nums">
              Owes: {summary.owes}
              {deferredPart(fines)}
              {notReturnedPart(fines)}
            </p>
            {payable !== undefined && (
              <Button
                onClick={() => {
                  setConfirming({
                    action: { kind: "payment", amount: payable },
                    title: "Take payment",
                    question: paymentQuestion(payable, payer),
                  });
                }}
              >
                Pay {formatAmount(payable)}
              </Button>
            )}
            {afterReturn !== undefined && (
              <p className="text-body text-muted-foreground">{afterReturn}</p>
            )}
          </div>
        </div>
      )}

      {answer !== undefined && <AnswerPanel answer={answer} />}

      <ChargesSection
        key={`charges-${tablesKey}`}
        patronId={patronId}
        pageSize={pageSize}
        listArea={listArea}
        waivable={waivable}
        onWaive={askToWaive}
        onDeferralChanged={state.reload}
      />
      <CreditsSection
        key={`credits-${tablesKey}`}
        patronId={patronId}
        pageSize={pageSize}
      />

      {confirming !== undefined && (
        <ConfirmDialog
          title={confirming.title}
          question={confirming.question}
          kind={confirming.action.kind}
          running={running}
          onConfirm={() => void confirm()}
          onCancel={() => {
            if (!runningNow.current) {
              setConfirming(undefined);
            }
          }}
        />
      )}
    </div>
  );
}

/**
 * The line after a payment or waiver (steps 4 to 7). It stays while staff
 * pay or waive again, so each answer is a new message (brief 040, step 5).
 */
function AnswerPanel({ answer }: { answer: FinesAnswerView }) {
  switch (answer.kind) {
    case "done":
      return (
        <Alert
          role="status"
          variant="success"
          className="max-w-2xl"
          message={answer}
        >
          <CircleCheckIcon aria-hidden="true" />
          <AlertTitle>{answer.line}</AlertTitle>
        </Alert>
      );
    case "refused":
      return <FailureAlert failure={answer.failure} message={answer} />;
    case "failed":
      return (
        <FailureAlert failure={answer.failure} message={answer}>
          <AlertDescription>{answer.line}</AlertDescription>
        </FailureAlert>
      );
  }
}

/**
 * The dialogs "Take payment" and "Waive charge" (steps 3 and 5). Staff
 * confirm a waiver by typing "confirm" (brief 014, part 2, step 7); a payment
 * keeps the plain question. While the request runs, the dialog says what is
 * happening, cannot be closed, and ignores a further press (FE-007).
 */
export function ConfirmDialog({
  title,
  question,
  kind,
  running,
  onConfirm,
  onCancel,
}: {
  title: string;
  question: string;
  kind: FinesAction["kind"];
  running: boolean;
  onConfirm: () => void;
  onCancel: () => void;
}) {
  const status = (
    <p role="status" className="text-small text-muted-foreground">
      {running ? (kind === "payment" ? "Recording…" : "Waiving…") : ""}
    </p>
  );
  return (
    <Dialog
      open
      disablePointerDismissal
      onOpenChange={(open) => {
        if (!open) {
          onCancel();
        }
      }}
    >
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
          <DialogDescription>{question}</DialogDescription>
        </DialogHeader>
        {kind === "waiver" ? (
          <ConfirmByTyping
            actionLabel="Waive"
            cancelDisabled={running}
            status={status}
            onConfirm={onConfirm}
          />
        ) : (
          <DialogFooter className="items-center">
            {status}
            <Button variant="outline" disabled={running} onClick={onCancel}>
              Cancel
            </Button>
            <Button onClick={onConfirm}>Record payment</Button>
          </DialogFooter>
        )}
      </DialogContent>
    </Dialog>
  );
}

/** One page of a table of the tab, with its rows as staff see them. */
interface RowsPage<Row> {
  total: number;
  rows: Row[];
}

/**
 * A paged table of the tab with its heading, its total, its paging line, and,
 * in place of the table, the line for an empty list or the failure with "Try
 * again" (steps 8, 9, 11, and 12).
 */
function PagedSection<Row>({
  heading,
  totalLine,
  emptyLine,
  paged,
  listArea,
  table,
}: {
  heading: string;
  totalLine: (total: number) => string;
  emptyLine: string;
  paged: ReturnType<typeof usePagedLoad<RowsPage<Row>>>;
  listArea?: RefObject<HTMLDivElement | null>;
  table: (rows: Row[], busy: boolean) => ReactNode;
}) {
  const headingId = useId();
  const { state } = paged;
  const list = shownData(state);

  let content: ReactNode;
  if (state.state === "failed") {
    content = <LoadFailure failure={state.failure} onTryAgain={paged.reload} />;
  } else if (list !== undefined && list.total === 0) {
    content = <p className="text-body">{emptyLine}</p>;
  } else {
    content = (
      <div className="flex flex-col gap-4">
        {table(list?.rows ?? [], state.state === "loading")}
        {list !== undefined && (
          <PagingLine
            list={{ ...list, rowCount: list.rows.length }}
            onPage={paged.setPage}
          />
        )}
      </div>
    );
  }

  return (
    <section aria-labelledby={headingId} className="flex flex-col gap-2">
      <h2 id={headingId} className="text-section-title">
        {heading}
      </h2>
      <p className="text-body text-muted-foreground tabular-nums">
        {list !== undefined ? totalLine(list.total) : ""}
      </p>
      <div ref={listArea}>{content}</div>
    </section>
  );
}

const chargeColumns: TableColumn[] = [
  { key: "date", header: "Date" },
  { key: "charge", header: "Charge" },
  { key: "book", header: "Book" },
  { key: "amount", header: "Amount", className: "text-right" },
  { key: "owed", header: "Owed", className: "text-right" },
  { key: "action", header: "" },
];

/**
 * "Charges" (steps 5 and 8), with "Defer" and "Undo" (brief 030, part 2,
 * step 7). The fine of a book still on loan has no "Waive" (brief 037, part
 * 2, step 4). "Defer" and "Undo" ask nothing first, because neither changes
 * what the patron owes. After either, the amounts and the page of charges
 * are read again; a failure is shown above the table, and staff may try
 * again (part 5).
 */
function ChargesSection({
  patronId,
  pageSize,
  listArea,
  waivable,
  onWaive,
  onDeferralChanged,
}: {
  patronId: string;
  pageSize: number | undefined;
  listArea: RefObject<HTMLDivElement | null>;
  waivable: boolean;
  onWaive: (row: ChargeRow) => void;
  onDeferralChanged: () => void;
}) {
  // The charge whose "Defer" or "Undo" runs, set at once so that one press
  // is one request (FE-007).
  const [deferring, setDeferring] = useState<string | undefined>();
  const deferringNow = useRef(false);
  const [deferralFailure, setDeferralFailure] = useState<Failure | undefined>();
  const load = useCallback(
    async (page: number, size: number, signal: AbortSignal) => {
      const outcome = await loadCharges(patronId, page, size, signal);
      return outcome.ok
        ? {
            ok: true as const,
            data: {
              total: outcome.data.total,
              rows: chargeRows(outcome.data.charges),
            },
          }
        : outcome;
    },
    [patronId],
  );
  const paged = usePagedLoad(load, pageSize);

  async function changeDeferral(row: ChargeRow) {
    if (deferringNow.current) {
      return;
    }
    deferringNow.current = true;
    setDeferring(row.id);
    setDeferralFailure(undefined);
    const outcome = await setChargeDeferral(patronId, row.id, !row.deferred);
    deferringNow.current = false;
    setDeferring(undefined);
    setDeferralFailure(outcome.ok ? undefined : outcome.failure);
    paged.reload();
    onDeferralChanged();
  }

  function deferralButtonText(row: ChargeRow): string {
    if (row.deferred) {
      return deferring === row.id ? "Undoing…" : "Undo";
    }
    return deferring === row.id ? "Deferring…" : "Defer";
  }

  return (
    <>
      {deferralFailure !== undefined && (
        <FailureAlert failure={deferralFailure} />
      )}
      <PagedSection
        heading="Charges"
        totalLine={chargesTotalLine}
        emptyLine="No charges."
        paged={paged}
        listArea={listArea}
        table={(rows, busy) => (
          <ResizableTable
            storageKey="charges"
            columns={chargeColumns}
            aria-busy={busy || undefined}
          >
            <TableBody>
              {rows.map((row) => (
                <TableRow key={row.id}>
                  <TableCell className="tabular-nums">{row.date}</TableCell>
                  <TableCell>{row.charge}</TableCell>
                  <TableCell>
                    <LinkedText cell={row.book} />
                  </TableCell>
                  <TableCell className="text-right tabular-nums">
                    {row.amount}
                  </TableCell>
                  <TableCell className="text-right tabular-nums">
                    {row.owed}
                  </TableCell>
                  <TableCell>
                    {row.owing && (
                      <div className="flex items-center gap-2">
                        {row.deferred && (
                          <span className="text-muted-foreground">
                            Deferred
                          </span>
                        )}
                        <Button
                          variant="outline"
                          size="sm"
                          onClick={() => void changeDeferral(row)}
                        >
                          {deferralButtonText(row)}
                        </Button>
                        {waivable && !row.stillOnLoan && (
                          <Button
                            variant="outline"
                            size="sm"
                            onClick={() => {
                              onWaive(row);
                            }}
                          >
                            Waive
                          </Button>
                        )}
                      </div>
                    )}
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </ResizableTable>
        )}
      />
    </>
  );
}

const creditColumns: TableColumn[] = [
  { key: "date", header: "Date" },
  { key: "kind", header: "Kind" },
  { key: "amount", header: "Amount", className: "text-right" },
];

/** "Payments and waivers" (step 9). */
function CreditsSection({
  patronId,
  pageSize,
}: {
  patronId: string;
  pageSize: number | undefined;
}) {
  const load = useCallback(
    async (page: number, size: number, signal: AbortSignal) => {
      const outcome = await loadCredits(patronId, page, size, signal);
      return outcome.ok
        ? {
            ok: true as const,
            data: {
              total: outcome.data.total,
              rows: creditRows(outcome.data.credits),
            },
          }
        : outcome;
    },
    [patronId],
  );
  const paged = usePagedLoad(load, pageSize);

  return (
    <PagedSection
      heading="Payments and waivers"
      totalLine={creditsTotalLine}
      emptyLine="No payments or waivers."
      paged={paged}
      table={(rows, busy) => (
        <ResizableTable
          storageKey="credits"
          columns={creditColumns}
          aria-busy={busy || undefined}
        >
          <TableBody>
            {rows.map((row) => (
              <TableRow key={row.id}>
                <TableCell className="tabular-nums">{row.date}</TableCell>
                <TableCell>{row.kind}</TableCell>
                <TableCell className="text-right tabular-nums">
                  {row.amount}
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </ResizableTable>
      )}
    />
  );
}
