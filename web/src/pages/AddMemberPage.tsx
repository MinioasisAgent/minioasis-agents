import { useEffect, useState } from "react";
import { useNavigate } from "react-router";
import { FailureAlert } from "@/components/FailureAlert";
import { Alert, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import {
  emptyForm,
  formListsState,
  localDate,
  type FormListsState,
} from "@/members/addMemberForm";
import type { MemberGroup, MemberType } from "@/members/answers";
import { addMember, loadMemberLists } from "@/members/memberApi";
import { memberAddedState } from "@/members/memberAdded";
import { MemberForm, type MemberFormKind } from "@/members/MemberForm";

/** The add member form of brief 003, part 2, and brief 005, part 2. */
export const addMemberKind: MemberFormKind = {
  name: "Add member",
  submitLabel: "Add member",
  sendingLine: "Adding the member…",
  // Brief 003, part 2, step 7, as brief 006, part 2, step 9, changed it.
  afterServerFailure:
    "The member may have been added. Before you choose Add member again, search for the IC in Find member. If the member is listed, the add worked: do not add again, and tell the maintainer to check the enrolment fee. If not, choose Add member again.",
  showsEnrolmentFee: true,
  memberTypeSetsExpiry: true,
};

/** The add member page, `/members/new` (brief 003, part 2, steps 1 to 7, and brief 005, part 2). */
export function AddMemberPage() {
  const [attempt, setAttempt] = useState(0);
  const [lists, setLists] = useState<FormListsState | undefined>(undefined);

  useEffect(() => {
    const controller = new AbortController();
    void loadMemberLists(controller.signal).then(([memberTypes, groups]) => {
      if (!controller.signal.aborted) {
        setLists(formListsState(memberTypes, groups));
      }
    });
    return () => {
      controller.abort();
    };
  }, [attempt]);

  function tryAgain() {
    setLists(undefined);
    setAttempt((count) => count + 1);
  }

  return (
    <div className="flex max-w-7xl flex-col gap-4">
      <h1 className="text-page-title">Add member</h1>
      <AddMemberContent lists={lists} onTryAgain={tryAgain} />
    </div>
  );
}

/**
 * What the page shows for the state of its two lists. The form keeps its place
 * in the tree while the lists load, fail, and load again, so that what staff
 * typed meanwhile stays.
 */
export function AddMemberContent({
  lists,
  onTryAgain,
}: {
  lists: FormListsState | undefined;
  onTryAgain: () => void;
}) {
  if (lists?.kind === "empty") {
    return (
      <Alert>
        <AlertTitle>{lists.message}</AlertTitle>
      </Alert>
    );
  }

  // The form is drawn at once. Until both lists arrive, its two lists hold
  // only their placeholder, and count as empty when staff choose Add member
  // (brief 005, part 2, step 5); what staff type meanwhile stays.
  const ready = lists?.kind === "ready" ? lists : undefined;
  return (
    <>
      {lists?.kind === "failed" && (
        <div className="flex flex-col items-start gap-4">
          <FailureAlert failure={lists.failure} />
          <Button variant="outline" onClick={onTryAgain}>
            Try again
          </Button>
        </div>
      )}
      <AddMemberForm
        memberTypes={ready?.memberTypes ?? []}
        groups={ready?.groups ?? []}
      />
    </>
  );
}

function AddMemberForm({
  memberTypes,
  groups,
}: {
  memberTypes: MemberType[];
  groups: MemberGroup[];
}) {
  const navigate = useNavigate();

  return (
    <MemberForm
      kind={addMemberKind}
      initialValues={() => emptyForm(localDate(new Date()))}
      memberTypes={memberTypes}
      groups={groups}
      save={addMember}
      onSaved={(added) => {
        void navigate(`/members/${encodeURIComponent(added.id)}`, {
          state: memberAddedState(added),
        });
      }}
    />
  );
}
