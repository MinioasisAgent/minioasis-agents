import { useEffect, useState, type ReactNode } from "react";
import { CircleCheckIcon, TriangleAlertIcon } from "lucide-react";
import { Link, useLocation, useParams } from "react-router";
import { FailureAlert } from "@/components/FailureAlert";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button, buttonVariants } from "@/components/ui/button";
import { MemberLoans } from "@/loans/MemberLoans";
import {
  enrolmentFeeLine,
  paymentNotConfirmedWarning,
} from "@/members/display";
import { readChangesSaved } from "@/members/editMember";
import { loadMember, loadMemberLists } from "@/members/memberApi";
import { readMemberAdded, type MemberAdded } from "@/members/memberAdded";
import {
  loadingMemberPage,
  memberPageState,
  type MemberPageState,
} from "@/members/memberPage";

/**
 * The member's page, `/members/{id}` (brief 003, part 2, steps 4 and 8), with
 * the sections "Lend a book" and "Books on loan" below the member's details
 * (brief 007, part 2), and the button "Edit" (brief 009, part 2, step 1).
 *
 * The page is as wide as the other list pages, so that every column of
 * "Books on loan" fits (brief 012 added the column "Cover"). The panels, the
 * member's details, and "Lend a book" keep the narrow column `max-w-2xl`.
 */
export function MemberPage() {
  const { id = "" } = useParams();
  const state: unknown = useLocation().state;
  const added = readMemberAdded(state);

  return (
    <div className="flex max-w-7xl flex-col gap-6">
      <h1 className="text-page-title">Member</h1>
      {added !== undefined && <MemberAddedPanel added={added} />}
      {readChangesSaved(state) && (
        <Alert role="status" variant="success" className="max-w-2xl">
          <CircleCheckIcon aria-hidden="true" />
          <AlertTitle>Changes saved</AlertTitle>
        </Alert>
      )}
      {/* A new key for each member, so that nothing of another member stays. */}
      <MemberRecordView key={id} id={id} />
    </div>
  );
}

/** The panel "Member added", which shows only when the page was reached from a successful add. */
function MemberAddedPanel({ added }: { added: MemberAdded }) {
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
      <AlertTitle>Member added</AlertTitle>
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

function MemberRecordView({ id }: { id: string }) {
  const [attempt, setAttempt] = useState(0);
  const [state, setState] = useState<MemberPageState>(loadingMemberPage);

  useEffect(() => {
    const controller = new AbortController();
    void Promise.all([
      loadMember(id, controller.signal),
      loadMemberLists(controller.signal),
    ]).then(([member, [memberTypes, groups]]) => {
      if (!controller.signal.aborted) {
        setState(memberPageState(member, memberTypes, groups));
      }
    });
    return () => {
      controller.abort();
    };
  }, [id, attempt]);

  function tryAgain() {
    setState(loadingMemberPage);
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
          to={`/members/${encodeURIComponent(id)}/edit`}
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

  // Without a member there is nothing to lend to, so the two sections of
  // brief 007 show only while the record loads, after it loaded, and after a
  // failure that "Try again" may resolve.
  return (
    <>
      <div className="flex max-w-2xl flex-col gap-6">{content}</div>
      {state.kind !== "not-found" && <MemberLoans memberId={id} />}
    </>
  );
}
