import { useEffect, useId, useRef, useState, type ReactNode } from "react";
import {
  CircleCheckIcon,
  PencilIcon,
  TriangleAlertIcon,
  XIcon,
} from "lucide-react";
import { useLocation, useNavigate, useParams } from "react-router";
import { PageHeading } from "@/components/IconHeading";
import type { Failure } from "@/api/failure";
import { FailureAlert } from "@/components/FailureAlert";
import { localStorageSource, rememberLoadedPatron } from "@/home/recentPatrons";
import { LoadFailure } from "@/components/LoadFailure";
import { LeaveGuard } from "@/components/LeaveGuard";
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
import {
  finesTabLabel,
  leaveWhileFinishingQuestion,
  payerName,
} from "@/fines/fines";
import {
  FinesTab,
  finesSummaryRows,
  usePatronFines,
} from "@/fines/PatronFines";
import { useLostLoans } from "@/loans/LostLoans";
import { BooksOnLoan, CheckOutBook, usePatronLoans } from "@/loans/PatronLoans";
import { RenewBook, useRenewals, type Renewals } from "@/loans/Renewals";
import { nextPatronTypeValue } from "@/membership/membership";
import { RenewDialog, UpgradeDialog } from "@/membership/MembershipDialogs";
import { TerminateDialog } from "@/membership/TerminateDialog";
import {
  detailsOrder,
  patronDetailsProblems,
  patronUpdateRequest,
  type FocusAfterFailedAdd,
  type PatronDetailsField,
  type PatronDetailsValues,
  type PatronField,
} from "@/patrons/addPatronForm";
import type { PatronRecord, PatronType } from "@/patrons/answers";
import { depositLine, enrolmentFeeLine } from "@/patrons/display";
import {
  editPageState,
  formValuesOfRecord,
  loadingEditPage,
  type EditPageState,
} from "@/patrons/editPatron";
import { PatronDetailsFields } from "@/patrons/PatronDetails";
import {
  loadPatron,
  loadPatronTypeList,
  updatePatron,
} from "@/patrons/patronApi";
import { patronLabels } from "@/patrons/labels";
import {
  holdAfterAddMs,
  patronAddedWarning,
  portraitNotSavedTitle,
  readPatronAdded,
  uploadAgainText,
  withPortraitSaved,
  type PatronAdded,
} from "@/patrons/patronAdded";
import {
  canSave,
  changesSavedLine,
  closeEditAnswer,
  discardChangesQuestion,
  leaveWithUnsavedChangesQuestion,
  patronSummary,
  patronTitle,
  saveAnswerView,
  saveLine,
  type PatronSummary,
  type SaveState,
} from "@/patrons/patronPage";
import { StatusMark } from "@/patrons/StatusMark";
import { statusText } from "@/patrons/status";
import { PatronReservations } from "@/reservations/PatronReservations";
import { ReturnForm } from "@/returns/ReturnForm";
import { reloadsReturns, type ReturnView } from "@/returns/returns";
import { changedFields, shownProblems } from "@/lib/saveButton";
import { PatronPortrait } from "@/portraits/PatronPortrait";
import {
  CheckInIcon,
  CheckOutIcon,
  EditPatronIcon,
  FinesIcon,
  PatronIcon,
  ReadyForPickupIcon,
  RenewIcon,
} from "@/components/ColourIcons";
import { TabBar } from "@/components/TabBar";

/**
 * The patron's page, `/patrons/{id}` (brief 020, part 2, steps 1 to 6): the
 * summary card with the portrait, the patron's essential details, the note,
 * and "Edit", which opens the dialog "Edit patron"; below it, the tabs "Check
 * out", "Check in", "Renew", "Fines", and "Reservations" with "Books on loan"
 * (brief 017, part 2, steps 10, 11, and 13, and briefs 021, 022, and 023).
 * It also shows the panels of a successful add (brief 003, part 2, step 4,
 * and brief 018, part 2, step 5).
 */
