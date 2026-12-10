/**
 * Small parts that every form that adds or changes a record shares (FE-007).
 */

/** The " *" after the label of a required field. Screen readers hear `aria-required` instead. */
export function RequiredMark() {
  return (
    <span aria-hidden="true" className="text-destructive">
      *
    </span>
  );
}

/**
 * The line beside a disabled save button that says why it is disabled. Its
 * `id` is the button's `aria-describedby`.
 */
export function SaveBlockedLine({
  id,
  reason,
}: {
  id: string;
  reason: string | undefined;
}) {
  return reason === undefined ? null : (
    <p id={id} className="text-small text-muted-foreground">
      {reason}
    </p>
  );
}
