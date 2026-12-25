import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type {
  CatalogueList,
  CatalogueEntry,
  CatalogueListPage,
  ListValue,
} from "./answers";

/**
 * The logic of the boxes that choose from a list: Publisher, Series, a
 * copy's Source, and Tags (brief 026, part 2, steps 5 and 6, and brief 032,
 * part 2, steps 4, 5, and 7). Which entries match, their order, and whether a
 * name is already in the list are the backend's.
 */

/** The box asks for 50 entries at a time (brief 026, step 5). */
export const boxPageSize = 50;

/** What a box shows in grey while its text field is empty (brief 035, step 6). */
export const boxPlaceholder = "Search or add one";

/** The text of a box whose list has no entries (brief 032, step 4). */
export const noEntriesText: Readonly<Record<CatalogueList, string>> = {
  publishers: "No publishers yet. Type a name to add one.",
  sources: "No sources yet. Type a name to add one.",
  series: "No series yet. Type a name to add one.",
  tags: "No tags yet. Type a name to add one.",
};

/** The text of a box whose search matches no entry. */
export const noMatchText: Readonly<Record<CatalogueList, string>> = {
  publishers: "No publisher matches this search.",
  sources: "No source matches this search.",
  series: "No series matches this search.",
  tags: "No tag matches this search.",
};

/**
 * What the box's list shows:
 * - `waiting`: nothing yet, before the first answer arrives.
 * - `entries`: the matching entries loaded so far, in the backend's order.
 *   `nextPage` is the page that follows them, or `undefined` when every
 *   matching entry is loaded. `nextFailed` is the failure of that page, which
 *   stands below the entries.
 * - `message`: a text in place of the entries, when nothing matches.
 * - `failed`: the failure, with "Try again" unless the backend refused the
 *   search text itself (400), which a second try would not change.
 * `text` is the search that the answer is for.
 */
export type BoxView =
  | { kind: "waiting" }
  | {
      kind: "entries";
      text: string;
      entries: CatalogueEntry[];
      nextPage: number | undefined;
      nextFailed?: FailedSearch | undefined;
    }
  | { kind: "message"; text: string; message: string }
  | FailedSearch;

export interface FailedSearch {
  kind: "failed";
  failure: Failure;
  canRetry: boolean;
}

function failedSearch(failure: Failure): FailedSearch {
  return {
    kind: "failed",
    failure,
    canRetry: !(failure.kind === "problem" && failure.status === 400),
  };
}

/**
 * The page after `page`, or `undefined` when `page` is the last. An empty
 * page is the last whatever the total says, so that loading always ends when
 * the list changes meanwhile.
 */
function pageAfter(
  page: number,
  { total, entries }: CatalogueListPage,
): number | undefined {
  return entries.length > 0 && page * boxPageSize < total
    ? page + 1
    : undefined;
}

/** What the list shows after the answer for the first page. */
export function boxView(
  list: CatalogueList,
  text: string,
  outcome: Outcome<CatalogueListPage>,
): BoxView {
  if (!outcome.ok) {
    return failedSearch(outcome.failure);
  }
  const { entries } = outcome.data;
  if (entries.length === 0) {
    return {
      kind: "message",
      text,
      message: text.trim() === "" ? noEntriesText[list] : noMatchText[list],
    };
  }
  return {
    kind: "entries",
    text,
    entries,
    nextPage: pageAfter(1, outcome.data),
  };
}

/**
 * What the list shows after the answer for `page`, a page after the first.
 * New entries follow the ones shown. An entry that is shown already, because
 * the list changed between two pages, is not added again.
 */
export function withNextPage(
  view: BoxView,
  page: number,
  outcome: Outcome<CatalogueListPage>,
): BoxView {
  if (view.kind !== "entries") {
    return view;
  }
  if (!outcome.ok) {
    return { ...view, nextFailed: failedSearch(outcome.failure) };
  }
  const shown = new Set(view.entries.map((entry) => entry.id));
  return {
    kind: "entries",
    text: view.text,
    entries: [
      ...view.entries,
      ...outcome.data.entries.filter((entry) => !shown.has(entry.id)),
    ],
    nextPage: pageAfter(page, outcome.data),
  };
}

/** One request of the open list: the text, the page counted from 1, and how long it waits first. */
export interface BoxSearch {
  text: string;
  page: number;
  delay: number;
}

/**
 * The request to run when staff are near the end of the list `view`, while
 * `search` is the last request: the next page, or `search` itself when there
 * is nothing to ask. The next page is asked for only once, right after the
 * page before it, so a request that runs or has failed is not repeated, and
 * a list that still shows an older text asks for nothing.
 */
