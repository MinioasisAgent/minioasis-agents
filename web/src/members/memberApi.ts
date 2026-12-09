import { api } from "@/api/api";
import { settle, type Outcome } from "@/api/settle";
import { isNoContent } from "@/memberTypes/memberTypeApi";
import {
  isAddedMember,
  isMemberGroupList,
  isMemberRecord,
  isMemberSearchResult,
  isMemberTypeList,
  type AddedMember,
  type MemberGroup,
  type MemberRecord,
  type MemberSearchResult,
  type MemberType,
  type NewMember,
} from "./answers";

/** The four calls of brief 003, the search of brief 006, and the edit of brief 009, through the one API client (FE-005). */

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

/**
 * Sends the edit of a member (brief 009). The answer, a 204, has no body. Like
 * the add, it takes no abort signal, so that a request that Koha may already
 * be working on always runs to its end.
 */
export function updateMember(
  id: string,
  member: NewMember,
): Promise<Outcome<undefined>> {
  return settle(
    () =>
      api.PUT("/api/v1/members/{id}", {
        params: { path: { id } },
        body: member,
      }),
    isNoContent,
  );
}

/** Searches members by card number, name, IC, or mobile. The text goes in the body, never in the address (brief 006, part 4). */
export function searchMembers(
  text: string,
  signal: AbortSignal,
): Promise<Outcome<MemberSearchResult>> {
  return settle(
    () => api.POST("/api/v1/members/search", { body: { text }, signal }),
    isMemberSearchResult,
  );
}
