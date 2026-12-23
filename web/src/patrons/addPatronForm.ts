import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { Problems } from "@/lib/saveButton";
import type { NewPatron, PatronType, PatronUpdate } from "./answers";
import { formatFee, sumOfAmounts } from "./display";

/**
 * The logic of the patron form (brief 003, part 2, steps 1 to 5, and
 * brief 009). The form repeats the basic format checks of brief 005, part 3,
 * so that it can show each problem as staff type (FE-002, FE-007). The
 * backend keeps every check, and the form shows its answer too. Since brief
 * 028, the backend sets the two dates from the patron type, the group is
 * gone, and the Edit dialog cannot change the patron type.
 */

/**
 * What staff typed in the fields that the Edit dialog changes (brief 028,
 * `PatronUpdate`), field by field. An empty field is the empty string.
 */
export interface PatronDetailsValues {
  firstName: string;
  lastName: string;
  chineseName: string;
  gender: "" | "male" | "female";
  idNumber: string;
  mobile: string;
  email: string;
  addressLine1: string;
  addressLine2: string;
  city: string;
  state: string;
  postcode: string;
  country: string;
  note: string;
}

/** What staff typed in Add patron: the details and the patron type. */
export interface PatronFormValues extends PatronDetailsValues {
  patronTypeId: string;
}

export type PatronDetailsField = keyof PatronDetailsValues;
export type PatronField = keyof PatronFormValues;

/** Every field of the Edit dialog, in the order of the form. */
export const detailsOrder: readonly PatronDetailsField[] = [
  "firstName",
  "lastName",
  "chineseName",
  "gender",
  "idNumber",
  "mobile",
  "email",
  "addressLine1",
  "addressLine2",
  "city",
  "state",
  "postcode",
  "country",
  "note",
];

/** Every field of Add patron, in the order of the form. */
export const formOrder: readonly PatronField[] = [
  "firstName",
  "lastName",
  "chineseName",
  "patronTypeId",
  ...detailsOrder.slice(3),
];

export const requiredMessage = "This field is required.";

/** The messages of brief 003, part 3, that the form repeats (brief 005, part 3). */
export const idNumberMessage =
  "The ID must have from 1 to 32 letters and digits.";
export const mobileMessage =
  "The mobile number must have from 1 to 32 characters.";
export const emailMessage = "The email must be a valid email address.";
export const noteMessage =
  "The note must have at most 1000 characters and must not contain < or >.";

/**
 * The values that the list State offers after its empty choice "—", written
 * exactly as Koha stores them (brief 024, step 6 and rule 1).
 */
export const stateChoices: readonly string[] = [
  "Johor",
  "Kedah",
  "Kelantan",
  "Kuala Lumpur",
  "Labuan",
  "Melaka",
  "Negeri Sembilan",
  "Pahang",
  "Perak",
  "Perlis",
  "Pulau Pinang",
  "Putrajaya",
  "Sabah",
  "Sarawak",
  "Selangor",
  "Terengganu",
];

/** The values that the list Country offers after its empty choice "—" (brief 024, step 7 and rule 1). */
export const countryChoices: readonly string[] = ["Malaysia"];

/**
 * The values of a list after its empty choice "—". A stored value that is not
 * in the list comes first, so that a migrated patron keeps it when staff save
 * without touching the field (brief 024, step 8).
 */
export function listChoices(
  listed: readonly string[],
  stored: string,
): readonly string[] {
  return stored === "" || listed.includes(stored)
    ? listed
    : [stored, ...listed];
}

/** An empty form, with Country filled in with "Malaysia" (brief 024, decision 5). */
export function emptyForm(): PatronFormValues {
  return {
    firstName: "",
    lastName: "",
    chineseName: "",
    patronTypeId: "",
    gender: "",
    idNumber: "",
    mobile: "",
    email: "",
    addressLine1: "",
    addressLine2: "",
    city: "",
    state: "",
    postcode: "",
    country: "Malaysia",
    note: "",
  };
}

/**
 * Every problem of Add patron at once (brief 005, part 3): the problems of
 * the details, and a patron type that is not chosen or whose membership
 * length is not usable (brief 028, part 2, step 5). Such a type keeps "Add
 * patron" disabled, and its line shows below the list as the field's message.
 */
