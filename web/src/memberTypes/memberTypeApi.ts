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
    isMemberTypeListWithValues,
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

/** The six values of brief 004 that brief 003's check of the list does not look at. */
const brief004Values = [
  "membershipMonths",
  "bookLimit",
  "loanDays",
  "renewals",
  "renewalDays",
  "finePerDay",
] as const;

/**
 * The list as the member types page needs it: brief 003's check, and each of
 * the six values of brief 004 is a number or null. Another value would stop
 * the page from rendering, so such an answer counts as no usable answer.
 */
export function isMemberTypeListWithValues(
  data: unknown,
): data is MemberType[] {
  return (
    isMemberTypeList(data) &&
    data.every((entry) =>
      brief004Values.every((key) => {
        const value: unknown = entry[key];
        return value === null || typeof value === "number";
      }),
    )
  );
}

/** The answer of an add is one member type, as an entry of the list. */
export function isMemberType(data: unknown): data is MemberType {
  return isMemberTypeListWithValues([data]);
}

/** The answer of a change is a 204, which has no body, so openapi-fetch reads no data. */
export function isNoContent(data: unknown): data is undefined {
  return data === undefined;
}
