import { useEffect, useReducer, useRef, useState, type RefObject } from "react";
import {
  nextSearchList,
  typingDelayMs,
  type ListMemory,
  type Search,
  type SearchListState,
  type SearchListView,
} from "./searchList";
import { useWindowPageSize } from "./useWindowPageSize";

/**
 * A list that staff search by typing and read one page at a time (brief 016,
 * part 2, steps 3, 8, and 9, which brief 010 repeats for titles):
 *
 * - The page size fits the window, and a changed size starts again at page 1
 *   (FE-008). `listArea` is the element whose top is the list's top.
 * - The list follows the typing: 300 milliseconds after the last key, the
 *   page asks for page 1 of the new text. A newer request, and leaving the
 *   page, abort the older one, so that its answer is ignored.
 * - `tryAgain` repeats the last request.
 * - Back to the history entry `entry` shows the remembered text, page, and
 *   rows again without a request.
 *
 * `load` and `memory` must be the same on every render.
 */
export function useSearchList<List extends Search>({
  entry,
  memory,
  rowHeight,
  load,
}: {
  entry: string;
  memory: ListMemory<List>;
  rowHeight: number;
  load: (search: Search, signal: AbortSignal) => Promise<SearchListView<List>>;
}): {
  text: string;
  setText: (text: string) => void;
  setPage: (page: number) => void;
  tryAgain: () => void;
  state: SearchListState<List>;
  listArea: RefObject<HTMLDivElement | null>;
} {
  const [initial] = useState(() => memory.recall(entry));
  const [text, setText] = useState(initial?.text ?? "");
  // The search that the list shows or loads: the text, the page, and the page size.
  const [searchText, setSearchText] = useState(initial?.list?.text ?? "");
  const [page, setPage] = useState(initial?.list?.page ?? 1);
  const [pageSize, setPageSize] = useState(initial?.list?.pageSize);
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

  useWindowPageSize(listArea, rowHeight, (size) => {
    if (size !== pageSize) {
      setPageSize(size);
      setPage(1);
    }
  });

  useEffect(() => {
    if (text === searchText) {
      return undefined;
    }
    const timer = setTimeout(() => {
      setSearchText(text);
      setPage(1);
    }, typingDelayMs);
    return () => {
      clearTimeout(timer);
    };
  }, [text, searchText]);

  useEffect(() => {
    if (pageSize === undefined) {
      return undefined;
    }
    const search = { text: searchText, page, pageSize };
    const shown = restored.current;
    restored.current = undefined;
    if (
      shown?.text === search.text &&
      shown.page === search.page &&
      shown.pageSize === search.pageSize
    ) {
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
  }, [searchText, page, pageSize, attempt, load]);

  const list = state.view.kind === "list" ? state.view.list : undefined;

  useEffect(() => {
    memory.remember({ entry, text, list });
  }, [memory, entry, text, list]);

  return {
    text,
    setText,
    setPage,
    tryAgain: () => {
      setAttempt((count) => count + 1);
    },
    state,
    listArea,
  };
}