export function patronFormProblems(
  values: PatronFormValues,
  patronTypes: readonly PatronType[],
): Problems<PatronField> {
  const problems: Problems<PatronField> = patronDetailsProblems(values);
  if (values.patronTypeId === "") {
    problems.patronTypeId = requiredMessage;
  } else if (
    chosenMembership(patronTypes, values.patronTypeId)?.kind === "unusable"
  ) {
    problems.patronTypeId = unusableMembershipMessage;
  }
  return problems;
}

/**
 * Every problem of the details at once (brief 005, part 3). White space
 * around a text field is ignored, as in the backend. The length limits other
 * than the mobile number's are left to the backend (brief 005, part 3).
 */
export function patronDetailsProblems(
  values: PatronDetailsValues,
): Problems<PatronDetailsField> {
  const problems: Problems<PatronDetailsField> = {};
  const text = (field: PatronDetailsField) => values[field].trim();

  for (const field of [
    "firstName",
    "lastName",
    "gender",
    "idNumber",
    "mobile",
  ] as const) {
    if (text(field) === "") {
      problems[field] = requiredMessage;
    }
  }

  if (
    problems.idNumber === undefined &&
    !/^[A-Za-z0-9]{1,32}$/.test(text("idNumber").replace(/[ -]/g, ""))
  ) {
    problems.idNumber = idNumberMessage;
  }

  if (problems.mobile === undefined && text("mobile").length > 32) {
    problems.mobile = mobileMessage;
  }

  const email = text("email");
  if (email !== "" && !isEmailShape(email)) {
    problems.email = emailMessage;
  }

  if (/[<>]/.test(values.note)) {
    problems.note = noteMessage;
  }

  return problems;
}

/** No white space, and exactly one @, which is neither the first nor the last character. */
function isEmailShape(email: string): boolean {
  const at = email.indexOf("@");
  return (
    !/\s/.test(email) &&
    at > 0 &&
    at < email.length - 1 &&
    email.indexOf("@", at + 1) === -1
  );
}

/**
 * The edit request, with what staff typed. The backend removes the white
 * space and checks every field. An optional field that is empty is left out.
 */
export function patronUpdateRequest(values: PatronDetailsValues): PatronUpdate {
  const request: PatronUpdate = {
    firstName: values.firstName,
    lastName: values.lastName,
    gender: values.gender,
    idNumber: values.idNumber,
    mobile: values.mobile,
  };
  for (const field of optionalFields) {
    if (values[field] !== "") {
      request[field] = values[field];
    }
  }
  return request;
}

/** The add request: the edit request with the patron type. */
export function newPatronRequest(values: PatronFormValues): NewPatron {
  return { ...patronUpdateRequest(values), patronTypeId: values.patronTypeId };
}

/** The optional fields, in the order of the form. */
const optionalFields = [
  "chineseName",
  "email",
  "addressLine1",
  "addressLine2",
  "city",
  "state",
  "postcode",
  "country",
  "note",
] as const satisfies readonly (PatronDetailsField & keyof PatronUpdate)[];

/** The field that each public code of an invalid field names (brief 003, part 3). For the address, it is its first field. */
const fieldOfCode: Readonly<Record<string, PatronField>> = {
  "patrons.invalid_first_name": "firstName",
  "patrons.invalid_last_name": "lastName",
  "patrons.invalid_chinese_name": "chineseName",
  "patrons.invalid_patron_type": "patronTypeId",
  "patrons.invalid_gender": "gender",
  "patrons.invalid_id_number": "idNumber",
  "patrons.invalid_mobile": "mobile",
  "patrons.invalid_email": "email",
  "patrons.invalid_address": "addressLine1",
  "patrons.invalid_note": "note",
  "patrons.unusable_membership_length": "patronTypeId",
};

/** The field that a failed add names, which then gets the keyboard focus, or `undefined`. */
export function fieldOfFailure(failure: Failure): PatronField | undefined {
  if (
    failure.kind !== "problem" ||
    failure.status !== 400 ||
    failure.code === undefined
  ) {
    return undefined;
  }
  return Object.hasOwn(fieldOfCode, failure.code)
    ? fieldOfCode[failure.code]
    : undefined;
}