export function PatronPage() {
  const { id = "" } = useParams();
  const location = useLocation();
  const navigate = useNavigate();
  const state: unknown = location.state;
  const added = readPatronAdded(state);

  // Once a portrait is saved here, the panel about the portrait goes, also
  // after a reload, because the page's state in the history changes too.
  function portraitSaved() {
    if (added?.portraitNotSaved === true) {
      void navigate(location.pathname, {
        replace: true,
        state: withPortraitSaved(state),
      });
    }
  }

  const panels = (
    <>
      {added !== undefined && <PatronAddedPanel added={added} />}
      {added?.portraitNotSaved === true && (
        <Alert role="status" variant="warning" className="max-w-2xl">
          <TriangleAlertIcon aria-hidden="true" />
          <AlertTitle>{portraitNotSavedTitle}</AlertTitle>
          <AlertDescription>{uploadAgainText}</AlertDescription>
        </Alert>
      )}
    </>
  );

  // A new key for each patron, so that nothing of another patron stays.
  return (
    <PatronView
      key={id}
      id={id}
      added={added}
      panels={panels}
      onPortraitSaved={portraitSaved}
    />
  );
}

/** The panel "Patron added", which shows only when the page was reached from a successful add. */
function PatronAddedPanel({ added }: { added: PatronAdded }) {
  const warning = patronAddedWarning(added);
  const deposit = depositLine(added.deposit);

  return (
    <Alert
      role="status"
      variant={warning === undefined ? "success" : "warning"}
      className="max-w-2xl"
    >
      {warning === undefined ? (
        <CircleCheckIcon aria-hidden="true" />
      ) : (
        <TriangleAlertIcon aria-hidden="true" />
      )}
      <AlertTitle>Patron added</AlertTitle>
      <AlertDescription>
        {enrolmentFeeLine(added.enrolmentFee, added.enrolmentFeePayment)}
      </AlertDescription>
      {deposit !== undefined && <AlertDescription>{deposit}</AlertDescription>}
      {warning !== undefined && (
        <AlertDescription className="text-warning">{warning}</AlertDescription>
      )}
    </Alert>
  );
}

