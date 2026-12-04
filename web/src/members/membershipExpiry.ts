import { addCalendarMonths } from "@/lib/calendarMonths";
import type { MemberField, MemberFormValues } from "./addMemberForm";
import type { MemberType } from "./answers";

/**
 * Expiry Date from the membership length (brief 004, part 2, step 10).
 *
 * `values` are the form's values after staff changed `changed`. When staff
 * chose a member type that has a membership length, or changed Date Enrolled
 * while such a type is chosen, Expiry Date becomes Date Enrolled plus that
 * many calendar months. A type without a membership length, an empty Date
 * Enrolled, and every other change leave Expiry Date as it is, so staff can
 * still change it afterwards. This is a suggestion, not a rule: the backend
 * checks the date that is sent (FE-002).
 */
export function withMembershipExpiry(
  values: MemberFormValues,
  changed: MemberField,
  memberTypes: readonly MemberType[],
): MemberFormValues {
  if (changed !== "memberTypeId" && changed !== "dateEnrolled") {
    return values;
  }
  if (values.memberTypeId === "" || values.dateEnrolled === "") {
    return values;
  }

  const months = memberTypes.find(
    (type) => type.id === values.memberTypeId,
  )?.membershipMonths;
  if (months === undefined || months === null) {
    return values;
  }

  const expiryDate = addCalendarMonths(values.dateEnrolled, months);
  return expiryDate === null ? values : { ...values, expiryDate };
}
