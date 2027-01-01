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
import { ChargesIcon, PaymentIcon, WaiverIcon } from "@/components/ColourIcons";
import { IconText } from "@/components/IconText";
import { ConfirmByTyping } from "@/components/ConfirmByTyping";
import { FailureAlert } from "@/components/FailureAlert";
import { RequiredMark } from "@/components/FormParts";
import { LinkedText } from "@/components/LinkedText";
import { LoadFailure } from "@/components/LoadFailure";
import { PagedSection } from "@/components/PagedSection";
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
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { TableBody, TableCell, TableRow } from "@/components/ui/table";
import { useHolds } from "@/lib/holds";
import { useLoad, usePagedLoad } from "@/lib/useLoad";
import { useWindowPageSize } from "@/lib/useWindowPageSize";
import {
  finishDeposit,
  loadCharges,
  loadCredits,
  loadPatronFines,
  sendConfirmedAction,
} from "./fineApi";
import {
  buttonsHiddenLine,
  chargeRows,
  chargesTotalLine,
  checkCorrectionAmount,
  checkReason,
  correctionQuestion,
  correctionsOffered,
  creditRows,
  creditsTotalLine,
  depositDueLine,
  depositHeldLine,
  finesAnswerView,
  finesSummary,
  finishingLine,
  finishOffered,
  formatAmount,
  notReturnedPart,
  offeredCorrection,
  paidAfterReturnLine,
  payableAmount,
  paymentQuestion,
  settlementDifference,
  settlementLabel,
  settlementQuestion,
  unappliedCreditWarning,
  unfinishedDepositWarning,
  waiverOffered,
  waiverQuestion,
  type ChargeRow,
  type ConfirmedAction,
  type CorrectionsOffered,
  type EntryCorrection,
  type FinesAnswerView,
  type FinesState,
  type TypedInput,
} from "./fines";

/**
 * The patron's amounts and the state of the Fines tab, kept by the patron's
 * page so that the summary card, the tab label, and the tab share them, and
 * so that the minute after a failure (step 7) survives a change of tab.
 *
 * - `answered` takes the answer to an action of the tab: it shows it, loads
 *   the amounts and both tables again (steps 4 to 7), and after a failure
 *   hides every button of the tab that writes for one minute, then loads
 *   everything again.
 * - `tables` changes each time both tables must start again at page 1.
 * - `changed` loads the amounts and both tables again, after an action
 *   elsewhere on the page wrote to the patron's account, such as a renewal of
 *   the membership (brief 029). When that action stopped half-way or its
 *   answer was lost, Koha may still be recording an entry, so the buttons are
 *   hidden for one minute as after a failure of the tab (brief 060, part 2,
 *   step 6). An older answer of the tab then goes, so that the tab says why.
 * - `finish` finishes a deposit movement (brief 060, part 2, step 2). It asks
 *   no question, so staff can change the tab while it runs. `finishing`
 *   therefore lives here, so that one press stays one request.
 *
 * `onAnswered` runs after each action of the tab, so that the page can read
 * the patron's status again, which depends on what the patron owes (brief
 * 030, rule 2). `firstHoldMs` gives how long the buttons are hidden when the
 * page opens: the rest of the minute after an Add patron that stopped
 * half-way, and otherwise 0.
 */
