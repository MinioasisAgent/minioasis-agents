import { useEffect, useId, useRef, useState, type ReactNode } from "react";
import { TriangleAlertIcon, CircleCheckIcon } from "lucide-react";
import { useLocation, useNavigate, useParams } from "react-router";
import type { Failure } from "@/api/failure";
import { FailureAlert } from "@/components/FailureAlert";
import { LeaveGuard } from "@/components/LeaveGuard";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { loansCount } from "@/loans/loans";
import { BooksOnLoan, CheckOutBook, usePatronLoans } from "@/loans/PatronLoans";
import {
  emptyForm,
  formOrder,
  newPatronRequest,
  patronFormProblems,
  valuesAfterChange,
  type FocusAfterFailedAdd,
  type PatronField,
  type PatronFormValues,
} from "@/patrons/addPatronForm";
import {
  enrolmentFeeLine,
  paymentNotConfirmedWarning,
} from "@/patrons/display";
import {
  editPageState,
  formValuesOfRecord,
  loadingEditPage,
  type EditPageState,
} from "@/patrons/editPatron";
import { PatronDetailsFields } from "@/patrons/PatronDetails";
import { loadPatron, loadPatronLists, updatePatron } from "@/patrons/patronApi";
import {
  portraitNotSavedTitle,
  readPatronAdded,
  uploadAgainText,
  withPortraitSaved,
  type PatronAdded,
} from "@/patrons/patronAdded";
import {
  canDiscard,
  canSave,
  cardLine,
  leaveWithUnsavedChangesQuestion,
  membershipLine,
  patronTitle,
  saveAnswerView,
  saveLine,
  type SaveState,
} from "@/patrons/patronPage";
import { StatusMark } from "@/patrons/StatusMark";
import { changedFields, shownProblems } from "@/lib/saveButton";
import { PatronPortrait } from "@/portraits/PatronPortrait";

/**
 * The patron's page, `/patrons/{id}` (brief 017): the portrait, the patron's
 * name and status, the details edited in place, and the tab "Check out" with
 * "Books on loan". It also shows the panels of a successful add (brief 003,
 * part 2, step 4, and brief 018, part 2, step 5).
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
      panels={panels}
      onPortraitSaved={portraitSaved}
    />
  );
}

/** The panel "Patron added", which shows only when the page was reached from a successful add. */
function PatronAddedPanel({ added }: { added: PatronAdded }) {
  const notConfirmed = added.enrolmentFeePayment === "not_confirmed";

  return (
    <Alert
      role="status"
      variant={notConfirmed ? "warning" : "success"}
      className="max-w-2xl"
    >
      {notConfirmed ? (
        <TriangleAlertIcon aria-hidden="true" />
      ) : (
        <CircleCheckIcon aria-hidden="true" />
      )}
      <AlertTitle>Patron added</AlertTitle>
      <AlertDescription>
        {enrolmentFeeLine(added.enrolmentFee, added.enrolmentFeePayment)}
      </AlertDescription>
      {notConfirmed && (
        <AlertDescription className="text-warning">
          {paymentNotConfirmedWarning}
        </AlertDescription>
      )}
    </Alert>
  );
}

/** Before the record arrives, the fields are empty (step 9). */
const noValues: PatronFormValues = emptyForm("");

