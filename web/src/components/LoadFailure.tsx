import type { Failure } from "@/api/failure";
import { FailureAlert } from "@/components/FailureAlert";
import { Button } from "@/components/ui/button";

/** A load that failed, shown in place of what it would have shown, with "Try again", which loads again. */
export function LoadFailure({
  failure,
  onTryAgain,
}: {
  failure: Failure;
  onTryAgain: () => void;
}) {
  return (
    <div className="flex flex-col items-start gap-4">
      <FailureAlert failure={failure} />
      <Button type="button" variant="outline" onClick={onTryAgain}>
        Try again
      </Button>
    </div>
  );
}
