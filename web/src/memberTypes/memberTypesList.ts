import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { MemberType } from "@/members/answers";

/**
 * What the member types page shows in place of the table, and when it offers
 * "Add member type" and "Change" (brief 004, part 2, steps 1, 2, 4, 6, 8,
 * and 9).
 *
 * Every load of the list replaces the table with the loading state until its
 * answer arrives: the first load, "Try again", and the load after a form that
 * sent a request. So the page never offers an action on rows that a running
 * load is about to replace. A Change form filled from an old row would send
 * the old values of the five limits again, and undo a change that was just
 * saved.
 */
export type MemberTypesList =
  | { state: "loading" }
  | { state: "loaded"; types: MemberType[] }
  | { state: "failed"; failure: Failure };

export type ListEvent =
  | { kind: "load-started" }
  | { kind: "load-ended"; outcome: Outcome<MemberType[]> };

export const loadingList: MemberTypesList = { state: "loading" };

export function nextList(
  _list: MemberTypesList,
  event: ListEvent,
): MemberTypesList {
  if (event.kind === "load-started") {
    return loadingList;
  }
  return event.outcome.ok
    ? { state: "loaded", types: event.outcome.data }
    : { state: "failed", failure: event.outcome.failure };
}

/** The rows on which the page offers "Change", and with them "Add member type"; none while a load runs or after it failed. */
export function rowsToOffer(list: MemberTypesList): MemberType[] | undefined {
  return list.state === "loaded" ? list.types : undefined;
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
