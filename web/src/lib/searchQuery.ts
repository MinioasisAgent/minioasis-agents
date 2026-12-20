/**
 * What staff search for in a list that has a simple field and an advanced
 * search (brief 025, part 2, steps 4 to 6): the patrons list, the titles
 * list, and "Find a title". This is presentation only: which records match,
 * and in which order, are the backend's.
 */

/**
 * The boxes of an advanced search, by the name of the field in the API's
 * request. A box that staff have not filled is missing or empty.
 */
export type AdvancedForm = Readonly<Partial<Record<string, string>>>;

/** The search that the list shows or loads. `form` is set for an advanced search. */
export interface AppliedSearch {
  text: string;
  form: AdvancedForm | undefined;
  /** The page, counted from 1. */
  page: number;
}

/**
 * What staff have typed or chosen, and the search that the list shows:
 * - `text`: the simple field, which may be newer than the applied text.
 * - `advancedOpen`: whether the form replaces the simple field (step 4).
 * - `form`: the boxes of the form, which may differ from the applied ones,
 *   because the list does not follow the typing in the form (step 5).
 */
export interface SearchQuery {
  text: string;
  advancedOpen: boolean;
  form: AdvancedForm;
  applied: AppliedSearch;
}

export const emptySearchQuery: SearchQuery = {
  text: "",
  advancedOpen: false,
  form: {},
  applied: { text: "", form: undefined, page: 1 },
};

/**
 * The simple field holding `text`, with the list of that text, as if staff
 * had typed it and the typing delay were over (brief 043, part 2, step 2).
 */
export function typedSearchQuery(text: string): SearchQuery {
  return {
    ...emptySearchQuery,
    text,
    applied: { text, form: undefined, page: 1 },
  };
}

export type SearchQueryEvent =
  /** Staff change the simple field. */
  | { kind: "typed"; text: string }
  /** The typing delay is over: the list asks for page 1 of the field's text. */
  | { kind: "text-applied" }
  | { kind: "page"; page: number }
  /** "Advanced search" (step 4). The list stays as it is until "Search". */
  | { kind: "advanced-opened" }
  /** "Simple search": the empty field, and the list that an empty field shows (step 4). */
  | { kind: "simple-opened" }
  | { kind: "box-changed"; box: string; value: string }
  /** "Search", or Enter in a box: page 1 of the form's boxes (step 5). */
  | { kind: "submitted" }
  /** "Clear": every box empty, and the list that no filled box shows (step 5). */
  | { kind: "cleared" }
  /** Empties the simple field, or the form when it is open, as "Clear" does. */
  | { kind: "emptied" };

export function nextSearchQuery(
  query: SearchQuery,
  event: SearchQueryEvent,
): SearchQuery {
  switch (event.kind) {
    case "typed":
      return { ...query, text: event.text };
    case "text-applied":
      return {
        ...query,
        applied: { text: query.text, form: undefined, page: 1 },
      };
    case "page":
      return event.page === query.applied.page
        ? query
        : { ...query, applied: { ...query.applied, page: event.page } };
    case "advanced-opened":
      return { ...query, advancedOpen: true };
    case "simple-opened":
      return emptySearchQuery;
    case "box-changed":
      return { ...query, form: { ...query.form, [event.box]: event.value } };
    case "submitted":
      return {
        ...query,
        applied: { text: "", form: query.form, page: 1 },
      };
    case "emptied":
      return query.advancedOpen
        ? nextSearchQuery(query, { kind: "cleared" })
        : { ...query, text: "" };
    case "cleared":
      return {
        ...query,
        form: {},
        applied: { text: "", form: {}, page: 1 },
      };
  }
}

/**
 * The filled boxes of the form, each without the white space around it. A
 * box that is empty after trimming is not filled (brief 025, part 3).
 */
export function filledBoxes(form: AdvancedForm): Record<string, string> {
  const filled: Record<string, string> = {};
  for (const [box, value] of Object.entries(form)) {
    const trimmed = value?.trim() ?? "";
    if (trimmed !== "") {
      filled[box] = trimmed;
    }
  }
  return filled;
}

/** Whether a search names something to match: a text, or a filled box. */
export function searchesForSomething(search: {
  text: string;
  form?: AdvancedForm | undefined;
}): boolean {
  return (
    search.text.trim() !== "" ||
    (search.form !== undefined &&
      Object.keys(filledBoxes(search.form)).length > 0)
  );
}

/** Whether two forms, or two simple searches, are the same. */
export function sameForm(
  a: AdvancedForm | undefined,
  b: AdvancedForm | undefined,
): boolean {
  if (a === undefined || b === undefined) {
    return a === b;
  }
  const keys = new Set([...Object.keys(a), ...Object.keys(b)]);
  return [...keys].every((key) => (a[key] ?? "") === (b[key] ?? ""));
}
