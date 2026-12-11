import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { PatronType } from "@/patrons/answers";

/**
 * What the patron types page shows, and what "Change" does while the list
 * loads (brief 004, part 2, steps 1, 2, 4, 6, 8, and 9, and brief 005, part
 * 2, step 7).
 *
 * The page draws its button and table at once. While a load runs, the table
 * keeps the rows of the last list that was loaded (none on the first load,
 * or after a failure). "Change" pressed on such an old row waits for the load
 * and opens the form with the type's fresh row: a Change form filled from an
 * old row would send the old values of the seven limits again, and undo a
 * change that was just saved.
 */
export type PatronTypesList =
  | { state: "loading"; types: PatronType[] }
  | { state: "loaded"; types: PatronType[] }
  | { state: "failed"; failure: Failure };

export type ListEvent =
  | { kind: "load-started" }
  | { kind: "load-ended"; outcome: Outcome<PatronType[]> };

export const loadingList: PatronTypesList = { state: "loading", types: [] };

export function nextList(
  list: PatronTypesList,
  event: ListEvent,
): PatronTypesList {
  if (event.kind === "load-started") {
    return {
      state: "loading",
      types: list.state === "failed" ? [] : list.types,
    };
  }
  return event.outcome.ok
    ? { state: "loaded", types: event.outcome.data }
    : { state: "failed", failure: event.outcome.failure };
}

/** The rows that the table shows: the last list loaded, also while a new load runs; no table after a failure. */
export function shownRows(list: PatronTypesList): PatronType[] | undefined {
  return list.state === "failed" ? undefined : list.types;
}

/** What a press of "Change" does: open the form with the row, or wait for the load that runs. */
export type ChangePress =
  { kind: "open"; type: PatronType } | { kind: "wait"; id: string };

export function pressChange(
  list: PatronTypesList,
  type: PatronType,
): ChangePress {
  return list.state === "loaded"
    ? { kind: "open", type }
    : { kind: "wait", id: type.id };
}

/**
 * The type whose Change form opens when a load ends: the fresh row of the type
 * whose "Change" staff pressed last while the load ran. None when no press
 * waits, when the load failed (the page shows the failure), or when the type
 * is no longer in the list (its row is gone from the table).
 */
export function typeToChangeAfterLoad(
  waitingId: string | undefined,
  outcome: Outcome<PatronType[]>,
): PatronType | undefined {
  if (waitingId === undefined || !outcome.ok) {
    return undefined;
  }
  return outcome.data.find((type) => type.id === waitingId);
}

/**
 * Whether closing a form loads the list again: after every request that the
 * form sent, whatever its answer. After a success the list shows the change;
 * after a failure the type may have changed in Koha all the same, and the
 * panel tells staff to look at the list.
 */
export function reloadsAfterClose(sentRequest: boolean): boolean {
  return sentRequest;
}
