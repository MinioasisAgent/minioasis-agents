import { useMemo } from "react";
import { Combobox } from "@base-ui/react/combobox";
import { cn } from "@/lib/utils";
import {
  keepsChosenOnEscape,
  type BoxInputMarks,
} from "@/catalogueLists/CatalogueBox";
import {
  BoxChip,
  BoxItem,
  BoxPopup,
  BoxTrigger,
  boxGroupClassName,
  chipsInputClassName,
} from "./BoxParts";

/** One choice of a `ChoicesBox`: the value sent, and the name that staff see. */
export interface BoxOption {
  id: string;
  name: string;
}

/**
 * A box that opens a fixed list in which staff choose several values or
 * none, as the Languages box (brief 032, part 2, step 3) and the filter
 * "Event" of the history (brief 035, step 7) do. Typing narrows the list.
 * Each chosen value is a small label with a "×" that removes it, in the order
 * chosen, and choosing a chosen value again removes it. `values` are the ids
 * of the chosen values; a value that `choices` does not hold shows its id.
 * `placeholder` shows in grey while the text field is empty.
 */
export function ChoicesBox({
  choices,
  values,
  onChange,
  readOnly = false,
  required = false,
  input,
  placeholder,
  noChoicesText,
  noMatchText,
  className,
}: {
  choices: readonly BoxOption[];
  values: readonly string[];
  onChange: (values: string[]) => void;
  readOnly?: boolean;
  /** Whether screen readers say that a value is required. The form checks it. */
  required?: boolean;
  input: BoxInputMarks;
  placeholder?: string;
  /** What the open list shows when `choices` is empty, if it can be. */
  noChoicesText?: string;
  /** What the open list shows when no choice matches the typed text. */
  noMatchText: string;
  className?: string;
}) {
  // The same array while the values stay, so that the combobox does not
  // take a render for a new choice.
  const selected = useMemo(
    () =>
      values.map(
        (id) => choices.find((choice) => choice.id === id) ?? { id, name: id },
      ),
    [values, choices],
  );

  return (
    <Combobox.Root<BoxOption, true>
      multiple
      items={choices}
      value={selected}
      isItemEqualToValue={(a, b) => a.id === b.id}
      itemToStringLabel={(choice) => choice.name}
      readOnly={readOnly}
      onValueChange={(next, details) => {
        if (!keepsChosenOnEscape(details)) {
          onChange(next.map((choice) => choice.id));
        }
      }}
    >
      <Combobox.InputGroup className={cn(boxGroupClassName, className)}>
        <Combobox.Chips className="flex min-w-0 flex-1 flex-wrap items-center gap-1 py-[3px] pl-1.5">
          {selected.map((choice) => (
            <BoxChip key={choice.id} label={choice.name} />
          ))}
          <Combobox.Input
            {...input}
            aria-required={required || undefined}
            autoComplete="off"
            placeholder={placeholder}
            className={chipsInputClassName}
          />
        </Combobox.Chips>
        <BoxTrigger />
      </Combobox.InputGroup>
      <BoxPopup>
        <Combobox.Empty className="px-2 py-1.5 text-muted-foreground empty:hidden">
          {choices.length === 0 ? (noChoicesText ?? noMatchText) : noMatchText}
        </Combobox.Empty>
        <Combobox.List>
          {(choice: BoxOption, index: number) => (
            <BoxItem key={choice.id} value={choice} index={index}>
              {choice.name}
            </BoxItem>
          )}
        </Combobox.List>
      </BoxPopup>
    </Combobox.Root>
  );
}
