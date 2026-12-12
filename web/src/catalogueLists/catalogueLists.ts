import { isServerFailureOrNoAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { formatCount } from "@/lib/paging";
import {
  listMemory,
  searchListView,
  type Search,
  type SearchListView,
} from "@/lib/searchList";
import { requiredMessage } from "@/patrons/addPatronForm";
import type {
  CatalogueEntry,
  CatalogueList,
  CatalogueListPage,
} from "./answers";

/**
 * What the page "Catalogue lists", `/catalogue-lists`, shows (brief 026,
 * part 2, steps 1 to 4). This is presentation only: which entries match,
 * their order, the total, and whether a name is already in the list are the
 * backend's.
 */

/** The words of each list that staff see. */
export const listWords: Readonly<
  Record<
    CatalogueList,
    { heading: string; one: string; many: string; newLabel: string }
  >
> = {
  publishers: {
    heading: "Publishers",
    one: "publisher",
    many: "publishers",
    newLabel: "New publisher",
  },
  sources: {
    heading: "Sources",
    one: "source",
    many: "sources",
    newLabel: "New source",
  },
};

/** "Total: 42 publishers" (step 2). */
export function totalText(list: CatalogueList, total: number): string {
  const words = listWords[list];
  return `Total: ${formatCount(total)} ${total === 1 ? words.one : words.many}`;
}

/** One page of a list, as the backend answered the search `search`. */
export interface CatalogueListShown extends Search {
  total: number;
  rows: CatalogueEntry[];
}

/** What a section's table shows after the answer `outcome` to the search `search` (step 2). */
export function catalogueListView(
  search: Search,
  outcome: Outcome<CatalogueListPage>,
): SearchListView<CatalogueListShown> {
  return searchListView(outcome, ({ total, entries }) => ({
    ...search,
    total,
    rows: entries,
  }));
}

/** The last list of each section, so that Back to the page shows it again. */
export const catalogueListMemory: Readonly<
  Record<CatalogueList, ReturnType<typeof listMemory<CatalogueListShown>>>
> = {
  publishers: listMemory<CatalogueListShown>(),
  sources: listMemory<CatalogueListShown>(),
};

/** The detail of `catalogue_lists.invalid_name`, which the form repeats (part 3, rule 2). */
export const nameMessage = "The name must have from 1 to 255 characters.";

/**
 * The problem of a new name (step 3, FE-007): it has 1 to 255 characters
 * after white space around it is removed, as in the backend. A character is
 * one UTF-16 code unit, as the backend counts it.
 */
export function newNameProblem(name: string): string | undefined {
  const trimmed = name.trim();
  if (trimmed === "") {
    return requiredMessage;
  }
  return trimmed.length > 255 ? nameMessage : undefined;
}

/** The text that follows a server failure or no usable answer to "Add" (step 3). */
export const nameMayHaveBeenAddedText =
  "The name may have been added. Look for it in the list.";

/**
 * What a section shows after the answer to "Add" (step 3):
 * - `added`: the field empties and keeps the focus.
 * - `name-refused`: the backend refused the name, because the list already
 *   holds it or it is not valid. The text shows under the field.
 * - `refused`: another refusal, shown as a failure.
 * - `unknown`: a server failure or no usable answer. Koha may hold the entry.
 * After `added` and `unknown`, the table reloads.
 */
export type AddEntryView =
  | { kind: "none" }
  | { kind: "added" }
  | { kind: "name-refused"; text: string }
  | { kind: "refused"; failure: Failure }
  | { kind: "unknown"; failure: Failure };

const nameCodes: ReadonlySet<string> = new Set([
  "catalogue_lists.name_in_use",
  "catalogue_lists.invalid_name",
]);

export function addEntryView(outcome: Outcome<CatalogueEntry>): AddEntryView {
  if (outcome.ok) {
    return { kind: "added" };
  }
  const { failure } = outcome;
  if (isServerFailureOrNoAnswer(failure)) {
    return { kind: "unknown", failure };
  }
  if (
    failure.kind === "problem" &&
    failure.code !== undefined &&
    nameCodes.has(failure.code)
  ) {
    // The backend's detail is "{name} is already in the list." (step 3).
    return { kind: "name-refused", text: failure.detail ?? failure.title };
  }
  return { kind: "refused", failure };
}

export function addReloadsList(view: AddEntryView): boolean {
  return view.kind === "added" || view.kind === "unknown";
}

/** The question before an entry is removed (step 4). */
export function removeEntryQuestion(name: string): string {
  return `Remove ${name} from the list? Titles and copies that already use it keep it.`;
}

/**
 * What a section shows after the answer to "Remove" (step 4, and part 5).
 * After a removal, the table reloads. An entry that is already gone shows
 * the backend's answer, "This entry was already removed.", and the table
 * reloads. After a server failure or no usable answer, Koha may no longer
 * hold the entry, so the table reloads too.
 */
export type RemoveEntryView =
  | { kind: "none" }
  | { kind: "removed" }
  | { kind: "failed"; failure: Failure; reloads: boolean };

export function removeEntryView(outcome: Outcome<undefined>): RemoveEntryView {
  if (outcome.ok) {
    return { kind: "removed" };
  }
  const { failure } = outcome;
  return {
    kind: "failed",
    failure,
    reloads:
      isServerFailureOrNoAnswer(failure) ||
      (failure.kind === "problem" &&
        failure.code === "catalogue_lists.not_found"),
  };
}

export function removeReloadsList(view: RemoveEntryView): boolean {
  switch (view.kind) {
    case "removed":
      return true;
    case "failed":
      return view.reloads;
    case "none":
      return false;
  }
}
