import { ChoicesBox } from "@/components/ChoicesBox";
import type { BoxInputMarks } from "@/catalogueLists/CatalogueBox";
import type { Choice } from "./editTitle";

export const noLanguagesText = "No languages are set up. Tell the maintainer.";
export const noLanguageMatchText = "No language matches this search.";

/**
 * The Languages box (brief 032, part 2, step 3): a box that opens the list of
 * languages, as Material type does, in which staff choose one or more
 * languages. Typing narrows the list. Each chosen language is a small label
 * with a "×" that removes it, in the order chosen, and choosing a chosen
 * language again removes it. `values` are the codes of the chosen languages;
 * `choices` holds them all, with the title's own languages that are not in
 * the list of listLanguages (brief 014, step 1; brief 050, part 2, step 2).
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
  return (
    <ChoicesBox
      choices={choices}
      values={values}
      onChange={onChange}
      readOnly={readOnly}
      input={input}
      required
      noChoicesText={noLanguagesText}
      noMatchText={noLanguageMatchText}
    />
  );
}
