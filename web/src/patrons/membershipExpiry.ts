import { addCalendarMonths } from "@/lib/calendarMonths";
import type { PatronField, PatronFormValues } from "./addPatronForm";
import type { PatronType } from "./answers";

/**
 * Expiry date from the membership length (brief 004, part 2, step 10).
 *
 * `values` are the form's values after staff changed `changed`. When staff
 * chose a patron type that has a membership length, or changed Date enrolled
 * while such a type is chosen, Expiry date becomes Date enrolled plus that
 * many calendar months. A type without a membership length, an empty Date
 * enrolled, and every other change leave Expiry date as it is, so staff can
 * still change it afterwards. This is a suggestion, not a rule: the backend
 * checks the date that is sent (FE-002).
 */
export function withMembershipExpiry(
  values: PatronFormValues,
  changed: PatronField,
  patronTypes: readonly PatronType[],
): PatronFormValues {
  if (changed !== "patronTypeId" && changed !== "dateEnrolled") {
    return values;
  }
  if (values.patronTypeId === "" || values.dateEnrolled === "") {
    return values;
  }

  const months = patronTypes.find(
    (type) => type.id === values.patronTypeId,
  )?.membershipMonths;
  if (months === undefined || months === null) {
    return values;
  }

  const expiryDate = addCalendarMonths(values.dateEnrolled, months);
  return expiryDate === null ? values : { ...values, expiryDate };
}