function PatronView({
  id,
  added,
  panels,
  onPortraitSaved,
}: {
  id: string;
  /** The add that led to the page, or undefined when it was reached another way. */
  added: PatronAdded | undefined;
  panels: ReactNode;
  onPortraitSaved: () => void;
}) {
  // The record and the list of patron types (brief 017, step 9). "Try again"
  // loads them again.
  const [attempt, setAttempt] = useState(0);
  const [record, setRecord] = useState<EditPageState>(loadingEditPage);
  // Whether the dialog "Edit patron" is open (step 2).
  const [editing, setEditing] = useState(false);
  // True after a save, until staff edit again (step 3).
  const [justSaved, setJustSaved] = useState(false);
  // The open dialog of brief 029 or brief 030, and the line above the card
  // after a success (brief 029, part 2, step 5), until staff open a dialog
  // again.
  const [membershipDialog, setMembershipDialog] = useState<
    MembershipDialog | undefined
  >();
  const [membershipLine, setMembershipLine] = useState<string | undefined>();
  const loans = usePatronLoans(id);
  // Bumped after an action of the Fines tab, so that the patron is read again
  // without clearing the card: the status depends on what the patron owes
  // (brief 030, rule 2).
  const [refresh, setRefresh] = useState(0);
  const fines = usePatronFines(
    id,
    () => {
      setRefresh((count) => count + 1);
    },
    () => holdAfterAddMs(added, Date.now()),
  );
  const renewals = useRenewals(id, loans.reload);
  // After "Lost" (brief 039, part 2, steps 3 and 6) and after a check-in
  // (brief 017, part 2, step 13), "Owes", the label of the tab "Fines", and
  // the status load again, with "Books on loan": the patron may owe a fine or
  // be suspended now (brief 030).
  function reloadOwed() {
    fines.changed(false);
    setRefresh((count) => count + 1);
  }
  const lost = useLostLoans(id, loans.reload, reloadOwed);
  const lineId = useId();

  useEffect(() => {
    const controller = new AbortController();
    void Promise.all([
      loadPatron(id, controller.signal),
      loadPatronTypeList(controller.signal),
    ]).then(([patron, patronTypes]) => {
      if (controller.signal.aborted) {
        return;
      }
      const next = editPageState(patron, patronTypes);
      setRecord(next);
      // The home page lists the patrons whose page loaded last (brief 043,
      // part 3, rule 2).
      rememberLoadedPatron(localStorageSource, next);
    });
    return () => {
      controller.abort();
    };
  }, [id, attempt]);

  // Only a record that was read replaces the card, so that a failed read
  // does not hide the patron's details.
  useEffect(() => {
    if (refresh === 0) {
      return undefined;
    }
    const controller = new AbortController();
    void loadPatron(id, controller.signal).then((patron) => {
      if (controller.signal.aborted) {
        return;
      }
      setRecord((current) => {
        if (current.kind !== "ready") {
          return current;
        }
        const next = editPageState(patron, {
          ok: true,
          data: current.patronTypes,
        });
        return next.kind === "ready" ? next : current;
      });
    });
    return () => {
      controller.abort();
    };
  }, [id, refresh]);

  function tryAgain() {
    setRecord(loadingEditPage);
    setAttempt((count) => count + 1);
  }

  function openMembershipDialog(dialog: MembershipDialog) {
    setJustSaved(false);
    setMembershipLine(undefined);
    setMembershipDialog(dialog);
  }

  // A patron that Koha does not have: there is nothing to show, change, or
  // check out to. The load does not hide the service account, so its page
  // shows as any patron's, as before; only a save of it is refused, with 404
  // (brief 009, part 3, rule 4).
  if (record.kind === "not-found") {
    return (
      <div className="flex flex-col gap-6">
        <PageHeading icon={PatronIcon}>{patronTitle(undefined)}</PageHeading>
        {panels}
        <div className="max-w-2xl">
          <FailureAlert failure={record.failure} />
        </div>
      </div>
    );
  }

  const ready = record.kind === "ready";
  // "Upgrade", "Renew membership", and "Terminate" are disabled while Koha may
  // still be changing the deposit held that their dialogs would show: for the
  // minute that hides the buttons of the Fines tab, and while "Finish" runs
  // (brief 060, part 2, step 6). So no dialog is open with older amounts when
  // "Finish" fails, and the dialog that starts the minute itself no longer
  // offers its action.
  const depositMayChange = fines.held || fines.finishing;
  const summary = ready
    ? patronSummary(record.record, record.patronTypes)
    : undefined;

  let facts: ReactNode;
  if (record.kind === "failed") {
    facts = <LoadFailure failure={record.failure} onTryAgain={tryAgain} />;
  } else if (record.kind === "empty") {
    facts = (
      <Alert>
        <AlertTitle>{record.message}</AlertTitle>
      </Alert>
    );
  } else {
    facts = (
      <SummaryFacts
        record={ready ? record.record : undefined}
        summary={summary}
        nextPatronType={
          ready
            ? nextPatronTypeValue(record.record, record.patronTypes)
            : undefined
        }
        terminateAction={
          ready && record.record.status.state !== "terminated" ? (
            <Button
              variant="outline"
              size="sm"
              disabled={depositMayChange}
              onClick={() => {
                openMembershipDialog("terminate");
              }}
            >
              Terminate
            </Button>
          ) : undefined
        }
        membershipActions={
          <>
            <Button
              variant="outline"
              size="sm"
              disabled={!ready || depositMayChange}
              onClick={() => {
                openMembershipDialog("upgrade");
              }}
            >
              Upgrade
            </Button>
            <Button
              variant="outline"
              size="sm"
              disabled={!ready || depositMayChange}
              onClick={() => {
                openMembershipDialog("renew");
              }}
            >
              Renew membership
            </Button>
          </>
        }
        moneyRows={finesSummaryRows(fines.fines)}
      />
    );
  }

  const membershipProps =
    ready && membershipDialog !== undefined
      ? {
          patronId: id,
          record: record.record,
          patronTypes: record.patronTypes,
          onClose: () => {
            setMembershipDialog(undefined);
          },
          // While the dialog is open, only a record that was read replaces
          // the card, so that a failed read does not close the dialog.
          onRecordRead: (next: EditPageState) => {
            if (next.kind === "ready") {
              setRecord(next);
            }
          },
          fines,
          onDone: (line: string, next: EditPageState) => {
            setMembershipDialog(undefined);
            setMembershipLine(line);
            setRecord(next);
          },
        }
      : undefined;

  return (
    <div className="flex flex-col gap-4">
      {/* Here and not on the Fines tab, which staff can leave while "Finish"
          runs (brief 060, part 2, step 2). */}
      {fines.finishing && <LeaveGuard question={leaveWhileFinishingQuestion} />}
      <PageHeading icon={PatronIcon}>
        {patronTitle(ready ? record.record : undefined)}
      </PageHeading>
      {panels}
      {membershipLine !== undefined && (
        <Alert role="status" variant="success" className="max-w-2xl">
          <CircleCheckIcon aria-hidden="true" />
          <AlertTitle>{membershipLine}</AlertTitle>
        </Alert>
      )}

      <section
        aria-label="Patron summary"
        className="flex flex-wrap items-start gap-x-8 gap-y-4 rounded-xl border border-border p-4"
      >
        <PatronPortrait
          patronId={id}
          name={summary?.name}
          onSaved={onPortraitSaved}
        />
        <div className="min-w-80 flex-1">{facts}</div>
        {(record.kind === "loading" || ready) && (
          <div className="flex min-w-60 flex-1 flex-col gap-1">
            <span className="text-label text-muted-foreground">Note</span>
            <p className="text-body break-words whitespace-pre-wrap">
              {summary?.note}
            </p>
          </div>
        )}
        <div className="ml-auto flex flex-col items-end gap-1.5">
          <Button
            variant="outline"
            disabled={!ready}
            aria-describedby={justSaved ? lineId : undefined}
            onClick={() => {
              setJustSaved(false);
              setMembershipLine(undefined);
              setEditing(true);
            }}
          >
            <PencilIcon aria-hidden="true" />
            Edit
          </Button>
          <p
            id={lineId}
            role="status"
            className="text-small text-muted-foreground"
          >
            {justSaved ? changesSavedLine : ""}
          </p>
        </div>
      </section>

      {/* A new dialog for each opening, so that it starts from the record. */}
      {editing && ready && (
        <EditPatronDialog
          id={id}
          record={record.record}
          patronTypes={record.patronTypes}
          onClose={() => {
            setEditing(false);
          }}
          onSaved={(next) => {
            setEditing(false);
            setJustSaved(true);
            setRecord(next);
          }}
        />
      )}

      {/* A new dialog for each opening, so that it reads the choices again
          (brief 029, part 2, steps 2 to 7). */}
      {membershipProps !== undefined && membershipDialog === "upgrade" && (
        <UpgradeDialog {...membershipProps} />
      )}
      {membershipProps !== undefined && membershipDialog === "renew" && (
        <RenewDialog {...membershipProps} />
      )}
      {/* Brief 030, part 2, step 8. It stays open after a stop part-way,
          when the card no longer shows "Terminate". */}
      {membershipProps !== undefined && membershipDialog === "terminate" && (
        <TerminateDialog {...membershipProps} />
      )}

      <PatronActions
        patronId={id}
        onLoansChanged={loans.reload}
        onReturnAnswer={(view) => {
          // Brief 017, part 2, step 13: after a check-in, or a server failure
          // after which the book may have been checked in.
          if (reloadsReturns(view)) {
            loans.reload();
            reloadOwed();
          }
        }}
        renewals={renewals}
        fines={fines}
        payer={
          ready
            ? payerName(record.record.firstName, record.record.lastName)
            : payerName(undefined, undefined)
        }
        terminated={
          ready ? record.record.status.state === "terminated" : undefined
        }
      >
        <BooksOnLoan
          list={loans.list}
          onTryAgain={loans.reload}
          renewals={renewals}
          lost={lost}
        />
      </PatronActions>
    </div>
  );
}

