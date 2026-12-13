import type { ReactNode } from "react";
import { Combobox } from "@base-ui/react/combobox";
import { CheckIcon, ChevronDownIcon } from "lucide-react";

/**
 * The parts that the boxes on Base UI's combobox share: the boxes that
 * choose from a catalogue list (brief 026, part 2, step 5, and brief 032,
 * part 2, steps 4 and 5) and the Languages box (brief 032, part 2, step 3).
 */

/**
 * The border of a box, which holds the field, the labels of the chosen
 * values, the mark, and the button side by side. It shows the state of the
 * field inside it: red when it is invalid, tinted when it is changed (FE-007).
 */
export const boxGroupClassName =
  "flex min-h-9 w-full items-center rounded-md border border-input bg-background text-body shadow-xs transition-colors has-aria-invalid:border-destructive has-data-changed:bg-changed has-[input:focus-visible]:outline-2 has-[input:focus-visible]:outline-offset-2 has-[input:focus-visible]:outline-ring";

/** The text field of a box that holds labels: it takes the rest of the line, and wraps below the labels. */
export const chipsInputClassName =
  "h-7 min-w-16 flex-1 bg-transparent px-1.5 text-foreground outline-none placeholder:text-muted-foreground";

/** The button that opens the list. The field opens it too, so the button stays out of the order of the Tab key. */
export function BoxTrigger() {
  return (
    <Combobox.Trigger
      aria-label="Open the list"
      tabIndex={-1}
      className="flex w-9 shrink-0 items-center justify-center self-stretch text-muted-foreground"
    >
      <ChevronDownIcon aria-hidden="true" className="size-4" />
    </Combobox.Trigger>
  );
}

/** A chosen value of a box that chooses several, as a small label with a "×" that removes it (brief 032, step 3). */
export function BoxChip({ label }: { label: string }) {
  return (
    <Combobox.Chip
      aria-label={label}
      className="inline-flex max-w-full items-center gap-0.5 rounded-sm bg-muted py-0.5 pr-0.5 pl-2 text-small outline-none focus-visible:outline-2 focus-visible:outline-ring"
    >
      <span className="min-w-0 break-words">{label}</span>
      <Combobox.ChipRemove
        aria-label={`Remove ${label}`}
        className="flex size-5 shrink-0 items-center justify-center rounded-sm text-muted-foreground hover:bg-background hover:text-foreground"
      >
        <span aria-hidden="true">×</span>
      </Combobox.ChipRemove>
    </Combobox.Chip>
  );
}

/** The open list of a box, below the box and as wide as it. */
export function BoxPopup({ children }: { children: ReactNode }) {
  return (
    <Combobox.Portal>
      <Combobox.Positioner sideOffset={4} align="start" className="z-50">
        <Combobox.Popup className="w-[var(--anchor-width)] min-w-60 max-w-[var(--available-width)] rounded-md border border-border bg-background text-body text-foreground shadow-md outline-none">
          <div className="max-h-[min(var(--available-height),20rem)] overflow-y-auto overscroll-contain py-1">
            {children}
          </div>
        </Combobox.Popup>
      </Combobox.Positioner>
    </Combobox.Portal>
  );
}

/** One choice of the open list, with a tick when it is chosen. */
export function BoxItem({
  value,
  index,
  children,
}: {
  value: unknown;
  index: number;
  children: ReactNode;
}) {
  return (
    <Combobox.Item
      index={index}
      value={value}
      className="grid cursor-default grid-cols-[1rem_1fr] items-center gap-2 px-2 py-1.5 outline-none select-none data-highlighted:bg-muted"
    >
      <Combobox.ItemIndicator className="col-start-1">
        <CheckIcon aria-hidden="true" className="size-4" />
      </Combobox.ItemIndicator>
      <span className="col-start-2 break-words">{children}</span>
    </Combobox.Item>
  );
}
