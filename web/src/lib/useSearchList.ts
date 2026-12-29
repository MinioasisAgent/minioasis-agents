import {
  useEffect,
  useReducer,
  useRef,
  useState,
  type ActionDispatch,
  type RefObject,
} from "react";
import {
  nextSearchList,
  sameSearch,
  type ListMemory,
  type Search,
  type SearchListState,
  type SearchListView,
} from "./searchList";
import {
  emptySearchQuery,
  typedSearchQuery,
  type SearchQuery,
  type SearchQueryEvent,
} from "./searchQuery";
import { useSearchQuery } from "./useSearchQuery";
import { useWindowPageSize } from "./useWindowPageSize";

/**
 * A list that staff search with a simple field or an advanced search, and
 * read one page at a time (brief 016, part 2, steps 3, 8, and 9, which brief
 * 010 repeats for titles, and brief 025, part 2, steps 4 to 8):
 *
 * - With `rowHeight`, the page size fits the window, and a changed size starts
 *   again at page 1 (FE-008). `listArea` is the element whose top is the
 *   list's top, which moves when the form opens or closes. A list of cards
 *   gives `fixedPageSize` instead, and its page size never changes.
 * - The list follows the typing in the simple field: 300 milliseconds after
 *   the last key, the page asks for page 1 of the new text. It does not
 *   follow the typing in the form, only "Search", Enter, and "Clear". A newer
 *   request, and leaving the page, abort the older one, so that its answer
 *   is ignored.
 * - `tryAgain` repeats the last request.
 * - Back to the history entry `entry` shows the remembered field or form,
 *   page, and rows again without a request.
 * - A list opened with the navigation state `navigationState` that hands it
 *   a text (`ListMemory.handOver`) starts with that text in the field and
 *   its list, as if staff had typed it (brief 043, part 2, step 2).
 *
 * `load` and `memory` must be the same on every render.
 */
export function useSearchList<List extends Search>({
  entry,
  navigationState,
  memory,
  rowHeight,
  fixedPageSize,
  load,
}: {
  entry: string;
  /** The history entry's navigation state, for a list that another page can open with a text. */
  navigationState?: unknown;
  memory: ListMemory<List>;
  load: (search: Search, signal: AbortSignal) => Promise<SearchListView<List>>;
} & (
  | { rowHeight: number; fixedPageSize?: undefined }
  | { rowHeight?: undefined; fixedPageSize: number }
)): {
  query: SearchQuery;
  change: ActionDispatch<[event: SearchQueryEvent]>;
  /** The simple field's text, for a list without an advanced search. */
  text: string;
  setText: (text: string) => void;
  setPage: (page: number) => void;
  tryAgain: () => void;
  state: SearchListState<List>;
  listArea: RefObject<HTMLDivElement | null>;
} {
  const [initial] = useState(() => memory.recall(entry));
  const [handedText] = useState(() => memory.handedOver(navigationState));
  const [query, change] = useSearchQuery(
    initial?.query ??
      (handedText === undefined
        ? emptySearchQuery
        : typedSearchQuery(handedText)),
  );
  const [pageSize, setPageSize] = useState(
    fixedPageSize ?? initial?.list?.pageSize,
  );
  // Each "Try again" has its own number, which repeats the last request.
  const [attempt, setAttempt] = useState(0);
  const [state, dispatch] = useReducer(
    nextSearchList<List>,
    initial?.list,
    (list): SearchListState<List> => ({
      view: list === undefined ? { kind: "waiting" } : { kind: "list", list },
      loading: false,
    }),
  );
  // The remembered list is shown again without a request, once.
  const restored = useRef(initial?.list);
  const listArea = useRef<HTMLDivElement>(null);

  // The form is taller than the simple field, so the page size is measured
  // again when it opens or closes.
  useWindowPageSize(
    listArea,
    rowHeight,
    (size) => {
      if (size !== pageSize) {
        setPageSize(size);
        change({ kind: "page", page: 1 });
      }
    },
    query.advancedOpen,
  );

  const { applied } = query;

  useEffect(() => {
    if (pageSize === undefined) {
      return undefined;
    }
    const search: Search = {
      text: applied.text,
      form: applied.form,
      page: applied.page,
      pageSize,
    };
    const shown = restored.current;
    restored.current = undefined;
    if (shown !== undefined && sameSearch(shown, search)) {
      return undefined;
    }
    const controller = new AbortController();
    dispatch({ kind: "load-started" });
    void load(search, controller.signal).then((view) => {
      if (!controller.signal.aborted) {
        dispatch({ kind: "load-ended", view });
      }
    });
    return () => {
      controller.abort();
    };
  }, [applied, pageSize, attempt, load]);

  const list = state.view.kind === "list" ? state.view.list : undefined;

  useEffect(() => {
    memory.remember({ entry, query, list });
  }, [memory, entry, query, list]);

  return {
    query,
    change,
    text: query.text,
    setText: (text) => {
      change({ kind: "typed", text });
    },
    setPage: (page) => {
      change({ kind: "page", page });
    },
    tryAgain: () => {
      setAttempt((count) => count + 1);
    },
    state,
    listArea,
  };
}
