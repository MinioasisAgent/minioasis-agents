import { api } from "@/api/api";
import { settle, type Outcome } from "@/api/settle";
import { isMemberTypeList, type MemberType } from "@/members/answers";
import type { MemberTypeLimits, NewMemberType } from "./memberTypes";

/** The three calls of brief 004, through the one API client (FE-005). */

export function loadMemberTypes(
  signal: AbortSignal,
): Promise<Outcome<MemberType[]>> {
  return settle(
    () => api.GET("/api/v1/member-types", { signal }),
    isMemberTypeList,
  );
}

/**
 * Sends the add request. Like brief 003's add, it takes no abort signal, so
 * that a request that Koha may already be working on always runs to its end.
 */
export function addMemberType(
  memberType: NewMemberType,
): Promise<Outcome<MemberType>> {
  return settle(
    () => api.POST("/api/v1/member-types", { body: memberType }),
    isMemberType,
  );
}

/** Sends the change of the five limits. The answer, a 204, has no body. */
export function setMemberTypeLimits(
  id: string,
  limits: MemberTypeLimits,
): Promise<Outcome<undefined>> {
  return settle(
    () =>
      api.PUT("/api/v1/member-types/{id}/limits", {
        params: { path: { id } },
        body: limits,
      }),
    isNoContent,
  );
}

/** The answer of an add is one member type, as an entry of the list. */
export function isMemberType(data: unknown): data is MemberType {
  return isMemberTypeList([data]);
}

/** The answer of a change is a 204, which has no body, so openapi-fetch reads no data. */
export function isNoContent(data: unknown): data is undefined {
  return data === undefined;
}
