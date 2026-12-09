import { useEffect, useState } from "react";
import { useNavigate, useParams } from "react-router";
import { FailureAlert } from "@/components/FailureAlert";
import { Alert, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { dash, formatCardNumber } from "@/members/display";
import {
  changesSavedState,
  editPageState,
  formValuesOfRecord,
  loadingEditPage,
  type EditPageState,
} from "@/members/editMember";
import { loadMember, loadMemberLists, updateMember } from "@/members/memberApi";
import { MemberForm, type MemberFormKind } from "@/members/MemberForm";

/** The edit member form of brief 009, part 2, step 2. */
export const editMemberKind: MemberFormKind = {
  name: "Edit member",
  submitLabel: "Save changes",
  sendingLine: "Saving…",
  // Brief 009, part 2, step 8.
  afterServerFailure:
    "The changes may not have been saved. Choose Save changes again: saving the same values twice is safe.",
  showsEnrolmentFee: false,
  memberTypeSetsExpiry: false,
};

/** The edit member page, `/members/{id}/edit` (brief 009, part 2). */
export function EditMemberPage() {
  const { id = "" } = useParams();

  return (
    <div className="flex max-w-7xl flex-col gap-4">
      <h1 className="text-page-title">Edit member</h1>
      {/* A new key for each member, so that nothing of another member stays. */}
      <EditMemberLoader key={id} id={id} />
    </div>
  );
}

function EditMemberLoader({ id }: { id: string }) {
  const [attempt, setAttempt] = useState(0);
  const [state, setState] = useState<EditPageState>(loadingEditPage);

  useEffect(() => {
    const controller = new AbortController();
    void Promise.all([
      loadMember(id, controller.signal),
      loadMemberLists(controller.signal),
    ]).then(([member, [memberTypes, groups]]) => {
      if (!controller.signal.aborted) {
        setState(editPageState(member, memberTypes, groups));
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

  return <EditMemberContent id={id} state={state} onTryAgain={tryAgain} />;
}

/**
 * What the page shows for the state of its three loads (step 3). The form
 * shows only once the record and both lists have arrived, so that staff
 * cannot save an empty form.
 */
export function EditMemberContent({
  id,
  state,
  onTryAgain,
}: {
  id: string;
  state: EditPageState;
  onTryAgain: () => void;
}) {
  const navigate = useNavigate();
  const memberPage = `/members/${encodeURIComponent(id)}`;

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
      const { record, memberTypes, groups } = state;
      return (
        <>
          <dl className="flex gap-3">
            <dt className="text-label text-muted-foreground">Card Number</dt>
            <dd>
              {record.cardNumber === null || record.cardNumber === ""
                ? dash
                : formatCardNumber(record.cardNumber)}
            </dd>
          </dl>
          <MemberForm
            kind={editMemberKind}
            initialValues={() =>
              formValuesOfRecord(record, memberTypes, groups)
            }
            memberTypes={memberTypes}
            groups={groups}
            cancelTo={memberPage}
            save={(request) => updateMember(id, request)}
            onSaved={() => {
              void navigate(memberPage, { state: changesSavedState });
            }}
          />
        </>
      );
    }
  }
}
