import type { ReactNode, Ref } from "react";
import { CircleAlertIcon } from "lucide-react";
import { failureText, type Failure } from "@/api/failure";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";

/** A failed API call, shown as brief 003, part 2, step 9, says. `children` follow the failure. */
export function FailureAlert({
  failure,
  children,
  ref,
  tabIndex,
  message,
}: {
  failure: Failure;
  children?: ReactNode;
  /** The panel's element, for a page that moves the focus or the view to it. */
  ref?: Ref<HTMLDivElement>;
  /** -1 lets a page focus the panel without adding it to the tab order. */
  tabIndex?: number;
  /** What makes the failure a new message, for a page that does not draw the panel anew for each outcome (see `Alert`). */
  message?: unknown;
}) {
  const { title, detail, traceId } = failureText(failure);

  return (
    <Alert
      ref={ref}
      tabIndex={tabIndex}
      variant="destructive"
      message={message}
    >
      <CircleAlertIcon aria-hidden="true" />
      <AlertTitle>{title}</AlertTitle>
      {detail !== undefined && <AlertDescription>{detail}</AlertDescription>}
      {traceId !== undefined && (
        <AlertDescription>
          Trace identifier:{" "}
          <span className="font-mono break-all">{traceId}</span>
        </AlertDescription>
      )}
      {children}
    </Alert>
  );
}
