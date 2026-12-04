import type {
  EnrolmentFeePayment,
  MemberGroup,
  MemberRecord,
  MemberType,
} from "./answers";

/**
 * How the member pages show values (brief 003, part 2, steps 1, 4, and 8).
 * This is presentation only: every rule about the values is the backend's.
 */

/** What a value that Koha does not hold is shown as. */
export const dash = "—";

/** A card number with at least four digits: `123` is `0123`. A card number that is not digits only is unchanged. */
export function formatCardNumber(cardNumber: string): string {
  return /^[0-9]+$/.test(cardNumber) ? cardNumber.padStart(4, "0") : cardNumber;
}

/** An enrolment fee with two decimal places and no currency sign. */
export function formatFee(fee: number): string {
  return fee.toFixed(2);
}

/** The line about the enrolment fee in the panel "Member added". */
export function enrolmentFeeLine(
  fee: number,
  payment: EnrolmentFeePayment,
): string {
  const line = `Enrolment fee: ${formatFee(fee)}`;
  return payment === "recorded" ? `${line}, recorded as paid` : line;
}

export const paymentNotConfirmedWarning =
  "The payment of the enrolment fee could not be confirmed in Koha. Koha may hold the fee as owed, and the member may then be unable to borrow. Tell the maintainer.";

export function formatGender(gender: MemberRecord["gender"]): string {
  switch (gender) {
    case "male":
      return "Male";
    case "female":
      return "Female";
    default:
      return dash;
  }
}

/** The parts of the address that Koha holds, one for each line, in the order of the form. */
export function addressLines(record: MemberRecord): string[] {
  return [
    record.addressLine1,
    record.addressLine2,
    record.city,
    record.state,
    record.postcode,
    record.country,
  ].filter((part): part is string => typeof part === "string" && part !== "");
}

/**
 * The name of a member type or a group. A code that is in no list, or a list
 * that could not be loaded, shows the code itself.
 */
export function nameFromList(
  code: string,
  list: readonly (MemberType | MemberGroup)[] | undefined,
): string {
  return list?.find((entry) => entry.id === code)?.name ?? code;
}

/** One row of the member's page: a label and its lines. A value that Koha does not hold is one dash. */
export interface RecordRow {
  label: string;
  lines: string[];
}

export interface RecordLists {
  memberTypes?: readonly MemberType[];
  groups?: readonly MemberGroup[];
}

/** The rows of the member's page, in the order of brief 003, part 2, step 8. */
export function recordRows(
  record: MemberRecord,
  { memberTypes, groups }: RecordLists,
): RecordRow[] {
  const text = (value: string | null | undefined): string[] =>
    typeof value === "string" && value !== "" ? [value] : [dash];
  const mapped = (
    value: string | null | undefined,
    show: (value: string) => string,
  ): string[] =>
    typeof value === "string" && value !== "" ? [show(value)] : [dash];
  const address = addressLines(record);

  return [
    {
      label: "Card Number",
      lines: mapped(record.cardNumber, formatCardNumber),
    },
    { label: "First name", lines: text(record.firstName) },
    { label: "Last name", lines: text(record.lastName) },
    { label: "Chinese name", lines: text(record.chineseName) },
    { label: "Date Enrolled", lines: text(record.dateEnrolled) },
    { label: "Expiry Date", lines: text(record.expiryDate) },
    {
      label: "Member type",
      lines: mapped(record.memberTypeId, (code) =>
        nameFromList(code, memberTypes),
      ),
    },
    {
      label: "Group",
      lines: mapped(record.groupId, (code) => nameFromList(code, groups)),
    },
    { label: "Gender", lines: [formatGender(record.gender)] },
    { label: "IC", lines: text(record.ic) },
    { label: "Mobile", lines: text(record.mobile) },
    { label: "Email", lines: text(record.email) },
    { label: "Address", lines: address.length > 0 ? address : [dash] },
    { label: "Note", lines: text(record.note) },
  ];
}