/** The dialogs of the summary card (briefs 029 and 030). */
type MembershipDialog = "upgrade" | "renew" | "terminate";

/**
 * The labels and values of the summary card (step 1). Before the record
 * arrives, the labels show without values (step 5). The two dates replace
 * "Membership" (brief 024, step 1), and "Group" is gone (brief 028, part 2,
 * step 6). "Upgrade" and "Renew membership" follow the expiration date, and
 * "Next patron type" shows only when a type is booked (brief 029, part 2,
 * step 1). The row "Status" shows the status of brief 030, part 2, step 5,
 * with "Terminate" (step 8). `moneyRows` is "Owes" (brief 022, part 2,
 * step 1, without "Late books" since brief 024, step 2).
 */
function SummaryFacts({
  record,
  summary,
  nextPatronType,
  terminateAction,
  membershipActions,
  moneyRows,
}: {
  record: PatronRecord | undefined;
  summary: PatronSummary | undefined;
  /** "Terminate" beside the status, for a patron who is not terminated (brief 030, part 2, step 8). */
  terminateAction: ReactNode;
  /** "{type} from {date}" when a type is booked (brief 029, part 2, step 1). */
  nextPatronType: string | undefined;
  /** "Upgrade" and "Renew membership", beside the membership dates (brief 029, part 2, step 1). */
  membershipActions: ReactNode;
  moneyRows: [string, ReactNode][];
}) {
  const rows: [string, ReactNode][] = [
    [
      "Status",
      record === undefined ? (
        ""
      ) : (
        <span className="flex flex-wrap items-center gap-x-4 gap-y-1">
          <StatusMark
            state={record.status.state}
            text={statusText(record.status)}
          />
          {terminateAction}
        </span>
      ),
    ],
    [patronLabels.card, summary?.card],
    ["Name", summary?.name],
    [patronLabels.dateEnrolled, summary?.registrationDate],
    [
      patronLabels.expiryDate,
      <span className="flex flex-wrap items-center gap-x-4 gap-y-1">
        <span>{summary?.expirationDate}</span>
        <span className="flex gap-2">{membershipActions}</span>
      </span>,
    ],
    // Brief 034, part 2, step 6.
    ["Last modified", summary?.lastModified],
    [patronLabels.patronType, summary?.patronType],
    ...(nextPatronType === undefined
      ? []
      : [["Next patron type", nextPatronType] satisfies [string, ReactNode]]),
    ...moneyRows,
  ];

  return (
    <dl
      aria-busy={record === undefined || undefined}
      className="grid grid-cols-[max-content_minmax(0,1fr)] gap-x-6 gap-y-2"
    >
      {rows.map(([label, value]) => (
        <div key={label} className="contents">
          <dt className="text-label text-muted-foreground">{label}</dt>
          <dd className="break-words tabular-nums">{value}</dd>
        </div>
      ))}
    </dl>
  );
}

