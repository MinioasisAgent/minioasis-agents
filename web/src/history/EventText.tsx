import {
  CheckInIcon,
  CheckOutIcon,
  RenewIcon,
  type ColourIcon,
} from "@/components/ColourIcons";
import type { HistoryKind } from "./answers";

/** The events that have an icon (brief 015, part 2, step 7). */
const eventIcons: Partial<Record<HistoryKind, ColourIcon>> = {
  checkedOut: CheckOutIcon,
  returned: CheckInIcon,
  renewed: RenewIcon,
};

/**
 * The column "Event" of the page History and of "Today at the desk": the
 * event's icon and its words. An event without an icon leaves the icon's
 * space empty, so that the words of all rows line up.
 */
export function EventText({ kind, text }: { kind: HistoryKind; text: string }) {
  const Icon = eventIcons[kind];
  return (
    <span className="flex items-center gap-2">
      {Icon === undefined ? (
        <span className="size-5 shrink-0" />
      ) : (
        <Icon className="size-5" />
      )}
      <span className="truncate">{text}</span>
    </span>
  );
}
