import type { components } from "@/api/generated/schema";

/**
 * The logic of the member types page (brief 004, part 2) that the frontend
 * owns: how values are shown, which field is empty, which field a public
 * error code names, and how the form's text becomes a request. The backend
 * checks every value (FE-002), so nothing here checks a range.
 */

export type MemberType = components["schemas"]["MemberType"];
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

/** An amount with two decimal places. */
export function formatAmount(value: number): string {
  return value.toFixed(2);
}

/** A whole-number value of the table, or "Not set". */
export function shownCount(value: number | null): string {
  return value === null ? notSet : String(value);
}

/** An amount of the table, with two decimal places, or "Not set". */
export function shownAmount(value: number | null): string {
  return value === null ? notSet : formatAmount(value);
}

/**
 * The list of the answer, or null when the answer is not a list of member
 * types that the page can show, which counts as no usable answer.
 */
export function readMemberTypes(data: unknown): MemberType[] | null {
  if (!Array.isArray(data)) {
    return null;
  }
  const entries: unknown[] = data;
  const usable = entries.every(
    (entry) =>
      typeof entry === "object" &&
      entry !== null &&
      typeof (entry as Record<string, unknown>).id === "string" &&
      typeof (entry as Record<string, unknown>).name === "string",
  );
  return usable ? (entries as MemberType[]) : null;
}

/**
 * The first field, in the form's order, that is empty. A number field whose
 * content the browser does not read as a number has the value "", so it
 * counts as empty too.
 */
export function firstEmptyField<Field extends string>(
  order: readonly Field[],
  values: FormValues<Field>,
): Field | undefined {
  return order.find((field) => values[field] === "");
}

/** The field that each public code of brief 004, part 3, names. */
const fieldOfCode: Record<string, AddField> = {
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

/** The field of the form that the public code names, if the form has it. */
export function fieldNamedBy<Field extends string>(
  code: string | undefined,
  order: readonly Field[],
): Field | undefined {
  if (code === undefined) {
    return undefined;
  }
  const field = fieldOfCode[code];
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