/**
 * Where the keyboard focus goes after a failed add. The failure panel shows
 * above the form. When the answer names a field (step 5), that field takes the
 * focus. Otherwise (steps 6 and 7) the panel itself takes it.
 */
export type FocusAfterFailedAdd =
  { kind: "field"; field: PatronField } | { kind: "panel" };

export function focusAfterFailedAdd(failure: Failure): FocusAfterFailedAdd {
  const field = fieldOfFailure(failure);
  return field === undefined ? { kind: "panel" } : { kind: "field", field };
}

/** What the add page shows in place of the form, or the form with its list of patron types (brief 003, part 2, step 2). */
export type FormListsState =
  | { kind: "failed"; failure: Failure }
  | { kind: "empty"; message: string }
  | { kind: "ready"; patronTypes: PatronType[] };

export const noPatronTypesMessage =
  "No patron types are set up. Add one under Patron types.";

/** A failure of the list comes first, then an empty list. */
export function formListsState(
  patronTypes: Outcome<PatronType[]>,
): FormListsState {
  if (!patronTypes.ok) {
    return { kind: "failed", failure: patronTypes.failure };
  }
  if (patronTypes.data.length === 0) {
    return { kind: "empty", message: noPatronTypesMessage };
  }
  return { kind: "ready", patronTypes: patronTypes.data };
}

/**
 * The lines below the chosen patron type about money (brief 003, part 2,
 * step 1, and brief 030, part 2, step 2), or `undefined` while no type is
 * chosen. A type without a deposit in Koha counts as 0. When the type has a
 * deposit, staff collect the fee and the deposit together; otherwise the line
 * of brief 003 says to collect the fee, which Add patron records as paid.
 */
export interface FeeLines {
  fee: string;
  deposit: string;
  collect: string | undefined;
}

export function chosenFeeLines(
  patronTypes: readonly PatronType[],
  patronTypeId: string,
): FeeLines | undefined {
  const type =
    patronTypeId === ""
      ? undefined
      : patronTypes.find((entry) => entry.id === patronTypeId);
  if (type === undefined) {
    return undefined;
  }
  const deposit = type.deposit ?? 0;
  let collect: string | undefined;
  if (deposit > 0) {
    collect = `Collect ${formatFee(sumOfAmounts(type.enrolmentFee, deposit))} from the patron.`;
  } else if (type.enrolmentFee > 0) {
    collect =
      "Collect this fee from the patron. Add patron records it as paid.";
  }
  return {
    fee: `Enrolment fee: ${formatFee(type.enrolmentFee)}`,
    deposit: `Deposit: ${formatFee(deposit)}`,
    collect,
  };
}

export const unusableMembershipMessage =
  "This patron type has no usable membership length. Tell the maintainer.";

/**
 * The membership of a patron added today with the chosen patron type (brief
 * 028, part 2, step 5), or `undefined` while none is chosen. The backend
 * gives the expiration date as `newMembershipEnd`; the form only shows it
 * (brief 028, decision 6). A type without that date, or whose length is
 * neither 1 month nor 1 year, is not usable.
 */
export type ChosenMembership =
  { kind: "usable"; line: string } | { kind: "unusable" };

export function chosenMembership(
  patronTypes: readonly PatronType[],
  patronTypeId: string,
): ChosenMembership | undefined {
  const type = patronTypes.find((entry) => entry.id === patronTypeId);
  if (type === undefined) {
    return undefined;
  }
  const length = membershipLength(type.membershipMonths);
  if (type.newMembershipEnd === null || length === undefined) {
    return { kind: "unusable" };
  }
  return {
    kind: "usable",
    line: `Membership: from today to ${type.newMembershipEnd} (${length})`,
  };
}

/** "1 month" for 1, "1 year" for 12, and `undefined` for any other length (brief 028, part 3). */
export function membershipLength(
  months: number | null,
): "1 month" | "1 year" | undefined {
  if (months === 1) {
    return "1 month";
  }
  return months === 12 ? "1 year" : undefined;
}
