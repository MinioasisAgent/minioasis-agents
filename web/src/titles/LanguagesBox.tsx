import { useMemo } from "react";
import { Combobox } from "@base-ui/react/combobox";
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
} from "@/components/BoxParts";
import type { Choice } from "./editTitle";

export const noLanguagesText = "No languages are set up in Koha.";
export const noLanguageMatchText = "No language matches this search.";

/**
 * The Languages box (brief 032, part 2, step 3): a box that opens the list of
 * languages, as Material type does, in which staff choose several languages
 * or none. Typing narrows the list. Each chosen language is a small label
 * with a "×" that removes it, in the order chosen, and choosing a chosen
 * language again removes it. `values` are the codes of the chosen languages;
 * `choices` holds them all, with the title's own languages that are not in
 * Koha's list (brief 014, step 1).
 */
export function LanguagesBox({
  choices,
  values,
  onChange,
  readOnly,
  input,
}: {
  choices: readonly Choice[];
  values: readonly string[];
  onChange: (values: string[]) => void;
  readOnly: boolean;
  input: BoxInputMarks;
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
    <Combobox.Root<Choice, true>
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
      <Combobox.InputGroup className={boxGroupClassName}>
        <Combobox.Chips className="flex min-w-0 flex-1 flex-wrap items-center gap-1 py-[3px] pl-1.5">
          {selected.map((choice) => (
            <BoxChip key={choice.id} label={choice.name} />
          ))}
          <Combobox.Input
            {...input}
            autoComplete="off"
            className={chipsInputClassName}
          />
        </Combobox.Chips>
        <BoxTrigger />
      </Combobox.InputGroup>
      <BoxPopup>
        <Combobox.Empty className="px-2 py-1.5 text-muted-foreground empty:hidden">
          {choices.length === 0 ? noLanguagesText : noLanguageMatchText}
        </Combobox.Empty>
        <Combobox.List>
          {(choice: Choice, index: number) => (
            <BoxItem key={choice.id} value={choice} index={index}>
              {choice.name}
            </BoxItem>
          )}
        </Combobox.List>
      </BoxPopup>
    </Combobox.Root>
  );
}
