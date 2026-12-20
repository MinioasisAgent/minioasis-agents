import { useRef, useState } from "react";
import { CircleCheckIcon, TriangleAlertIcon } from "lucide-react";
import { FailureAlert } from "@/components/FailureAlert";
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
import { useHolds } from "@/lib/holds";
import type { Loan } from "./answers";
import { markLoanLost } from "./loanApi";
import {
  holdsLostButton,
  lostLoanView,
  lostPress,
  markingLostLine,
  mayHaveStoppedHalfWayText,
  noLostLoanView,
  noPriceLine,
  reloadsAfterLost,
  type LostLoanView,
} from "./lostLoans";

/** A loan whose question shows, with the charge that the question names. */
interface Asking {
  loan: Loan;
  question: string;
  charge: number;
}

export interface LostLoans {
  view: LostLoanView;
  /** True while the request runs. */
  running: boolean;
  asking: Asking | undefined;
  /** The item ids of the rows whose "Lost" is hidden for one minute (step 6). */
  held: ReadonlySet<string>;
  /** A row's "Lost" (steps 2 and 4). */
  press: (loan: Loan) => void;
  /** "Mark lost" in the question (step 3). */
  confirm: () => void;
  /** "Cancel" in the question, which changes nothing. */
  cancel: () => void;
}

/**
 * "Lost" in "Books on loan" (brief 039, part 2, steps 1 to 6). One press of
 * "Mark lost" is one request, and a further "Lost" is ignored while it runs
 * (FE-007). `reloadTable` loads "Books on loan" again; `reloadPatron` loads
 * "Owes" and the patron's status again. After a failure, "Lost" is hidden in
 * that row for one minute, and then everything loads again, as "Pay" does
 * after a failure (brief 022, part 2, step 7).
 */
export function useLostLoans(
  patronId: string,
  reloadTable: () => void,
  reloadPatron: () => void,
): LostLoans {
  const [view, setView] = useState<LostLoanView>(noLostLoanView);
  const [asking, setAsking] = useState<Asking | undefined>();
  const [running, setRunning] = useState(false);
  // Set at once, before React renders, so that one press is one request.
  const runningNow = useRef(false);
  const holds = useHolds<string>();

  function reloadAll() {
    reloadTable();
    reloadPatron();
  }

  async function markLost({ loan, charge }: Asking) {
    if (runningNow.current) {
      return;
    }
    runningNow.current = true;
    setRunning(true);
    setView(noLostLoanView);
    const outcome = await markLoanLost(patronId, loan.itemId);
    runningNow.current = false;
    setRunning(false);
    const next = lostLoanView(loan.barcode, charge, outcome);
    setView(next);
    if (reloadsAfterLost(next) === "all") {
      reloadAll();
    } else {
      reloadTable();
    }
    if (holdsLostButton(next)) {
      holds.hold(loan.itemId, reloadAll);
    }
  }

  return {
    view,
    running,
    asking,
    held: holds.held,
    press: (loan) => {
      if (runningNow.current) {
        return;
      }
      const press = lostPress(loan);
      if (press.kind === "no-price") {
        setView({ kind: "no-price" });
        return;
      }
      setAsking({ loan, question: press.question, charge: press.charge });
    },
    confirm: () => {
      const chosen = asking;
      setAsking(undefined);
      if (chosen !== undefined) {
        void markLost(chosen);
      }
    },
    cancel: () => {
      setAsking(undefined);
    },
  };
}

/** The line of step 3, above the table. */
export function LostLoanAbove({ view }: { view: LostLoanView }) {
  if (view.kind !== "marked") {
    return null;
  }
  return (
    <Alert role="status" variant="success" className="max-w-2xl">
      <CircleCheckIcon aria-hidden="true" />
      <AlertTitle>{view.line}</AlertTitle>
    </Alert>
  );
}

/** What shows under the table: the status line while the request runs, and the messages of steps 4 to 6. */
export function LostLoanBelow({ lost }: { lost: LostLoans }) {
  const { view } = lost;
  return (
    <>
      {lost.running && (
        <p role="status" className="text-muted-foreground">
          {markingLostLine}
        </p>
      )}
      {view.kind === "no-price" && (
        <Alert role="status" variant="warning" className="max-w-2xl">
          <TriangleAlertIcon aria-hidden="true" />
          <AlertTitle>{noPriceLine}</AlertTitle>
        </Alert>
      )}
      {view.kind === "refused" && (
        <div className="max-w-2xl">
          <FailureAlert failure={view.failure} />
        </div>
      )}
      {view.kind === "failed" && (
        <div className="max-w-2xl">
          <FailureAlert failure={view.failure}>
            <AlertDescription>{mayHaveStoppedHalfWayText}</AlertDescription>
          </FailureAlert>
        </div>
      )}
    </>
  );
}

/** The question of step 2, with "Mark lost" and "Cancel". */
export function LostLoanQuestion({ lost }: { lost: LostLoans }) {
  return (
    <Dialog
      open={lost.asking !== undefined}
      onOpenChange={(open) => {
        if (!open) {
          lost.cancel();
        }
      }}
    >
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{lost.asking?.question}</DialogTitle>
        </DialogHeader>
        <DialogFooter>
          <DialogClose render={<Button variant="outline" />}>
            Cancel
          </DialogClose>
          <Button onClick={lost.confirm}>Mark lost</Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
