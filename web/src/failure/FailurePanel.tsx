import type { ReactNode, Ref } from "react";
import type { Failure } from "./failure";

interface FailurePanelProps {
  failure: Failure;
  /** Text that follows the failure, such as what staff do next. */
  children?: ReactNode;
  /** Lets a form move the keyboard focus to the panel. */
  ref?: Ref<HTMLDivElement>;
}

/** Shows a failure as brief 003, part 2, step 9, describes it. */
export function FailurePanel({ failure, children, ref }: FailurePanelProps) {
  return (
    <div
      ref={ref}
      role="alert"
      tabIndex={-1}
      className="flex flex-col gap-1 rounded-xl border border-destructive bg-card p-4 shadow-xs"
    >
      <p className="text-label text-foreground">{failure.title}</p>
      {failure.kind !== "server" && failure.detail !== undefined && (
        <p className="text-body text-muted-foreground">{failure.detail}</p>
      )}
      {failure.kind === "server" && failure.traceId !== undefined && (
        <p className="text-body text-muted-foreground">
          Trace identifier:{" "}
          <span className="font-mono text-mono">{failure.traceId}</span>
        </p>
      )}
      {children !== undefined && (
        <div className="text-body text-foreground">{children}</div>
      )}
    </div>
  );
}
