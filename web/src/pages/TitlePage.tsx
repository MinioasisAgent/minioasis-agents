import { useEffect, useReducer, useRef, useState } from "react";
import { CircleCheckIcon, TriangleAlertIcon } from "lucide-react";
import { Link, useLocation, useNavigate, useParams } from "react-router";
import type { Failure } from "@/api/failure";
import { FailureAlert } from "@/components/FailureAlert";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button, buttonVariants } from "@/components/ui/button";
import {
  Dialog,
  DialogClose,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { TitleCover } from "@/covers/TitleCover";
import { readChangesSaved } from "@/members/editMember";
import { SaveFailure } from "@/members/MemberForm";
import {
  removeTitleQuestion,
  titleMayHaveBeenRemovedText,
  titleRemovedState,
} from "@/titles/editTitle";
import {
  addThemAgainText,
  partlySavedTitle,
  photoNotSavedText,
  readTitleAdded,
  titleAddedTitle,
  type TitleAdded,
} from "@/titles/saveTitle";
import { TitleCopies } from "@/titles/TitleCopies";
import { deleteTitle, loadTitle } from "@/titles/titleApi";
import { loadingTitlePage, nextTitlePage, titleRows } from "@/titles/titlePage";

/**
 * The title's page, `/titles/{id}` (brief 013, part 2, steps 7, 8, 10, and
 * 11): the panel of an add, the title's fields, its cover (brief 012, part 2,
 * steps 1 to 6), and the section "Copies" with the form "Add a copy". Brief
 * 014 adds the panel "Changes saved", "Edit", "Remove title", and the edit
 * and remove of each copy.
 */
export function TitlePage() {
  const { id = "" } = useParams();
  const state: unknown = useLocation().state;
  const added = readTitleAdded(state);

  return (
    <div className="flex max-w-4xl flex-col gap-6">
      <h1 className="text-page-title">Title</h1>
      {added !== undefined && <TitleAddedPanel added={added} />}
      {readChangesSaved(state) && (
        <Alert role="status" variant="success" className="max-w-2xl">
          <CircleCheckIcon aria-hidden="true" />
          <AlertTitle>Changes saved</AlertTitle>
        </Alert>
      )}
      {/* A new key for each title, so that nothing of another title stays. */}
      <TitleView key={id} id={id} />
    </div>
  );
}

/** The panel of step 7 or step 8, which shows only when the page was reached from an add. */
export function TitleAddedPanel({ added }: { added: TitleAdded }) {
  if (added.kind === "all-saved") {
    return (
      <Alert role="status" variant="success" className="max-w-2xl">
        <CircleCheckIcon aria-hidden="true" />
        <AlertTitle>{titleAddedTitle}</AlertTitle>
      </Alert>
    );
  }

  return (
    <Alert role="status" variant="warning" className="max-w-2xl">
      <TriangleAlertIcon aria-hidden="true" />
      <AlertTitle>{partlySavedTitle}</AlertTitle>
      {added.copiesNotSaved.length > 0 && (
        <AlertDescription>
          <ul className="list-disc pl-5">
            {added.copiesNotSaved.map((copy, index) => (
              <li key={index}>
                {copy.barcode}: {copy.reason}
              </li>
            ))}
          </ul>
          <p>{addThemAgainText}</p>
        </AlertDescription>
      )}
      {added.photoNotSaved && (
        <AlertDescription>{photoNotSavedText}</AlertDescription>
      )}
    </Alert>
  );
}

function TitleView({ id }: { id: string }) {
  const [state, dispatch] = useReducer(nextTitlePage, loadingTitlePage);
  // Each load has its own number; a new number loads again.
  const [load, setLoad] = useState(0);

  useEffect(() => {
    // A new load, and leaving the page, abort the load that runs, so that
    // only the answer of the latest load is shown.
    const controller = new AbortController();
    void loadTitle(id, controller.signal).then((outcome) => {
      if (!controller.signal.aborted) {
        dispatch({ kind: "load-ended", outcome });
      }
    });
    return () => {
      controller.abort();
    };
  }, [id, load]);

  function reload() {
    dispatch({ kind: "load-started" });
    setLoad((count) => count + 1);
  }

  if (state.kind === "not-found") {
    return <FailureAlert failure={state.failure} />;
  }
  if (state.kind === "failed") {
    return (
      <div className="flex flex-col items-start gap-4">
        <FailureAlert failure={state.failure} />
        <Button variant="outline" onClick={reload}>
          Try again
        </Button>
      </div>
    );
  }

  // While the title loads, the labels show with no value.
  const title = state.kind === "loaded" ? state.title : undefined;
  return (
    <>
      <div className="flex flex-wrap items-start gap-8">
        <TitleCover titleId={id} />
        <dl
          aria-busy={state.kind === "loading" || undefined}
          className="grid min-w-80 flex-1 grid-cols-[max-content_minmax(0,1fr)] gap-x-8 gap-y-2"
        >
          {titleRows(title).map((row) => (
            <div key={row.label} className="contents">
              <dt className="text-label text-muted-foreground">{row.label}</dt>
              <dd className="break-words">{row.value}</dd>
            </div>
          ))}
        </dl>
      </div>
      <TitleActions id={id} />
      <TitleCopies
        titleId={id}
        copies={title?.copies}
        busy={state.kind === "loading" || state.reloading}
        reloadFailure={
          state.kind === "loaded" ? state.reloadFailure : undefined
        }
        onCopiesChanged={reload}
      />
    </>
  );
}

type RemoveTitleWork =
  | { kind: "none" }
  | { kind: "removing" }
  | { kind: "failed"; failure: Failure };

/**
 * "Edit" and "Remove title" (brief 014, part 2, steps 1 and 6). After a
 * removal, the add title page opens with the panel "Title removed". A refusal,
 * such as a title that still has copies, is shown below the buttons.
 */
function TitleActions({ id }: { id: string }) {
  const navigate = useNavigate();
  const [confirming, setConfirming] = useState(false);
  const [work, setWork] = useState<RemoveTitleWork>({ kind: "none" });
  // Set at once, before React renders, so that one press is one request (FE-007).
  const removing = useRef(false);

  async function remove() {
    if (removing.current) {
      return;
    }
    removing.current = true;
    setWork({ kind: "removing" });
    const outcome = await deleteTitle(id);
    if (outcome.ok) {
      void navigate("/titles/new", { state: titleRemovedState });
      return;
    }
    removing.current = false;
    setWork({ kind: "failed", failure: outcome.failure });
  }

  return (
    <div className="flex flex-col items-start gap-3">
      <div className="flex flex-wrap items-center gap-2">
        <Link
          to={`/titles/${encodeURIComponent(id)}/edit`}
          className={buttonVariants({ variant: "outline" })}
        >
          Edit
        </Link>
        <Button
          variant="outline"
          onClick={() => {
            if (!removing.current) {
              setConfirming(true);
            }
          }}
        >
          Remove title
        </Button>
        {work.kind === "removing" && (
          <p role="status" className="text-muted-foreground">
            Removing the title…
          </p>
        )}
      </div>
      {work.kind === "failed" && <RemoveTitleFailure failure={work.failure} />}

      <Dialog open={confirming} onOpenChange={setConfirming}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>{removeTitleQuestion}</DialogTitle>
          </DialogHeader>
          <DialogFooter>
            <DialogClose render={<Button variant="outline" />}>
              Cancel
            </DialogClose>
            <Button
              variant="destructive"
              onClick={() => {
                setConfirming(false);
                void remove();
              }}
            >
              Remove
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  );
}

/**
 * The failure of a removal of the title (step 6). After a server failure or
 * no usable answer, a line says how to find out whether Koha removed it.
 */
export function RemoveTitleFailure({ failure }: { failure: Failure }) {
  return (
    <SaveFailure
      failure={failure}
      afterServerFailure={titleMayHaveBeenRemovedText}
    />
  );
}
