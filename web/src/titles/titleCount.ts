import type { Outcome } from "@/api/settle";
import type { Search } from "@/lib/searchList";
import type { TitleCount, TitleCountRequest } from "./answers";
import { titleSearchRequest } from "./titleSearch";

/**
 * The total of the titles list (brief 010, part 2, steps 2, 5, and 6, and
 * decision 1). The rows never wait for it: the page asks `countTitles` only
 * after `searchTitles` has answered, and only when the rows do not already
 * tell the total. It counts once for each text or advanced search, so that
 * going to another page of the same search does not count again. The backend
 * does the counting; the page only decides when to ask.
 */

/** The part of a page of the list that the total depends on. */
type ListedPage = Search & { hasMore: boolean; rows: readonly unknown[] };

/** The request that counts the search `search`: its text or advanced search, without the page. */
export function titleCountRequest(search: Search): TitleCountRequest {
  const { text, advanced } = titleSearchRequest(search);
  return advanced === undefined ? { text } : { text, advanced };
}

/**
 * What a count answers: the text or advanced search, as one string, so that
 * two pages of one search have the same. The backend ignores white space
 * around the text and the order of the boxes, so they do not make a new
 * search.
 */
function searchOf(search: Search): string {
  const { text, advanced } = titleCountRequest(search);
  const boxes = Object.entries(advanced ?? {}).sort(([a], [b]) =>
    a < b ? -1 : 1,
  );
  return JSON.stringify([text.trim(), advanced == null ? null : boxes]);
}

/** The answer of `countTitles` for one search; `total` is undefined when the count failed. */
export interface CountedSearch {
  search: string;
  total: number | undefined;
}

/** A count that the page should start. */
export interface CountToRun {
  search: string;
  request: TitleCountRequest;
}

/**
 * Whether page 1 holds the whole list, so that its rows are the total
 * without a count (step 6). The backend says that no title follows a page
 * that holds fewer titles than the page size.
 */
function rowsAreTheTotal(list: ListedPage): boolean {
  return list.page === 1 && !list.hasMore;
}

/**
 * The count to start for the page `list`, or undefined: there is no list, the
 * rows are the total, or `counted` already answers the list's search, also
 * with a failure (step 6).
 */
export function countToRun(
  list: ListedPage | undefined,
  counted: CountedSearch | undefined,
): CountToRun | undefined {
  if (list === undefined || rowsAreTheTotal(list)) {
    return undefined;
  }
  const search = searchOf(list);
  return counted?.search === search
    ? undefined
    : { search, request: titleCountRequest(list) };
}

/**
 * The total to show with the page `list`: the number of rows when they are
 * the whole list, otherwise the count of the list's search once it has
 * answered. Until then, and after a failed count, there is none (step 6). A
 * count of another search, such as an older one, is never shown.
 */
export function shownTotal(
  list: ListedPage,
  counted: CountedSearch | undefined,
): number | undefined {
  if (rowsAreTheTotal(list)) {
    return list.rows.length;
  }
  return counted?.search === searchOf(list) ? counted.total : undefined;
}

/**
 * Runs the count `run` with `count` and gives its answer to `done`. The
 * function it returns aborts the count, whose answer is then ignored, so that
 * the answer for an older search never arrives after a newer one.
 */
export function runCount(
  run: CountToRun,
  count: (
    request: TitleCountRequest,
    signal: AbortSignal,
  ) => Promise<Outcome<TitleCount>>,
  done: (counted: CountedSearch) => void,
): () => void {
  const controller = new AbortController();
  void count(run.request, controller.signal).then((outcome) => {
    if (!controller.signal.aborted) {
      done({
        search: run.search,
        total: outcome.ok ? outcome.data.total : undefined,
      });
    }
  });
  return () => {
    controller.abort();
  };
}

let remembered: { entry: string; counted: CountedSearch | undefined } = {
  entry: "",
  counted: undefined,
};

/**
 * The count of the last list, kept with the list itself (`titlesMemory`), so
 * that Back from a title's page shows the total again without counting again
 * (step 8). It belongs to one history entry.
 */
export const titleCountMemory = {
  remember: (entry: string, counted: CountedSearch | undefined) => {
    remembered = { entry, counted };
  },
  recall: (entry: string): CountedSearch | undefined =>
    remembered.entry === entry ? remembered.counted : undefined,
};
