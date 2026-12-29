import { useEffect, useState } from "react";
import { searchTitles } from "./titleApi";
import { titleSearchRequest } from "./titleSearch";
import {
  nextTitles,
  shownTitles,
  titlesPlaceMemory,
  withNextTitles,
  type GrownTitles,
  type TitlesPage,
} from "./titlesList";

/**
 * The titles list on the history entry `entry`, which starts with `first`,
 * the first titles of its search, and grows by the next 50 with each
 * `loadMore` (brief 010, part 2, step 5). One load runs at a time. New first
 * titles, and leaving the page, abort the load that runs, so that its answer
 * is ignored. After a failure, `loadMore` repeats the load that failed.
 */
export function useMoreTitles(
  entry: string,
  first: TitlesPage | undefined,
): {
  list: TitlesPage | undefined;
  grown: GrownTitles | undefined;
  loadingMore: boolean;
  loadMore: () => void;
} {
  const [grown, setGrown] = useState(
    () => titlesPlaceMemory.recall(entry)?.grown,
  );
  const list = shownTitles(first, grown);

  // The list whose next titles were asked for. Every answer makes a new list,
  // which ends the load, also after a failure.
  const [asked, setAsked] = useState<TitlesPage>();
  const loadingMore = asked !== undefined && asked === list;

  useEffect(() => {
    if (!loadingMore || first === undefined) {
      return undefined;
    }
    const controller = new AbortController();
    void searchTitles(
      titleSearchRequest(nextTitles(list)),
      controller.signal,
    ).then((outcome) => {
      if (!controller.signal.aborted) {
        setGrown({ first, list: withNextTitles(list, outcome) });
      }
    });
    return () => {
      controller.abort();
    };
  }, [first, list, loadingMore]);

  return {
    list,
    grown,
    loadingMore,
    loadMore: () => {
      setAsked(list);
    },
  };
}