/**
 * The dialog "Edit patron" (steps 2 to 4). The page mounts it when staff
 * choose "Edit" and removes it when it closes, so that each opening starts
 * from the record.
 *
 * - Changing a field, the line, and "Save changes" follow brief 017, steps 3
 *   to 5 (FE-007).
 * - A save follows brief 017, steps 5 to 7: on success the page reads the
 *   patron again and `onSaved` receives what it read; a refusal, a server
 *   failure, or no response keeps the dialog open with what staff typed.
 * - "Cancel", Escape, and the close button close the dialog, asking first
 *   when a field has changed. A click outside does nothing. While a save
 *   runs, nothing closes it.
 * - With a changed field, leaving the page asks first (brief 017, step 8).
 */
function EditPatronDialog({
  id,
  record,
  patronTypes,
  onClose,
  onSaved,
}: {
  id: string;
  record: PatronRecord;
  /** The list that the patron's page read, which a save keeps. */
  patronTypes: PatronType[];
  onClose: () => void;
  onSaved: (next: EditPageState) => void;
}) {
  // The values of the record, and what the fields hold now.
  const [saved] = useState<PatronDetailsValues>(() =>
    formValuesOfRecord(record),
  );
  const [values, setValues] = useState<PatronDetailsValues>(saved);
  // The fields that staff have changed, which show their messages (FE-007).
  const [changedByStaff, setChangedByStaff] = useState<
    ReadonlySet<PatronField>
  >(() => new Set());
  // The answer of the last save that failed, with the line that follows it
  // after a server failure, and the field it names (brief 017, step 7).
  const [failure, setFailure] = useState<
    { failure: Failure; afterFailure: string | undefined } | undefined
  >();
  const [fieldMessage, setFieldMessage] = useState<
    { field: PatronField; message: string } | undefined
  >();
  // True from the press of "Save changes" until the patron has been read again.
  const [saving, setSaving] = useState(false);
  // Whether "Discard your changes?" shows (step 4).
  const [asking, setAsking] = useState(false);
  // A new object for each failed save, so that the same target can be focused again.
  const [focusRequest, setFocusRequest] = useState<
    FocusAfterFailedAdd | undefined
  >();

  const controls = useRef<Partial<Record<PatronField, HTMLElement | null>>>({});
  // Set at once, before React renders, so that one press is one request.
  const savingNow = useRef(false);
  const failurePanel = useRef<HTMLDivElement>(null);
  // Aborted when the dialog goes, so that a save that ends later changes nothing.
  const mounted = useRef<AbortController | undefined>(undefined);
  const lineId = useId();

  useEffect(() => {
    const controller = new AbortController();
    mounted.current = controller;
    return () => {
      controller.abort();
    };
  }, []);

  // Runs after the failure panel is drawn, so that the field or the panel can
  // take the focus (brief 003, part 2, steps 5 and 6).
  useEffect(() => {
    if (focusRequest === undefined) {
      return;
    }
    if (focusRequest.kind === "field") {
      controls.current[focusRequest.field]?.focus();
    } else {
      failurePanel.current?.focus();
    }
  }, [focusRequest]);

  const problems = patronDetailsProblems(values);
  const changed = changedFields(detailsOrder, values, saved);
  const saveState: SaveState = {
    saving,
    changed: changed.size,
    valid: Object.keys(problems).length === 0,
  };
  const saveEnabled = canSave(saveState);

  // Once any field has changed, every invalid field shows its message
  // (brief 017, step 3). The backend's answer for a field shows below it
  // until staff change that field (brief 017, step 7).
  const shown = shownProblems<PatronField>(problems, changedByStaff, {
    kind: "edit",
    changed: changed.size > 0,
  });
  const fieldProblems =
    fieldMessage === undefined
      ? shown
      : { [fieldMessage.field]: fieldMessage.message, ...shown };

  function change<Field extends PatronDetailsField>(
    field: Field,
    value: PatronDetailsValues[Field],
  ) {
    // Nothing changes while a save runs.
    if (savingNow.current) {
      return;
    }
    const next = { ...values, [field]: value };
    setValues(next);
    const touched: ReadonlySet<PatronField> = changedFields(
      detailsOrder,
      next,
      values,
    );
    if (touched.size > 0) {
      setChangedByStaff((current) => new Set([...current, ...touched]));
    }
    if (fieldMessage !== undefined && touched.has(fieldMessage.field)) {
      setFieldMessage(undefined);
    }
  }

  /** "Cancel", Escape, or the close button (step 4). */
  function requestClose() {
    const answer = closeEditAnswer({
      saving: savingNow.current,
      changed: changed.size,
    });
    if (answer === "close") {
      onClose();
    } else if (answer === "ask") {
      setAsking(true);
    }
  }

  async function save() {
    const signal = mounted.current?.signal;
    if (savingNow.current || !saveEnabled || signal === undefined) {
      return;
    }
    /** Whether the dialog has gone since the save started. */
    const gone = () => signal.aborted;
    savingNow.current = true;
    setSaving(true);
    setFailure(undefined);
    setFieldMessage(undefined);

    const answer = saveAnswerView(
      await updatePatron(id, patronUpdateRequest(values)),
      values,
    );
    if (gone()) {
      return;
    }
    if (answer.kind !== "saved") {
      savingNow.current = false;
      setSaving(false);
      setValues(answer.values);
      setFailure({
        failure: answer.failure,
        afterFailure: answer.afterFailure,
      });
      setFieldMessage(answer.fieldMessage);
      setFocusRequest(answer.focus);
      return;
    }

    // Koha answers without the record, so the page reads the patron again
    // (brief 017, step 6). The list of patron types has not changed.
    const patron = await loadPatron(id, signal);
    if (gone()) {
      return;
    }
    onSaved(editPageState(patron, { ok: true, data: patronTypes }));
  }

  return (
    <Dialog
      open
      // A click outside does nothing (step 4).
      disablePointerDismissal
      onOpenChange={(open, details) => {
        if (!open && details.reason !== "outside-press") {
          requestClose();
        }
      }}
    >
      {changed.size > 0 && (
        <LeaveGuard question={leaveWithUnsavedChangesQuestion} />
      )}
      <DialogContent className="max-w-5xl">
        <DialogHeader>
          <DialogTitle icon={EditPatronIcon}>Edit patron</DialogTitle>
        </DialogHeader>

        {failure !== undefined && (
          <FailureAlert
            ref={failurePanel}
            tabIndex={-1}
            failure={failure.failure}
          >
            {failure.afterFailure !== undefined && (
              <AlertDescription>{failure.afterFailure}</AlertDescription>
            )}
          </FailureAlert>
        )}

        <PatronDetailsFields
          values={values}
          problems={fieldProblems}
          invalidField={fieldMessage?.field}
          changed={changed}
          stored={saved}
          readOnly={saving}
          onChange={change}
          register={(field) => (element) => {
            controls.current[field] = element;
          }}
        />

        <div className="flex flex-wrap items-center gap-x-4 gap-y-2">
          <Button
            disabled={!saveEnabled}
            aria-describedby={lineId}
            onClick={() => void save()}
          >
            Save changes
          </Button>
          <DialogClose render={<Button variant="outline" />} disabled={saving}>
            Cancel
          </DialogClose>
          <p
            id={lineId}
            role="status"
            className="text-small text-muted-foreground"
          >
            {saveLine(saveState)}
          </p>
        </div>

        {/* Last in the dialog, so that the first field, not this button,
            takes the focus when the dialog opens. */}
        <DialogClose
          render={
            <Button
              variant="ghost"
              size="icon"
              className="absolute top-4 right-4"
            />
          }
          disabled={saving}
          aria-label="Close"
        >
          <XIcon aria-hidden="true" />
        </DialogClose>

        <Dialog
          open={asking}
          disablePointerDismissal
          onOpenChange={(open) => {
            if (!open) {
              setAsking(false);
            }
          }}
        >
          <DialogContent>
            <DialogHeader>
              <DialogTitle>{discardChangesQuestion}</DialogTitle>
            </DialogHeader>
            <DialogFooter>
              <DialogClose render={<Button variant="outline" />}>
                Keep editing
              </DialogClose>
              <Button variant="destructive" onClick={onClose}>
                Discard
              </Button>
            </DialogFooter>
          </DialogContent>
        </Dialog>
      </DialogContent>
    </Dialog>
  );
}

