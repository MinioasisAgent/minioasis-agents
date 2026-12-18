import { useCallback, useEffect, useMemo, useReducer, useState } from "react";
import type { Outcome } from "@/api/settle";
import { nextLoaded, notLoaded, runLoad, type Loaded } from "./load";

/**
 * Loads data for a part of a screen (see `Loaded`). The load runs when the
 * part opens, again each time `load` changes, and again on `reload`, which
 * serves "Try again" and the reload after a change. A newer load, and leaving
 * the page, abort the load that runs. With `load` undefined, nothing loads,
 * such as while the page size is not yet known. `load` must be the same on
 * every render until what it loads changes.
 */
export function useLoad<T>(
  load: ((signal: AbortSignal) => Promise<Outcome<T>>) | undefined,
): { state: Loaded<T>; reload: () => void } {
  const [state, dispatch] = useReducer(nextLoaded<T>, notLoaded);
  // Each reload has its own number; a new number loads again.
  const [attempt, setAttempt] = useState(0);

  useEffect(
    () => (load === undefined ? undefined : runLoad(load, dispatch)),
    [load, attempt],
  );

  const reload = useCallback(() => {
    setAttempt((count) => count + 1);
  }, []);

  return { state, reload };
}

/** One page of a paged list, with the page and the page size that it answers (FE-008). */
export type Paged<T> = T & { page: number; pageSize: number };

/**
 * Loads one page of a list (FE-008): page 1 when the list opens, the page that
 * `setPage` asks for, and the same page again on `reload`. Nothing loads
 * while `pageSize` is undefined. `load` must be the same on every render
 * until what it loads changes.
 */
export function usePagedLoad<T>(
  load: (
    page: number,
    pageSize: number,
    signal: AbortSignal,
  ) => Promise<Outcome<T>>,
  pageSize: number | undefined,
): {
  state: Loaded<Paged<T>>;
  setPage: (page: number) => void;
  reload: () => void;
} {
  const [page, setPage] = useState(1);
  const loadPage = useMemo(
    () =>
      pageSize === undefined
        ? undefined
        : async (signal: AbortSignal): Promise<Outcome<Paged<T>>> => {
            const outcome = await load(page, pageSize, signal);
            return outcome.ok
              ? { ok: true, data: { ...outcome.data, page, pageSize } }
              : outcome;
          },
    [load, page, pageSize],
  );
  const { state, reload } = useLoad(loadPage);
  return { state, setPage, reload };
}
