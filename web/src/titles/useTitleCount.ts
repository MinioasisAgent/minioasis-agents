import { useEffect, useState } from "react";
import { countTitles } from "./titleApi";
import {
  countToRun,
  runCount,
  shownTotal,
  titleCountMemory,
  type CountedSearch,
} from "./titleCount";
import type { TitlesPage } from "./titlesList";

/**
 * The total of the titles list on the history entry `entry`, for the page
 * `list` that it shows (brief 010, part 2, step 6; see `titleCount.ts`). A
 * newer search, and leaving the page, abort the count that runs. `recount`
 * forgets the count, so that the next answer of the list counts again; "Try
 * again" uses it.
 */
export function useTitleCount(
  entry: string,
  list: TitlesPage | undefined,
): { total: number | undefined; recount: () => void } {
  const [counted, setCounted] = useState<CountedSearch | undefined>(() =>
    titleCountMemory.recall(entry),
  );
  const run = countToRun(list, counted);

  // The request follows from the search, so the search alone decides when a
  // count starts: another page of the same search keeps the count that runs.
  const search = run?.search;
  useEffect(
    () =>
      run === undefined ? undefined : runCount(run, countTitles, setCounted),
    [search],
  );

  useEffect(() => {
    titleCountMemory.remember(entry, counted);
  }, [entry, counted]);

  return {
    total: list === undefined ? undefined : shownTotal(list, counted),
    recount: () => {
      setCounted(undefined);
    },
  };
}
