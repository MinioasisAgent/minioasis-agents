import { useCallback, useEffect } from "react";
import { useBlocker, type BlockerFunction } from "react-router";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";

/**
 * Asks before staff leave a page with work that is not saved (brief 017,
 * part 2, step 8, and brief 019, part 2, step 10). A page renders it only
 * while something is not saved, and it then guards the page:
 *
 * - When staff choose another page of Minioasis, a dialog asks `question`
 *   with "Leave" and "Stay".
 * - When staff close or reload the tab, the browser asks with its own fixed
 *   wording, which a page cannot set.
 *
 * It needs the data router of `App` (`useBlocker`). Once the page stops
 * rendering it, nothing is guarded, so a page that opens another page after
 * a save first stops rendering it and then navigates.
 */
export function LeaveGuard({ question }: { question: string }) {
  // A link to the page that is open already leaves nothing behind.
  const leavesPage = useCallback<BlockerFunction>(
    ({ currentLocation, nextLocation }) =>
      currentLocation.pathname !== nextLocation.pathname,
    [],
  );
  const blocker = useBlocker(leavesPage);

  useEffect(() => {
    const ask = (event: BeforeUnloadEvent) => {
      event.preventDefault();
    };
    window.addEventListener("beforeunload", ask);
    return () => {
      window.removeEventListener("beforeunload", ask);
    };
  }, []);

  return (
    <Dialog
      open={blocker.state === "blocked"}
      onOpenChange={(open) => {
        if (!open) {
          blocker.reset?.();
        }
      }}
    >
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{question}</DialogTitle>
        </DialogHeader>
        <DialogFooter>
          <Button
            variant="outline"
            onClick={() => {
              blocker.reset?.();
            }}
          >
            Stay
          </Button>
          <Button
            variant="destructive"
            onClick={() => {
              blocker.proceed?.();
            }}
          >
            Leave
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