export function searchNearEnd(search: BoxSearch, view: BoxView): BoxSearch {
  return view.kind === "entries" &&
    view.text === search.text &&
    view.nextPage === search.page + 1
    ? { text: search.text, page: view.nextPage, delay: 0 }
    : search;
}

/** The mark of a value that the record holds but the list does not (brief 032, step 7). */
export const notInListMark = "(not in the list)";

/** The label of a value that the record holds but the list does not (brief 032, step 7). */
export function notInListLabel(name: string): string {
  return `${name} ${notInListMark}`;
}

/** How staff see a value of the box: its name, and the mark when it is not an entry of the list. */
export function listValueLabel(value: ListValue): string {
  return value.inList ? value.name : notInListLabel(value.name);
}

/**
 * Whether the closed box shows the mark "(not in the list)" as its own text
 * beside the chosen name, so that a long name cannot push the mark out of
 * sight. It does while the chosen value is not an entry of the list and
 * staff have not typed over it.
 */
export function showsNotInListMark(
  value: ListValue | null,
  typed: boolean,
): boolean {
  return !typed && value !== null && !value.inList;
}

/** A choice of the box: an entry, a value of the record, or the choice that adds the typed text (brief 032, step 4). */
export type BoxChoice =
  { kind: "value"; value: ListValue } | { kind: "add"; name: string };

/** The choice of a value. */
export function valueChoice(value: ListValue): BoxChoice {
  return { kind: "value", value };
}

/** Whether two choices are the same: the same value, or both the choice "Add". */
export function sameChoice(a: BoxChoice, b: BoxChoice): boolean {
  if (a.kind === "add" || b.kind === "add") {
    return a.kind === b.kind;
  }
  return a.value.id === b.value.id;
}

/** The label of a choice in the open list. */
export function choiceLabel(choice: BoxChoice): string {
  return choice.kind === "add"
    ? `Add "${choice.name}"`
    : listValueLabel(choice.value);
}

/**
 * The name that the choice "Add" would add for the typed text `text`, or
 * `undefined` when the list offers no such choice. The list offers it once
 * every entry that matches this very text is loaded and none of them has the
 * typed name, without regard to letter case (brief 032, step 4). The
 * backend still refuses a name that the list holds.
 */
export function nameToAdd(view: BoxView, text: string): string | undefined {
  const name = text.trim();
  if (
    name === "" ||
    (view.kind !== "entries" && view.kind !== "message") ||
    view.text !== text
  ) {
    return undefined;
  }
  const wanted = name.toLowerCase();
  if (
    view.kind === "entries" &&
    (view.nextPage !== undefined ||
      view.entries.some((entry) => entry.name.toLowerCase() === wanted))
  ) {
    return undefined;
  }
  return name;
}

/**
 * The choices of the open list: the record's values that are not in the
 * list first, while staff have not typed a search, so that they can choose
 * them again (brief 014, step 1); then the matching entries; then the choice
 * "Add "{text}"" when `nameToAdd` gives one.
 */
export function boxChoices(
  view: BoxView,
  text: string,
  held: readonly ListValue[],
): BoxChoice[] {
  const entries: ListValue[] =
    view.kind === "entries"
      ? view.entries.map((entry) => ({ ...entry, inList: true }))
      : [];
  const notInList =
    text.trim() === ""
      ? held.filter(
          (value) =>
            !value.inList && !entries.some((entry) => entry.id === value.id),
        )
      : [];
  const choices = [...notInList, ...entries].map(valueChoice);
  const name = nameToAdd(view, text);
  return name === undefined ? choices : [...choices, { kind: "add", name }];
}

/**
 * What the box shows under itself after the answer to "Add" (brief 032,
 * step 4, and part 5):
 * - `added`: the new entry, which the box selects.
 * - `in-list`: the list already holds the name. The backend's detail is
 *   "{name} is already in the list."
 * - `failed`: any other failure, including no usable answer, after which
 *   Koha may hold the entry. Choosing "Add" again either adds it or gives
 *   `in-list`, so staff cannot create a duplicate.
 */
export type AddView =
  | { kind: "added"; value: ListValue }
  | { kind: "in-list"; text: string }
  | { kind: "failed"; text: string };

export function inListText(name: string): string {
  return `${name} is already in the list.`;
}

export function notAddedText(name: string): string {
  return `${name} could not be added. Try again.`;
}

export function addView(
  name: string,
  outcome: Outcome<CatalogueEntry>,
): AddView {
  if (outcome.ok) {
    return { kind: "added", value: { ...outcome.data, inList: true } };
  }
  const { failure } = outcome;
  if (
    failure.kind === "problem" &&
    failure.code === "catalogue_lists.name_in_use"
  ) {
    return { kind: "in-list", text: failure.detail ?? inListText(name) };
  }
  return { kind: "failed", text: notAddedText(name) };
}