/**
 * The tab area below the summary card (brief 017, step 10): "Check out",
 * "Check in" (brief 017, part 2, step 13), "Renew" (brief 021, step 4),
 * "Fines" (brief 022, part 2, step 2), and "Reservations" (brief 023, part
 * 2). Only the chosen tab's panel is drawn, so that its barcode field takes
 * the focus when staff choose the tab. "Books on loan" follows the tabs
 * (brief 017, step 11).
 */
function PatronActions({
  patronId,
  onLoansChanged,
  onReturnAnswer,
  renewals,
  fines,
  payer,
  terminated,
  children,
}: {
  patronId: string;
  onLoansChanged: () => void;
  /** Receives each answer of the tab "Check in". */
  onReturnAnswer: (view: ReturnView) => void;
  renewals: Renewals;
  fines: ReturnType<typeof usePatronFines>;
  payer: string;
  /** Undefined until the patron's record has arrived. */
  terminated: boolean | undefined;
  children: ReactNode;
}) {
  const baseId = useId();
  const tabs = [
    {
      key: "check-out",
      icon: CheckOutIcon,
      label: "Check out",
      panel: (
        <CheckOutBook
          patronId={patronId}
          patronName={payer}
          fines={fines.fines}
          onLoansChanged={onLoansChanged}
        />
      ),
    },
    {
      key: "check-in",
      icon: CheckInIcon,
      label: "Check in",
      panel: (
        <div className="flex flex-col gap-4">
          <ReturnForm place="patron" onAnswer={onReturnAnswer} />
        </div>
      ),
    },
    {
      key: "renew",
      icon: RenewIcon,
      label: "Renew",
      panel: <RenewBook renewals={renewals} />,
    },
    {
      key: "fines",
      icon: FinesIcon,
      label: finesTabLabel(fines.fines),
      panel: (
        <FinesTab
          patronId={patronId}
          payer={payer}
          terminated={terminated}
          state={fines}
        />
      ),
    },
    {
      key: "reservations",
      icon: ReadyForPickupIcon,
      label: "Reservations",
      panel: <PatronReservations patronId={patronId} />,
    },
  ];
  const [chosen, setChosen] = useState(tabs[0]?.key);
  const tab = tabs.find((each) => each.key === chosen) ?? tabs[0];

  return (
    <div className="flex flex-col gap-4 rounded-xl border border-border p-4">
      {tab !== undefined && (
        <TabBar
          baseId={baseId}
          tabs={tabs}
          chosen={tab.key}
          onChoose={setChosen}
        >
          {tab.panel}
        </TabBar>
      )}
      {children}
    </div>
  );
}
