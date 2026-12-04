import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { MemberGroup, MemberRecord, MemberType } from "./answers";
import { recordRows, type RecordRow } from "./display";

/**
 * What the member's page shows once its three calls have answered (brief 003,
 * part 2, step 8). A member that Koha does not have is shown without "Try
 * again"; every other failure of the record is shown with it. A list that
 * could not be loaded leaves its codes in place of the names.
 */
export type MemberPageState =
  | { kind: "not-found"; failure: Failure }
  | { kind: "failed"; failure: Failure }
  | { kind: "loaded"; rows: RecordRow[] };

export function memberPageState(
  member: Outcome<MemberRecord>,
  memberTypes: Outcome<MemberType[]>,
  groups: Outcome<MemberGroup[]>,
): MemberPageState {
  if (!member.ok) {
    const { failure } = member;
    return failure.kind === "problem" && failure.code === "members.not_found"
      ? { kind: "not-found", failure }
      : { kind: "failed", failure };
  }
  return {
    kind: "loaded",
    rows: recordRows(member.data, {
      ...(memberTypes.ok ? { memberTypes: memberTypes.data } : {}),
      ...(groups.ok ? { groups: groups.data } : {}),
    }),
  };
}
