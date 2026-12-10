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
} from "@/patrons/addPatronForm";
import type { PatronGroup, PatronType } from "@/patrons/answers";
import { addPatron, loadPatronLists } from "@/patrons/patronApi";
import { patronAddedState } from "@/patrons/patronAdded";
import { PatronForm, type PatronFormKind } from "@/patrons/PatronForm";
import { portraitPhoto } from "@/photos/preparePhoto";
import { usePhotoChoice } from "@/photos/usePhotoChoice";
import { addPatronWithPortrait } from "@/portraits/addPatronWithPortrait";
import { putPortrait } from "@/portraits/portraitApi";
import { PortraitField } from "@/portraits/PortraitField";

/** The add patron form of brief 003, part 2, and brief 005, part 2. */
export const addPatronKind: PatronFormKind = {
  edits: false,
  name: "Add patron",
  submitLabel: "Add patron",
  sendingLine: "Adding the patron…",
  // Brief 003, part 2, step 7, as brief 006, part 2, step 9, changed it.
  afterServerFailure:
    "The patron may have been added. Before you choose Add patron again, search for the IC in Find patron. If the patron is listed, the add worked: do not add again, and tell the maintainer to check the enrolment fee. If not, choose Add patron again.",
  showsEnrolmentFee: true,
  patronTypeSetsExpiry: true,
};

/** The add patron page, `/patrons/new` (brief 003, part 2, steps 1 to 7, and brief 005, part 2). */
export function AddPatronPage() {
  const [attempt, setAttempt] = useState(0);
  const [lists, setLists] = useState<FormListsState | undefined>(undefined);

  useEffect(() => {
    const controller = new AbortController();
    void loadPatronLists(controller.signal).then(([patronTypes, groups]) => {
      if (!controller.signal.aborted) {
        setLists(formListsState(patronTypes, groups));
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
    <div className="flex flex-col gap-4">
      <h1 className="text-page-title">Add patron</h1>
      <AddPatronContent lists={lists} onTryAgain={tryAgain} />
    </div>
  );
}

/**
 * What the page shows for the state of its two lists. The form keeps its place
 * in the tree while the lists load, fail, and load again, so that what staff
 * typed meanwhile stays.
 */
export function AddPatronContent({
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
  // only their placeholder and count as empty, so Add patron stays disabled
  // (FE-007); what staff type meanwhile stays.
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
      <AddPatronForm
        patronTypes={ready?.patronTypes ?? []}
        groups={ready?.groups ?? []}
      />
    </>
  );
}

function AddPatronForm({
  patronTypes,
  groups,
}: {
  patronTypes: PatronType[];
  groups: PatronGroup[];
}) {
  const navigate = useNavigate();
  // The optional portrait (brief 018, part 2, steps 1 to 4).
  const portrait = usePhotoChoice(portraitPhoto);

  return (
    <PatronForm
      kind={addPatronKind}
      initialValues={() => emptyForm(localDate(new Date()))}
      patronTypes={patronTypes}
      groups={groups}
      beside={(sending) => (
        <PortraitField
          choice={portrait.choice}
          sending={sending}
          onFile={(file) => {
            if (!sending) {
              portrait.choose(file);
            }
          }}
          onRemove={portrait.clear}
        />
      )}
      save={(patron) =>
        addPatronWithPortrait(
          { addPatron, putPortrait: (id, photo) => putPortrait(id, photo) },
          patron,
          portrait.toSend(),
        )
      }
      onSaved={({ patron, portraitNotSaved }) => {
        void navigate(`/patrons/${encodeURIComponent(patron.id)}`, {
          state: patronAddedState(patron, portraitNotSaved),
        });
      }}
    />
  );
}
