import { api } from "@/api/api";
import { settle, type Outcome } from "@/api/settle";
import {
  isAddedMember,
  isMemberGroupList,
  isMemberRecord,
  isMemberTypeList,
  type AddedMember,
  type MemberGroup,
  type MemberRecord,
  type MemberType,
  type NewMember,
} from "./answers";

/** The four calls of brief 003, through the one API client (FE-005). */

export function loadMemberLists(
  signal: AbortSignal,
): Promise<[Outcome<MemberType[]>, Outcome<MemberGroup[]>]> {
  return Promise.all([
    settle(() => api.GET("/api/v1/member-types", { signal }), isMemberTypeList),
    settle(
      () => api.GET("/api/v1/member-groups", { signal }),
      isMemberGroupList,
    ),
  ]);
}

export function loadMember(
  id: string,
  signal: AbortSignal,
): Promise<Outcome<MemberRecord>> {
  return settle(
    () => api.GET("/api/v1/members/{id}", { params: { path: { id } }, signal }),
    isMemberRecord,
  );
}

/**
 * Sends the add request. It takes no abort signal on purpose: a request that
 * the browser abandons after Koha created the patron stops the backend's work,
 * and the payment of the enrolment fee is then not recorded (brief 003,
 * part 8). So the request always runs to its end, even when staff leave the
 * page.
 */
export function addMember(member: NewMember): Promise<Outcome<AddedMember>> {
  return settle(
    () => api.POST("/api/v1/members", { body: member }),
    isAddedMember,
  );
}