export function usePatronFines(
  patronId: string,
  onAnswered: () => void,
  firstHoldMs: () => number,
): {
  fines: FinesState;
  reload: () => void;
  answer: FinesAnswerView | undefined;
  held: boolean;
  tables: number;
  answered: (view: FinesAnswerView) => void;
  changed: (stopped: boolean) => void;
  finishing: boolean;
  finish: () => Promise<void>;
} {
  const load = useCallback(
    (signal: AbortSignal) => loadPatronFines(patronId, signal),
    [patronId],
  );
  const { state: fines, reload } = useLoad(load);
  const [answer, setAnswer] = useState<FinesAnswerView | undefined>();
  const holds = useHolds<"fines">();
  const [tables, setTables] = useState(0);
  const [finishing, setFinishing] = useState(false);
  // Set at once, so that one press is one request (FE-007).
  const finishingNow = useRef(false);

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

  function changed(stopped: boolean) {
    reloadAll();
    if (stopped) {
      setAnswer(undefined);
      holds.hold("fines", reloadAll);
    }
  }

  // Only when the page opens.
  useEffect(() => {
    const ms = firstHoldMs();
    if (ms > 0) {
      holds.hold("fines", reloadAll, ms);
    }
  }, []);

  async function finish() {
    if (finishingNow.current) {
      return;
    }
    finishingNow.current = true;
    setFinishing(true);
    const outcome = await finishDeposit(patronId);
    finishingNow.current = false;
    setFinishing(false);
    answered(finesAnswerView({ kind: "completion" }, outcome));
  }

  return {
    fines,
    reload,
    answer,
    held: holds.held.has("fines"),
    tables,
    answered,
    changed,
    finishing,
    finish,
  };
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

/** The height of a row of "Charges", with the small button "Waive" or "Correct" (32px), the cell's 6px above and below, and the row's line. */
const chargeRowHeight = 32 + 2 * 6 + 1;

/**
 * The Fines tab (brief 022, part 2, steps 3 to 13, brief 060, part 2, steps 2
 * to 4, and brief 061, part 2, steps 6 to 9). `payer` is the name in the
 * dialogs "Take payment", "Collect deposit", "Hand back deposit", and "Correct
 * entry". `terminated` is undefined until the
 * patron's record has arrived.
 */
export function FinesTab({
  patronId,
  payer,
  terminated,
  state,
}: {
  patronId: string;
  payer: string;
  terminated: boolean | undefined;
  state: ReturnType<typeof usePatronFines>;
}) {
  const { fines, held, answer, tables } = state;
  const [confirming, setConfirming] = useState<
    { action: ConfirmedAction; title: string; question: string } | undefined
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
  const corrections = correctionsOffered(fines, held, state.finishing);
  const warning = unappliedCreditWarning(fines);
  const summary = finesSummary(fines);
  const afterReturn = paidAfterReturnLine(fines);
  const hiddenLine = buttonsHiddenLine(held, answer);
  const unfinished = unfinishedDepositWarning(fines);
  const depositDue = depositDueLine(fines, terminated);
  const difference = settlementDifference(fines, held, terminated);

  async function confirm(typed: TypedInput) {
    if (runningNow.current || confirming === undefined) {
      return;
    }
    runningNow.current = true;
    setRunning(true);
    const { action } = confirming;
    const outcome = await sendConfirmedAction(patronId, action, typed);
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

  function askToCorrect(entry: EntryCorrection) {
    setConfirming({
      action: { kind: "correction", entry },
      ...correctionQuestion(entry, payer),
    });
  }

  // A new key starts both tables again at page 1 (step 11).
  const tablesKey = `${String(tables)}-${String(pageSize)}`;

  return (
    <div className="flex flex-col gap-6">
      {hiddenLine !== undefined && (
        <p role="status" className="text-body">
          {hiddenLine}
        </p>
      )}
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
          {/* "Finish" stands below the warning, not in it, so that it stays
              when staff close the warning. */}
          {unfinished !== undefined && (
            <div className="flex flex-col items-start gap-2">
              <Alert
                role="status"
                variant="warning"
                className="max-w-2xl"
                message={unfinished}
              >
                <TriangleAlertIcon aria-hidden="true" />
                <AlertTitle>{unfinished}</AlertTitle>
              </Alert>
              <div className="flex items-center gap-4">
                {finishOffered(fines, held) && (
                  <Button onClick={() => void state.finish()}>Finish</Button>
                )}
                <p role="status" className="text-small text-muted-foreground">
                  {state.finishing ? finishingLine : ""}
                </p>
              </div>
            </div>
          )}
          <div className="flex min-h-9 items-center gap-4">
            <p className="text-card-title tabular-nums">
              Owes: {summary.owes}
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
          <div className="flex min-h-9 items-center gap-4 text-body tabular-nums">
            <p>{depositHeldLine(fines)}</p>
            {depositDue !== undefined && <p>{depositDue}</p>}
            {difference !== undefined && (
              <Button
                variant="outline"
                onClick={() => {
                  setConfirming({
                    action: { kind: "settlement", difference },
                    ...settlementQuestion(difference, payer),
                  });
                }}
              >
                {settlementLabel(difference)}
              </Button>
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
        corrections={corrections}
        onCorrect={askToCorrect}
      />
      <CreditsSection
        key={`credits-${tablesKey}`}
        patronId={patronId}
        pageSize={pageSize}
        corrections={corrections}
        onCorrect={askToCorrect}
      />

      {confirming !== undefined && (
        <ConfirmDialog
          title={confirming.title}
          question={confirming.question}
          action={confirming.action}
          running={running}
          onConfirm={(typed) => void confirm(typed)}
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
 * The line after an action of the tab (steps 4 to 7). It stays while staff
 * act again, so each answer is a new message (brief 040, step 5).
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

/** What a dialog says while its request runs (FE-007). */
const runningLines: Record<ConfirmedAction["kind"], string> = {
  payment: "Recording…",
  waiver: "Waiving…",
  settlement: "Recording…",
  correction: "Correcting…",
};

/**
 * The dialogs "Take payment" and "Waive charge" (steps 3 and 5), "Collect
 * deposit" and "Hand back deposit" (brief 060, part 2, step 2), and "Correct
 * entry" (brief 061, part 2, step 7). Staff give the reason of a waiver or a
 * correction and confirm it by typing "confirm" (brief 014, part 2, step 7);
 * the others keep the plain question. `onConfirm` gets what staff typed. While
 * the request runs, the dialog says what is happening, cannot be closed, and
 * ignores a further press (FE-007).
 */
export function ConfirmDialog({
  title,
  question,
  action,
  running,
  onConfirm,
  onCancel,
}: {
  title: string;
  question: string;
  action: ConfirmedAction;
  running: boolean;
  onConfirm: (typed: TypedInput) => void;
  onCancel: () => void;
}) {
  const { kind } = action;
  const status = (
    <p role="status" className="text-small text-muted-foreground">
      {running ? runningLines[kind] : ""}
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
          <DialogTitle icon={kind === "waiver" ? WaiverIcon : PaymentIcon}>
            {title}
          </DialogTitle>
          <DialogDescription>{question}</DialogDescription>
        </DialogHeader>
        {kind === "waiver" || kind === "correction" ? (
          <ReasonForm
            actionLabel={kind === "waiver" ? "Waive" : "Correct"}
            amountLeft={
              kind === "correction" && action.entry.kind === "payment"
                ? action.entry.correctable
                : undefined
            }
            running={running}
            status={status}
            onConfirm={onConfirm}
          />
        ) : (
          <DialogFooter className="items-center">
            {status}
            <Button variant="outline" disabled={running} onClick={onCancel}>
              Cancel
            </Button>
            <Button
              onClick={() => {
                onConfirm({ reason: "" });
              }}
            >
              {kind === "payment" ? "Record payment" : "Record"}
            </Button>
          </DialogFooter>
        )}
      </DialogContent>
    </Dialog>
  );
}

/**
 * The fields and the buttons of the dialogs "Waive charge" (step 5) and
 * "Correct entry" (brief 061, part 2, step 7). The dialog draws them anew each
 * time it opens, so "Reason" starts empty. `amountLeft` is the part of a
 * payment that is not yet corrected, at which the field "Amount" starts;
 * without it, there is no such field.
 */
function ReasonForm({
  actionLabel,
  amountLeft,
  running,
  status,
  onConfirm,
}: {
  actionLabel: string;
  amountLeft: number | undefined;
  running: boolean;
  status: ReactNode;
  onConfirm: (typed: TypedInput) => void;
}) {
  const reasonId = useId();
  const reasonLineId = `${reasonId}-line`;
  const amountId = useId();
  const amountLineId = `${amountId}-line`;
  const [reasonText, setReasonText] = useState("");
  const [amountText, setAmountText] = useState(
    amountLeft === undefined ? "" : formatAmount(amountLeft),
  );
  const { reason, line: reasonLine, tooLong } = checkReason(reasonText);
  const { amount, line: amountLine } =
    amountLeft === undefined
      ? { amount: undefined, line: undefined }
      : checkCorrectionAmount(amountText, amountLeft);
  const blockingLines = [
    ...(amountLine === undefined ? [] : [amountLineId]),
    ...(reasonLine === undefined ? [] : [reasonLineId]),
  ];

  return (
    <ConfirmByTyping
      actionLabel={actionLabel}
      cancelDisabled={running}
      status={status}
      blockedBy={
        blockingLines.length === 0 ? undefined : blockingLines.join(" ")
      }
      onConfirm={() => {
        if (reason !== undefined) {
          onConfirm({ reason, amount });
        }
      }}
    >
      {amountLeft !== undefined && (
        <div className="flex flex-col gap-1.5">
          <Label htmlFor={amountId}>
            Amount
            <RequiredMark />
          </Label>
          <Input
            id={amountId}
            type="number"
            inputMode="decimal"
            step="any"
            className="max-w-40"
            aria-required
            aria-invalid={amountLine !== undefined}
            aria-describedby={
              amountLine === undefined ? undefined : amountLineId
            }
            readOnly={running}
            value={amountText}
            onChange={(event) => {
              setAmountText(event.target.value);
            }}
          />
          {amountLine !== undefined && (
            <p id={amountLineId} className="text-small text-destructive">
              {amountLine}
            </p>
          )}
        </div>
      )}
      <div className="flex flex-col gap-1.5">
        <Label htmlFor={reasonId}>
          Reason
          <RequiredMark />
        </Label>
        <Input
          id={reasonId}
          type="text"
          autoComplete="off"
          aria-required
          aria-invalid={tooLong}
          aria-describedby={reasonLine === undefined ? undefined : reasonLineId}
          readOnly={running}
          value={reasonText}
          onChange={(event) => {
            setReasonText(event.target.value);
          }}
        />
        {reasonLine !== undefined && (
          <p
            id={reasonLineId}
            className={
              tooLong
                ? "text-small text-destructive"
                : "text-small text-muted-foreground"
            }
          >
            {reasonLine}
          </p>
        )}
      </div>
    </ConfirmByTyping>
  );
}

/** The button "Correct" of an entry, or nothing when the entry does not show it at the moment (brief 061, part 2, step 6). */
function CorrectButton({
  entry,
  offered,
  onCorrect,
}: {
  entry: EntryCorrection | undefined;
  offered: CorrectionsOffered;
  onCorrect: (entry: EntryCorrection) => void;
}) {
  const correction = offeredCorrection(entry, offered);
  return (
    correction !== undefined && (
      <Button
        variant="outline"
        size="sm"
        onClick={() => {
          onCorrect(correction);
        }}
      >
        Correct
      </Button>
    )
  );
}

/** The column "No.", Koha's number of the entry, which is the first of both tables (brief 061, part 2, step 6). */
const numberColumn: TableColumn = {
  key: "number",
  header: "No.",
  className: "text-right",
};

/**
 * The last column of "Charges" stays in sight while the table scrolls
 * sideways: a book and the note of a correcting entry together make the table
 * wider than the window, and "Waive" and "Correct" would be out of it.
 */
const actionColumnClassName = "sticky right-0 z-10 bg-card";

const chargeColumns: TableColumn[] = [
  numberColumn,
  { key: "date", header: "Date" },
  { key: "charge", header: "Charge" },
  { key: "book", header: "Book" },
  { key: "note", header: "Note" },
  { key: "checkedOut", header: "Checked out" },
  { key: "due", header: "Due" },
  { key: "checkedIn", header: "Checked in" },
  { key: "amount", header: "Amount", className: "text-right" },
  { key: "owed", header: "Owed", className: "text-right" },
  { key: "action", header: "", className: actionColumnClassName },
];

/**
 * "Charges" (steps 5 and 8). `waivable` says whether "Waive" shows at all, and
 * `ChargeRow.waivable` which charges have it. `corrections` says which entries
 * show "Correct" at the moment (brief 061, part 2, step 6).
 */
function ChargesSection({
  patronId,
  pageSize,
  listArea,
  waivable,
  onWaive,
  corrections,
  onCorrect,
}: {
  patronId: string;
  pageSize: number | undefined;
  listArea: RefObject<HTMLDivElement | null>;
  waivable: boolean;
  onWaive: (row: ChargeRow) => void;
  corrections: CorrectionsOffered;
  onCorrect: (entry: EntryCorrection) => void;
}) {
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

  return (
    <PagedSection
      icon={ChargesIcon}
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
                <TableCell className="text-right tabular-nums">
                  {row.id}
                </TableCell>
                <TableCell className="tabular-nums">{row.date}</TableCell>
                <TableCell>{row.charge}</TableCell>
                <TableCell>
                  <LinkedText cell={row.book} />
                </TableCell>
                <TableCell>{row.note}</TableCell>
                <TableCell className="tabular-nums">{row.checkedOut}</TableCell>
                <TableCell className="tabular-nums">{row.due}</TableCell>
                <TableCell className="tabular-nums">{row.checkedIn}</TableCell>
                <TableCell className="text-right tabular-nums">
                  {row.amount}
                </TableCell>
                <TableCell className="text-right tabular-nums">
                  {row.owed}
                </TableCell>
                <TableCell className={actionColumnClassName}>
                  <span className="flex gap-2">
                    {waivable && row.waivable && (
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
                    <CorrectButton
                      entry={row.correction}
                      offered={corrections}
                      onCorrect={onCorrect}
                    />
                  </span>
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </ResizableTable>
      )}
    />
  );
}

const creditColumns: TableColumn[] = [
  numberColumn,
  { key: "date", header: "Date" },
  { key: "kind", header: "Kind" },
  { key: "amount", header: "Amount", className: "text-right" },
  { key: "reason", header: "Reason" },
  { key: "action", header: "" },
];

/** "Payments and waivers" (step 9, and brief 061, part 2, step 6). */
function CreditsSection({
  patronId,
  pageSize,
  corrections,
  onCorrect,
}: {
  patronId: string;
  pageSize: number | undefined;
  corrections: CorrectionsOffered;
  onCorrect: (entry: EntryCorrection) => void;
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
      icon={PaymentIcon}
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
                <TableCell className="text-right tabular-nums">
                  {row.id}
                </TableCell>
                <TableCell className="tabular-nums">{row.date}</TableCell>
                <TableCell>
                  <IconText icon={row.icon} text={row.kind} />
                </TableCell>
                <TableCell className="text-right tabular-nums">
                  {row.amount}
                </TableCell>
                <TableCell>{row.reason}</TableCell>
                <TableCell>
                  <CorrectButton
                    entry={row.correction}
                    offered={corrections}
                    onCorrect={onCorrect}
                  />
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </ResizableTable>
      )}
    />
  );
}
