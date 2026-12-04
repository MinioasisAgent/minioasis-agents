import type { ReactNode } from "react";
import { CircleAlertIcon } from "lucide-react";
import { failureText, type Failure } from "@/api/failure";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";

/** A failed API call, shown as brief 003, part 2, step 9, says. `children` follow the failure. */
export function FailureAlert({
  failure,
  children,
}: {
  failure: Failure;
  children?: ReactNode;
}) {
  const { title, detail, traceId } = failureText(failure);

  return (
    <Alert variant="destructive">
      <CircleAlertIcon aria-hidden="true" />
      <AlertTitle>{title}</AlertTitle>
      {detail !== undefined && <AlertDescription>{detail}</AlertDescription>}
      {traceId !== undefined && (
        <AlertDescription>
          Trace identifier: <span className="font-mono">{traceId}</span>
        </AlertDescription>
      )}
      {children}
    </Alert>
  );
}
