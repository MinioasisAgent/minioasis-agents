import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";

/**
 * Data that a part of a screen loads from the backend, such as a list, and
 * loads again after a change or a "Try again". While a load runs, `data` is
 * what the last load brought, so that a table keeps its rows and does not
 * flicker; it is undefined before the first answer, and after a failure.
 * A failure is shown with "Try again".
 */
export type Loaded<T> =
  | { state: "loading"; data: T | undefined }
  | { state: "loaded"; data: T }
  | { state: "failed"; failure: Failure };

export type LoadEvent<T> =
  { kind: "load-started" } | { kind: "load-ended"; outcome: Outcome<T> };

/** The state before the first answer: the part shows its layout and no data. */
export const notLoaded: Loaded<never> = { state: "loading", data: undefined };

export function nextLoaded<T>(
  state: Loaded<T>,
  event: LoadEvent<T>,
): Loaded<T> {
  if (event.kind === "load-started") {
    return { state: "loading", data: shownData(state) };
  }
  return event.outcome.ok
    ? { state: "loaded", data: event.outcome.data }
    : { state: "failed", failure: event.outcome.failure };
}

/** The data that the part shows: the last data loaded, also while a new load runs; none after a failure. */
export function shownData<T>(state: Loaded<T>): T | undefined {
  return state.state === "failed" ? undefined : state.data;
}

/** Whether a failure is the backend's refusal of the request, a 400, which a list with a search or filters shows under its fields. */
export function isRefusal(
  failure: Failure,
): failure is Failure & { kind: "problem" } {
  return failure.kind === "problem" && failure.status === 400;
}

/**
 * Runs one load and tells `dispatch` when it starts and when its answer
 * arrives. The function it returns aborts the load; the answer of an aborted
 * load is ignored, so that only the answer of the latest load is shown and
 * nothing changes after the page is left.
 */
export function runLoad<T>(
  load: (signal: AbortSignal) => Promise<Outcome<T>>,
  dispatch: (event: LoadEvent<T>) => void,
): () => void {
  const controller = new AbortController();
  dispatch({ kind: "load-started" });
  void load(controller.signal).then((outcome) => {
    if (!controller.signal.aborted) {
      dispatch({ kind: "load-ended", outcome });
    }
  });
  return () => {
    controller.abort();
  };
}
