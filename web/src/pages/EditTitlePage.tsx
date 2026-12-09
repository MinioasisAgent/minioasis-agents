import { useEffect, useState } from "react";
import { useParams } from "react-router";
import { FailureAlert } from "@/components/FailureAlert";
import { Alert, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import {
  editTitlePageState,
  loadingEditTitlePage,
  type EditTitlePageState,
} from "@/titles/editTitle";
import { EditTitleForm } from "@/titles/EditTitleForm";
import { loadTitle, loadTitleLists } from "@/titles/titleApi";
import { noMaterialTypesMessage } from "@/titles/titleForm";

/** The edit title page, `/titles/{id}/edit` (brief 014, part 2, steps 1 to 3). */
export function EditTitlePage() {
  const { id = "" } = useParams();

  return (
    <div className="flex max-w-5xl flex-col gap-6">
      <h1 className="text-page-title">Edit title</h1>
      {/* A new key for each title, so that nothing of another title stays. */}
      <EditTitleLoader key={id} id={id} />
    </div>
  );
}

function EditTitleLoader({ id }: { id: string }) {
  const [attempt, setAttempt] = useState(0);
  const [state, setState] = useState<EditTitlePageState>(loadingEditTitlePage);

  useEffect(() => {
    const controller = new AbortController();
    void Promise.all([
      loadTitle(id, controller.signal),
      loadTitleLists(controller.signal),
    ]).then(([title, [materialTypes, languages]]) => {
      if (!controller.signal.aborted) {
        setState(editTitlePageState(title, materialTypes, languages));
      }
    });
    return () => {
      controller.abort();
    };
  }, [id, attempt]);

  function tryAgain() {
    setState(loadingEditTitlePage);
    setAttempt((count) => count + 1);
  }

  return <EditTitleContent state={state} onTryAgain={tryAgain} />;
}

/**
 * What the page shows for the state of its three loads (step 1). The form
 * shows only once the title and both lists have arrived, so that staff
 * cannot save an empty form.
 */
export function EditTitleContent({
  state,
  onTryAgain,
}: {
  state: EditTitlePageState;
  onTryAgain: () => void;
}) {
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
          <AlertTitle>{noMaterialTypesMessage}</AlertTitle>
        </Alert>
      );
    case "ready":
      return <EditTitleForm title={state.title} choices={state.choices} />;
  }
}
