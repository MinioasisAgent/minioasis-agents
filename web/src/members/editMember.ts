import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { formListsState, type MemberFormValues } from "./addMemberForm";
import type { MemberGroup, MemberRecord, MemberType } from "./answers";

/** The logic of the edit member page (brief 009, part 2). */

/**
 * The form filled in with the member's record (step 2). A field that Koha
 * holds no value for is empty. A member type or group that is not in its list
 * is left unselected, so that the form's check asks staff to choose one.
 */
export function formValuesOfRecord(
  record: MemberRecord,
  memberTypes: readonly MemberType[],
  groups: readonly MemberGroup[],
): MemberFormValues {
  const text = (value: string | null | undefined) => value ?? "";
  const fromList = (
    code: string | null | undefined,
    list: readonly (MemberType | MemberGroup)[],
  ) => (list.some((entry) => entry.id === code) ? text(code) : "");

  return {
    firstName: text(record.firstName),
    lastName: text(record.lastName),
    chineseName: text(record.chineseName),
    dateEnrolled: text(record.dateEnrolled),
    expiryDate: text(record.expiryDate),
    memberTypeId: fromList(record.memberTypeId, memberTypes),
    groupId: fromList(record.groupId, groups),
    gender: record.gender ?? "",
    ic: text(record.ic),
    mobile: text(record.mobile),
    email: text(record.email),
    addressLine1: text(record.addressLine1),
    addressLine2: text(record.addressLine2),
    city: text(record.city),
    state: text(record.state),
    postcode: text(record.postcode),
    country: text(record.country),
    note: text(record.note),
  };
}

/**
 * What the edit page shows (step 3). It loads until the record and both lists
 * have arrived. A member that Koha does not have is shown without "Try again",
 * as on the member's page. Every other failure, of the record or of a list,
 * is shown with it. An empty list shows its message in place of the form, as
 * on the add page.
 */
export type EditPageState =
  | { kind: "loading" }
  | { kind: "not-found"; failure: Failure }
  | { kind: "failed"; failure: Failure }
  | { kind: "empty"; message: string }
  | {
      kind: "ready";
      record: MemberRecord;
      memberTypes: MemberType[];
      groups: MemberGroup[];
    };

export const loadingEditPage: EditPageState = { kind: "loading" };

export function editPageState(
  member: Outcome<MemberRecord>,
  memberTypes: Outcome<MemberType[]>,
  groups: Outcome<MemberGroup[]>,
): EditPageState {
  if (!member.ok) {
    const { failure } = member;
    return failure.kind === "problem" && failure.code === "members.not_found"
      ? { kind: "not-found", failure }
      : { kind: "failed", failure };
  }
  const lists = formListsState(memberTypes, groups);
  if (lists.kind !== "ready") {
    return lists;
  }
  return {
    kind: "ready",
    record: member.data,
    memberTypes: lists.memberTypes,
    groups: lists.groups,
  };
}

/**
 * What the edit page passes to the member's page through the router's
 * navigation state, so that the panel "Changes saved" shows only after a save
 * (step 5).
 */
interface ChangesSavedState {
  changesSaved: true;
}

export const changesSavedState: ChangesSavedState = { changesSaved: true };

/** Whether the member's page was reached from a successful save. */
export function readChangesSaved(state: unknown): boolean {
  return (
    typeof state === "object" &&
    state !== null &&
    (state as Partial<Record<string, unknown>>).changesSaved === true
  );
}
