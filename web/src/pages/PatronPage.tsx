import { useEffect, useState, type ReactNode } from "react";
import { CircleCheckIcon, TriangleAlertIcon } from "lucide-react";
import { Link, useLocation, useNavigate, useParams } from "react-router";
import { FailureAlert } from "@/components/FailureAlert";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button, buttonVariants } from "@/components/ui/button";
import { PatronLoans } from "@/loans/PatronLoans";
import {
  enrolmentFeeLine,
  paymentNotConfirmedWarning,
} from "@/patrons/display";
import { readChangesSaved } from "@/patrons/editPatron";
import { loadPatron, loadPatronLists } from "@/patrons/patronApi";
import {
  portraitNotSavedTitle,
  readPatronAdded,
  uploadAgainText,
  withPortraitSaved,
  type PatronAdded,
} from "@/patrons/patronAdded";
import {
  loadingPatronPage,
  patronPageState,
  type PatronPageState,
} from "@/patrons/patronPage";
import { PatronPortrait } from "@/portraits/PatronPortrait";

/**
 * The patron's page, `/patrons/{id}` (brief 003, part 2, steps 4 and 8), with
 * the sections "Check out" and "Books on loan" below the patron's details
 * (brief 007, part 2), the button "Edit" (brief 009, part 2, step 1), and the
 * portrait at the top left (brief 018, part 2, steps 5 to 7).
 *
 * The page uses the whole width (brief 015, part 2, step 2). The success
 * panels and the patron's details keep the narrow column `max-w-2xl`.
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

  return (
    <div className="flex flex-col gap-6">
      <h1 className="text-page-title">Patron</h1>
      {added !== undefined && <PatronAddedPanel added={added} />}
      {added?.portraitNotSaved === true && (
        <Alert role="status" variant="warning" className="max-w-2xl">
          <TriangleAlertIcon aria-hidden="true" />
          <AlertTitle>{portraitNotSavedTitle}</AlertTitle>
          <AlertDescription>{uploadAgainText}</AlertDescription>
        </Alert>
      )}
      {readChangesSaved(state) && (
        <Alert role="status" variant="success" className="max-w-2xl">
          <CircleCheckIcon aria-hidden="true" />
          <AlertTitle>Changes saved</AlertTitle>
        </Alert>
      )}
      {/* A new key for each patron, so that nothing of another patron stays. */}
      <PatronRecordView key={id} id={id} onPortraitSaved={portraitSaved} />
    </div>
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

function PatronRecordView({
  id,
  onPortraitSaved,
}: {
  id: string;
  onPortraitSaved: () => void;
}) {
  const [attempt, setAttempt] = useState(0);
  const [state, setState] = useState<PatronPageState>(loadingPatronPage);

  useEffect(() => {
    const controller = new AbortController();
    void Promise.all([
      loadPatron(id, controller.signal),
      loadPatronLists(controller.signal),
    ]).then(([patron, [patronTypes, groups]]) => {
      if (!controller.signal.aborted) {
        setState(patronPageState(patron, patronTypes, groups));
      }
    });
    return () => {
      controller.abort();
    };
  }, [id, attempt]);

  function tryAgain() {
    setState(loadingPatronPage);
    setAttempt((count) => count + 1);
  }

  let content: ReactNode;
  if (state.kind === "not-found") {
    content = <FailureAlert failure={state.failure} />;
  } else if (state.kind === "failed") {
    content = (
      <div className="flex flex-col items-start gap-4">
        <FailureAlert failure={state.failure} />
        <Button variant="outline" onClick={tryAgain}>
          Try again
        </Button>
      </div>
    );
  } else {
    // While the record loads, the labels show with no value.
    content = (
      <>
        <dl
          aria-busy={state.kind === "loading" || undefined}
          className="grid grid-cols-[max-content_minmax(0,1fr)] gap-x-8 gap-y-2"
        >
          {state.rows.map((row) => (
            <div key={row.label} className="contents">
              <dt className="text-label text-muted-foreground">{row.label}</dt>
              <dd className="break-words whitespace-pre-wrap">
                {row.lines.map((line, index) => (
                  <span key={index} className="block">
                    {line}
                  </span>
                ))}
              </dd>
            </div>
          ))}
        </dl>
        <Link
          to={`/patrons/${encodeURIComponent(id)}/edit`}
          className={buttonVariants({
            variant: "outline",
            className: "self-start",
          })}
        >
          Edit
        </Link>
      </>
    );
  }

  // Without a patron there is nothing to check out to and no portrait to
  // show, so the portrait and the two sections of brief 007 show only while
  // the record loads, after it loaded, and after a failure that "Try again"
  // may resolve.
  if (state.kind === "not-found") {
    return <div className="flex max-w-2xl flex-col gap-6">{content}</div>;
  }
  return (
    <>
      <div className="flex flex-wrap items-start gap-8">
        <PatronPortrait patronId={id} onSaved={onPortraitSaved} />
        <div className="flex max-w-2xl min-w-80 flex-1 flex-col gap-6">
          {content}
        </div>
      </div>
      <PatronLoans patronId={id} />
    </>
  );
}
