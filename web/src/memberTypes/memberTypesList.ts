import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { MemberType } from "@/members/answers";

/**
 * What the member types page shows, and when it offers "Add member type" and
 * "Change" (brief 004, part 2, steps 1, 2, 4, 6, 8, and 9).
 *
 * The page draws its button and table at once. While a load runs, the table
 * keeps the rows of the last list that was loaded (none on the first load,
 * or after a failure), and every action is disabled until the answer
 * arrives: the first load, "Try again", and the load after a form that sent a
 * request. So the page never offers an action on rows that a running load is
 * about to replace. A Change form filled from an old row would send the old
 * values of the five limits again, and undo a change that was just saved.
 */
export type MemberTypesList =
  | { state: "loading"; types: MemberType[] }
  | { state: "loaded"; types: MemberType[] }
  | { state: "failed"; failure: Failure };

export type ListEvent =
  | { kind: "load-started" }
  | { kind: "load-ended"; outcome: Outcome<MemberType[]> };

export const loadingList: MemberTypesList = { state: "loading", types: [] };

export function nextList(
  list: MemberTypesList,
  event: ListEvent,
): MemberTypesList {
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
export function shownRows(list: MemberTypesList): MemberType[] | undefined {
  return list.state === "failed" ? undefined : list.types;
}

/** Whether the page offers "Change" on the rows, and "Add member type": only once a load has ended with the list. */
export function offersActions(list: MemberTypesList): boolean {
  return list.state === "loaded";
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
