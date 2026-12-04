import type { Failure } from "@/api/failure";
import type { components } from "@/api/generated/schema";
import type { MemberType } from "@/members/answers";
import { formatFee } from "@/members/display";

/**
 * The logic of the member types page (brief 004, part 2) that the frontend
 * owns: how values are shown, which field is empty, which field a public
 * error code names, and how the form's text becomes a request. The backend
 * checks every value (FE-002), so nothing here checks a range. How a failure
 * is shown is brief 003's (`@/api/failure`), and so is the formatting of an
 * amount (`formatFee`).
 */

export type NewMemberType = components["schemas"]["NewMemberType"];
export type MemberTypeLimits = components["schemas"]["MemberTypeLimits"];

/** The fields of the Add form, in the order of brief 004, part 2, step 3. */
export const addFields = [
  "name",
  "bookLimit",
  "enrolmentFee",
  "membershipMonths",
  "loanDays",
  "renewals",
  "renewalDays",
  "finePerDay",
] as const;

/** The fields of the Change form that staff can change, in the same order. */
export const limitFields = [
  "bookLimit",
  "loanDays",
  "renewals",
  "renewalDays",
  "finePerDay",
] as const;

export type AddField = (typeof addFields)[number];
export type LimitField = (typeof limitFields)[number];

/** What staff typed, one string for each field. A number field holds the browser's value. */
export type FormValues<Field extends string> = Record<Field, string>;

export const fieldLabels: Record<AddField, string> = {
  name: "Name",
  bookLimit: "Book limit",
  enrolmentFee: "Enrolment fee",
  membershipMonths: "Membership (months)",
  loanDays: "Loan days",
  renewals: "Renewals",
  renewalDays: "Renewal days",
  finePerDay: "Fine per day",
};

export const notSet = "Not set";

/** A whole-number value of the table, or "Not set". */
export function shownCount(value: number | null): string {
  return value === null ? notSet : String(value);
}

/** An amount of the table, with two decimal places, or "Not set". */
export function shownAmount(value: number | null): string {
  return value === null ? notSet : formatFee(value);
}

/**
 * The first field, in the form's order, that is empty: its value is the
 * empty string, as in brief 003's add member form. A field that holds only
 * white space is not empty, because whether it is valid is the backend's
 * rule. A number field whose content the browser does not read as a number
 * has the value "", so it counts as empty too.
 */
export function firstEmptyField<Field extends string>(
  order: readonly Field[],
  values: FormValues<Field>,
): Field | undefined {
  return order.find((field) => values[field] === "");
}

/** The field that each public code of brief 004, part 3, names. */
const fieldOfCode: Readonly<Record<string, AddField>> = {
  "member_types.invalid_name": "name",
  "member_types.name_taken": "name",
  "member_types.invalid_book_limit": "bookLimit",
  "member_types.invalid_enrolment_fee": "enrolmentFee",
  "member_types.invalid_membership_months": "membershipMonths",
  "member_types.invalid_loan_days": "loanDays",
  "member_types.invalid_renewals": "renewals",
  "member_types.invalid_renewal_days": "renewalDays",
  "member_types.invalid_fine_per_day": "finePerDay",
};

/** The field of the form that a failed request names, which then gets the keyboard focus, or `undefined`. */
export function fieldOfFailure<Field extends string>(
  failure: Failure,
  order: readonly Field[],
): Field | undefined {
  if (
    failure.kind !== "problem" ||
    failure.code === undefined ||
    !Object.hasOwn(fieldOfCode, failure.code)
  ) {
    return undefined;
  }
  const field = fieldOfCode[failure.code];
  return order.find((candidate) => candidate === field);
}

/** The values of the Add form when it opens. */
export function emptyAddValues(): FormValues<AddField> {
  return {
    name: "",
    bookLimit: "",
    enrolmentFee: "",
    membershipMonths: "",
    loanDays: "",
    renewals: "",
    renewalDays: "",
    finePerDay: "",
  };
}

/** The values of the Change form when it opens: the type's present limits, and "" for "Not set". */
export function limitValuesOf(type: MemberType): FormValues<LimitField> {
  const text = (value: number | null) => (value === null ? "" : String(value));
  return {
    bookLimit: text(type.bookLimit),
    loanDays: text(type.loanDays),
    renewals: text(type.renewals),
    renewalDays: text(type.renewalDays),
    finePerDay: text(type.finePerDay),
  };
}

/**
 * The request of the Add form. The name is sent as staff typed it, because
 * the backend removes the white space around it. Each number field holds a
 * value that the browser read as a number, so it is sent as that number.
 */
export function newMemberTypeOf(values: FormValues<AddField>): NewMemberType {
  return {
    name: values.name,
    bookLimit: Number(values.bookLimit),
    enrolmentFee: Number(values.enrolmentFee),
    membershipMonths: Number(values.membershipMonths),
    loanDays: Number(values.loanDays),
    renewals: Number(values.renewals),
    renewalDays: Number(values.renewalDays),
    finePerDay: Number(values.finePerDay),
  };
}

/** The request of the Change form. */
export function limitsOf(values: FormValues<LimitField>): MemberTypeLimits {
  return {
    bookLimit: Number(values.bookLimit),
    loanDays: Number(values.loanDays),
    renewals: Number(values.renewals),
    renewalDays: Number(values.renewalDays),
    finePerDay: Number(values.finePerDay),
  };
}
