import { cn } from "@/lib/utils";
import type { PatronState } from "./answers";

const tones: Record<PatronState, { text: string; dot: string }> = {
  active: { text: "text-success", dot: "bg-success" },
  suspended: { text: "text-suspended", dot: "bg-suspended-mark" },
  terminated: { text: "text-destructive", dot: "bg-destructive" },
};

/**
 * A dot and the status in green for an active patron, yellow for a
 * suspended one, and red for a terminated one (brief 030, part 2, steps 5
 * and 6). `text` is what the page or the list says.
 */
export function StatusMark({
  state,
  text,
}: {
  state: PatronState;
  text: string;
}) {
  const tone = tones[state];
  return (
    <span
      className={cn("inline-flex items-center gap-1.5 font-medium", tone.text)}
    >
      <span
        aria-hidden="true"
        className={cn("size-2 shrink-0 rounded-full", tone.dot)}
      />
      {text}
    </span>
  );
}