function PatronView({
  id,
  panels,
  onPortraitSaved,
}: {
  id: string;
  panels: ReactNode;
  onPortraitSaved: () => void;
}) {
  // The record and both lists (step 9). "Try again" loads them again.
  const [attempt, setAttempt] = useState(0);
  const [record, setRecord] = useState<EditPageState>(loadingEditPage);
  // The values of the record, and what the fields hold now.
  const [saved, setSaved] = useState<PatronFormValues>(noValues);
  const [values, setValues] = useState<PatronFormValues>(noValues);
  // The fields that staff have changed, which show their messages (FE-007).
  const [changedByStaff, setChangedByStaff] = useState<
    ReadonlySet<PatronField>
  >(() => new Set());
  // The answer of the last save that failed, with the line that follows it
  // after a server failure, and the field it names (step 7).
  const [failure, setFailure] = useState<
    { failure: Failure; afterFailure: string | undefined } | undefined
  >();
  const [fieldMessage, setFieldMessage] = useState<
    { field: PatronField; message: string } | undefined
  >();
  // True from the press of "Save changes" until the patron has been read again.
  const [saving, setSaving] = useState(false);
  // True after a save, until staff change a field (step 6).
  const [justSaved, setJustSaved] = useState(false);
  // A new object for each failed save, so that the same target can be focused again.
  const [focusRequest, setFocusRequest] = useState<
    FocusAfterFailedAdd | undefined
  >();
  const loans = usePatronLoans(id);

  const controls = useRef<Partial<Record<PatronField, HTMLElement | null>>>({});
  // Set at once, before React renders, so that one press is one request (step 5).
  const savingNow = useRef(false);
  const failurePanel = useRef<HTMLDivElement>(null);
  // Aborted when staff leave the page, so that a save that ends later changes nothing.
  const page = useRef<AbortController | undefined>(undefined);
  const lineId = useId();

  useEffect(() => {
    const controller = new AbortController();
    page.current = controller;
    return () => {
      controller.abort();
    };
  }, []);

  /** Whether staff have left the page since a save started. */
  function left() {
    return page.current?.signal.aborted !== false;
  }

  /** Shows what the page read. A record fills the fields and becomes what they are compared with. */
  function show(next: EditPageState) {
    setRecord(next);
    if (next.kind === "ready") {
      const recordValues = formValuesOfRecord(
        next.record,
        next.patronTypes,
        next.groups,
      );
      setSaved(recordValues);
      setValues(recordValues);
      setChangedByStaff(new Set());
      setFieldMessage(undefined);
    }
  }

  useEffect(() => {
    const controller = new AbortController();
    void Promise.all([
      loadPatron(id, controller.signal),
      loadPatronLists(controller.signal),
    ]).then(([patron, [patronTypes, groups]]) => {
      if (!controller.signal.aborted) {
        show(editPageState(patron, patronTypes, groups));
      }
    });
    return () => {
      controller.abort();
    };
  }, [id, attempt]);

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

  const ready = record.kind === "ready";
  const patronTypes = ready ? record.patronTypes : [];
  const groups = ready ? record.groups : [];
  const problems = patronFormProblems(values);
  const changed = ready
    ? changedFields(formOrder, values, saved)
    : new Set<PatronField>();
  const saveState: SaveState = {
    hasRecord: ready,
    saving,
    saved: justSaved,
    changed: changed.size,
    valid: Object.keys(problems).length === 0,
  };
  const line = saveLine(saveState);
  const saveEnabled = canSave(saveState);

  // Once any field has changed, every invalid field shows its message
  // (step 3). The backend's answer for a field shows below it until staff
  // change that field (step 7).
  const shown = shownProblems(problems, changedByStaff, {
    kind: "edit",
    changed: changed.size > 0,
  });
  const fieldProblems =
    fieldMessage === undefined
      ? shown
      : { [fieldMessage.field]: fieldMessage.message, ...shown };

  function change<Field extends PatronField>(
    field: Field,
    value: PatronFormValues[Field],
  ) {
    // Nothing changes before the record arrives, or while a save runs.
    if (!ready || savingNow.current) {
      return;
    }
    // Choosing a patron type leaves Expiry date as it is; changing Date
    // enrolled sets it, as brief 009 does (step 3).
    const next = valuesAfterChange(values, field, value, patronTypes, {
      sending: false,
      patronTypeSetsExpiry: false,
    });
    setValues(next);
    setJustSaved(false);
    const touched = changedFields(formOrder, next, values);
    if (touched.size > 0) {
      setChangedByStaff((current) => new Set([...current, ...touched]));
    }
    if (fieldMessage !== undefined && touched.has(fieldMessage.field)) {
      setFieldMessage(undefined);
    }
  }

  function discard() {
    if (savingNow.current || !canDiscard(saveState)) {
      return;
    }
    setValues(saved);
    setChangedByStaff(new Set());
    setFailure(undefined);
    setFieldMessage(undefined);
  }

  async function save() {
    if (savingNow.current || !saveEnabled || record.kind !== "ready") {
      return;
    }
    const signal = page.current?.signal;
    if (signal === undefined) {
      return;
    }
    const lists = { patronTypes: record.patronTypes, groups: record.groups };
    savingNow.current = true;
    setSaving(true);
    setJustSaved(false);
    setFailure(undefined);
    setFieldMessage(undefined);

    const answer = saveAnswerView(
      await updatePatron(id, newPatronRequest(values)),
      values,
    );
    if (left()) {
      return;
    }
    if (answer.kind !== "saved") {
      savingNow.current = false;
      setSaving(false);
      setJustSaved(answer.saved);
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
    // (step 6). The lists have not changed.
    const patron = await loadPatron(id, signal);
    if (left()) {
      return;
    }
    savingNow.current = false;
    setSaving(false);
    setJustSaved(answer.saved);
    show(
      editPageState(
        patron,
        { ok: true, data: lists.patronTypes },
        { ok: true, data: lists.groups },
      ),
    );
  }

  function tryAgain() {
    setRecord(loadingEditPage);
    setAttempt((count) => count + 1);
  }

  // A patron that Koha does not have: there is nothing to show, change, or
  // check out to. The load does not hide the service account, so its page
  // shows as any patron's, as before; only a save of it is refused, with 404
  // (brief 009, part 3, rule 4).
  if (record.kind === "not-found") {
    return (
      <div className="flex flex-col gap-6">
        <h1 className="text-page-title">{patronTitle(undefined)}</h1>
        {panels}
        <div className="max-w-2xl">
          <FailureAlert failure={record.failure} />
        </div>
      </div>
    );
  }

  let details: ReactNode;
  if (record.kind === "failed") {
    details = (
      <div className="flex flex-col items-start gap-4">
        <FailureAlert failure={record.failure} />
        <Button variant="outline" onClick={tryAgain}>
          Try again
        </Button>
      </div>
    );
  } else if (record.kind === "empty") {
    details = (
      <Alert>
        <AlertTitle>{record.message}</AlertTitle>
      </Alert>
    );
  } else {
    details = (
      <PatronDetailsFields
        busy={!ready}
        values={values}
        problems={fieldProblems}
        invalidField={fieldMessage?.field}
        changed={changed}
        readOnly={!ready || saving}
        patronTypes={patronTypes}
        groups={groups}
        onChange={change}
        register={(field) => (element) => {
          controls.current[field] = element;
        }}
      />
    );
  }

  const count = loansCount(loans.list);

  return (
    <div className="flex flex-col gap-4">
      {changed.size > 0 && (
        <LeaveGuard question={leaveWithUnsavedChangesQuestion} />
      )}

      <div className="flex flex-wrap items-start gap-6">
        <PatronPortrait patronId={id} onSaved={onPortraitSaved} />
        <div className="flex min-w-80 flex-1 flex-col gap-2">
          <h1 className="text-page-title">
            {patronTitle(ready ? record.record : undefined)}
          </h1>
          {ready && (
            <p className="flex flex-wrap items-center gap-x-4 gap-y-1 text-body text-muted-foreground">
              <span>{cardLine(record.record)}</span>
              <StatusMark expired={record.record.expired} />
              <span>{membershipLine(record.record)}</span>
              {count !== undefined && <span>{count}</span>}
            </p>
          )}
        </div>
        <div className="flex flex-col items-end gap-1.5">
          <div className="flex gap-2">
            <Button
              variant="outline"
              disabled={!canDiscard(saveState)}
              onClick={discard}
            >
              Discard changes
            </Button>
            <Button
              disabled={!saveEnabled}
              aria-describedby={line === undefined ? undefined : lineId}
              onClick={() => void save()}
            >
              Save changes
            </Button>
          </div>
          <p
            id={lineId}
            role="status"
            className="text-small text-muted-foreground"
          >
            {line}
          </p>
        </div>
      </div>

      {panels}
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

      <section
        aria-label="Patron details"
        className="rounded-xl border border-border p-4"
      >
        {details}
      </section>

      <PatronActions patronId={id} onLoansChanged={loans.reload}>
        <BooksOnLoan list={loans.list} onTryAgain={loans.reload} />
      </PatronActions>
    </div>
  );
}

/**
 * The tab area below the details (step 10). It has one tab, "Check out";
 * later briefs add renewal, reporting a loss, and fines. "Books on loan"
 * follows the tab's form (step 11).
 */
function PatronActions({
  patronId,
  onLoansChanged,
  children,
}: {
  patronId: string;
  onLoansChanged: () => void;
  children: ReactNode;
}) {
  const tabId = useId();
  const panelId = useId();

  return (
    <div className="flex flex-col gap-4 rounded-xl border border-border p-4">
      <div role="tablist" className="flex gap-1 border-b border-border">
        <button
          type="button"
          role="tab"
          id={tabId}
          aria-selected="true"
          aria-controls={panelId}
          className="-mb-px border-b-2 border-primary px-3 py-1.5 text-body font-semibold text-primary"
        >
          Check out
        </button>
      </div>
      <div role="tabpanel" id={panelId} aria-labelledby={tabId}>
        <CheckOutBook patronId={patronId} onLoansChanged={onLoansChanged} />
      </div>
      {children}
    </div>
  );
}
