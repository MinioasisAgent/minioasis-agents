import { useEffect, useState } from "react";
import { useNavigate, useParams } from "react-router";
import { FailureAlert } from "@/components/FailureAlert";
import { Alert, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { dash, formatCardNumber } from "@/patrons/display";
import {
  changesSavedState,
  editPageState,
  formValuesOfRecord,
  loadingEditPage,
  type EditPageState,
} from "@/patrons/editPatron";
import { loadPatron, loadPatronLists, updatePatron } from "@/patrons/patronApi";
import { PatronForm, type PatronFormKind } from "@/patrons/PatronForm";

/** The edit patron form of brief 009, part 2, step 2. */
export const editPatronKind: PatronFormKind = {
  edits: true,
  name: "Edit patron",
  submitLabel: "Save changes",
  sendingLine: "Saving…",
  // Brief 009, part 2, step 8.
  afterServerFailure:
    "The changes may not have been saved. Choose Save changes again: saving the same values twice is safe.",
  showsEnrolmentFee: false,
  patronTypeSetsExpiry: false,
};

/** The edit patron page, `/patrons/{id}/edit` (brief 009, part 2). */
export function EditPatronPage() {
  const { id = "" } = useParams();

  return (
    <div className="flex flex-col gap-4">
      <h1 className="text-page-title">Edit patron</h1>
      {/* A new key for each patron, so that nothing of another patron stays. */}
      <EditPatronLoader key={id} id={id} />
    </div>
  );
}

function EditPatronLoader({ id }: { id: string }) {
  const [attempt, setAttempt] = useState(0);
  const [state, setState] = useState<EditPageState>(loadingEditPage);

  useEffect(() => {
    const controller = new AbortController();
    void Promise.all([
      loadPatron(id, controller.signal),
      loadPatronLists(controller.signal),
    ]).then(([patron, [patronTypes, groups]]) => {
      if (!controller.signal.aborted) {
        setState(editPageState(patron, patronTypes, groups));
      }
    });
    return () => {
      controller.abort();
    };
  }, [id, attempt]);

  function tryAgain() {
    setState(loadingEditPage);
    setAttempt((count) => count + 1);
  }

  return <EditPatronContent id={id} state={state} onTryAgain={tryAgain} />;
}

/**
 * What the page shows for the state of its three loads (step 3). The form
 * shows only once the record and both lists have arrived, so that staff
 * cannot save an empty form.
 */
export function EditPatronContent({
  id,
  state,
  onTryAgain,
}: {
  id: string;
  state: EditPageState;
  onTryAgain: () => void;
}) {
  const navigate = useNavigate();
  const patronPage = `/patrons/${encodeURIComponent(id)}`;

  switch (state.kind) {
    case "loading":
      return (
        <p role="status" className="text-muted-foreground">
          Loading…
        </p>
      );
    case "not-found":
      return <FailureAlert failure={state.failure} />;
    case "failed":
      return (
        <div className="flex flex-col items-start gap-4">
          <FailureAlert failure={state.failure} />
          <Button variant="outline" onClick={onTryAgain}>
            Try again
          </Button>
        </div>
      );
    case "empty":
      return (
        <Alert>
          <AlertTitle>{state.message}</AlertTitle>
        </Alert>
      );
    case "ready": {
      const { record, patronTypes, groups } = state;
      return (
        <>
          <dl className="flex gap-3">
            <dt className="text-label text-muted-foreground">Card number</dt>
            <dd>
              {record.cardNumber === null || record.cardNumber === ""
                ? dash
                : formatCardNumber(record.cardNumber)}
            </dd>
          </dl>
          <PatronForm
            kind={editPatronKind}
            initialValues={() =>
              formValuesOfRecord(record, patronTypes, groups)
            }
            patronTypes={patronTypes}
            groups={groups}
            cancelTo={patronPage}
            save={(request) => updatePatron(id, request)}
            onSaved={() => {
              void navigate(patronPage, { state: changesSavedState });
            }}
          />
        </>
      );
    }
  }
}
