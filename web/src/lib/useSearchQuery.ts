import { useEffect, useReducer, type ActionDispatch } from "react";
import { typingDelayMs } from "./searchList";
import {
  nextSearchQuery,
  type SearchQuery,
  type SearchQueryEvent,
} from "./searchQuery";

/**
 * What staff search for in a list with a simple field and an advanced search
 * (brief 025, part 2, steps 4 to 6). The simple field is applied 300
 * milliseconds after the last key (brief 016, part 2, step 3); the form is
 * applied only by "Search", Enter, and "Clear". With `emptyAtOnce`, an empty
 * field is applied at once, as "Find a title" needs (brief 023, step 2).
 */
export function useSearchQuery(
  initial: SearchQuery,
  { emptyAtOnce = false }: { emptyAtOnce?: boolean } = {},
): [SearchQuery, ActionDispatch<[event: SearchQueryEvent]>] {
  const [query, dispatch] = useReducer(nextSearchQuery, initial);
  const { advancedOpen, text } = query;
  const appliedText = query.applied.text;

  useEffect(() => {
    if (advancedOpen || text === appliedText) {
      return undefined;
    }
    if (emptyAtOnce && text.trim() === "") {
      dispatch({ kind: "text-applied" });
      return undefined;
    }
    const timer = setTimeout(() => {
      dispatch({ kind: "text-applied" });
    }, typingDelayMs);
    return () => {
      clearTimeout(timer);
    };
  }, [advancedOpen, text, appliedText, emptyAtOnce]);

  return [query, dispatch];
}
