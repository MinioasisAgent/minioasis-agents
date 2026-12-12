import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type {
  CatalogueEntry,
  CatalogueList,
  CatalogueListPage,
} from "./answers";

/**
 * The logic of the Publisher box and the Source box (brief 026, part 2,
 * steps 5 and 6). Which entries match and their order are the backend's.
 */

/** The box shows at most 50 entries (step 5). */
export const boxPageSize = 50;

export const typeMoreText = "Type more to narrow the list.";

/** The text of a box whose list has no entries (step 5). */
export const noEntriesText: Readonly<Record<CatalogueList, string>> = {
  publishers: "No publishers yet. Add them in Catalogue lists.",
  sources: "No sources yet. Add them in Catalogue lists.",
};

/** The text of a box whose search matches no entry. */
export const noMatchText: Readonly<Record<CatalogueList, string>> = {
  publishers: "No publisher matches this search.",
  sources: "No source matches this search.",
};

/**
 * What the box's list shows:
 * - `waiting`: nothing yet, before the first answer arrives.
 * - `names`: the names of the matching entries, and whether more match.
 * - `message`: a text in place of the names, when nothing matches.
 * - `failed`: the failure, with "Try again" unless the backend refused the
 *   search text itself (400), which a second try would not change.
 */
export type BoxView =
  | { kind: "waiting" }
  | { kind: "names"; names: string[]; more: boolean }
  | { kind: "message"; text: string }
  | { kind: "failed"; failure: Failure; canRetry: boolean };

export function boxView(
  list: CatalogueList,
  text: string,
  outcome: Outcome<CatalogueListPage>,
): BoxView {
  if (!outcome.ok) {
    const { failure } = outcome;
    return {
      kind: "failed",
      failure,
      canRetry: !(failure.kind === "problem" && failure.status === 400),
    };
  }
  const { total, entries } = outcome.data;
  if (entries.length === 0) {
    return {
      kind: "message",
      text: text.trim() === "" ? noEntriesText[list] : noMatchText[list],
    };
  }
  return {
    kind: "names",
    names: entries.map((entry) => entry.name),
    more: total > entries.length,
  };
}

/** The mark of a value that the record holds but the list does not (step 6). */
export const notInListMark = "(not in the list)";

/** The label of a value that the record holds but the list does not (step 6). */
export function notInListLabel(name: string): string {
  return `${name} ${notInListMark}`;
}

/**
 * Whether the closed box shows the mark "(not in the list)" as its own text
 * beside the chosen name, so that a long name cannot push the mark out of
 * sight (step 6). It does while the chosen value is the marked value and
 * staff have not typed over it.
 */
export function showsNotInListMark(
  value: string,
  marked: string | undefined,
  typed: boolean,
): boolean {
  return !typed && marked !== undefined && value === marked;
}

/** The text of the search that tells whether the record's value is in the list: the value, cut to 100 characters (step 6). */
export function heldSearchText(held: string): string {
  return held.slice(0, 100);
}

/** Whether an entry has the name `held`, without regard to letter case (step 6). */
export function listHasName(
  entries: readonly CatalogueEntry[],
  held: string,
): boolean {
  const wanted = held.toLowerCase();
  return entries.some((entry) => entry.name.toLowerCase() === wanted);
}

/**
 * The record's value that the box marks "(not in the list)", or `undefined`.
 * A failed search marks nothing: the value stays selected under its own name,
 * and saving keeps it, because the backend accepts the value that the record
 * holds (part 3, rule 5).
 */
export function markedHeldValue(
  held: string,
  outcome: Outcome<CatalogueListPage>,
): string | undefined {
  if (!outcome.ok || listHasName(outcome.data.entries, held)) {
    return undefined;
  }
  return held;
}

/**
 * The choices of the box: the names of the matching entries, and the marked
 * value of the record first, while staff have not typed a search, so that
 * they can choose it again as on a list (brief 014, step 1).
 */
export function boxChoices(
  names: readonly string[],
  marked: string | undefined,
  text: string,
): string[] {
  if (marked === undefined || text.trim() !== "" || names.includes(marked)) {
    return [...names];
  }
  return [marked, ...names];
}
