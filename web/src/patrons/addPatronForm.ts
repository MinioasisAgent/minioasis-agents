import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { Problems } from "@/lib/saveButton";
import type { PatronGroup, PatronType, NewPatron } from "./answers";
import { withMembershipExpiry } from "./membershipExpiry";

/**
 * The logic of the patron form (brief 003, part 2, steps 1 to 5, and
 * brief 009). The form repeats the basic format checks of brief 005, part 3,
 * so that it can show each problem as staff type (FE-002, FE-007). The
 * backend keeps every check, and the form shows its answer too.
 */

/** What staff typed, field by field. An empty field is the empty string. */
export interface PatronFormValues {
  firstName: string;
  lastName: string;
  chineseName: string;
  dateEnrolled: string;
  expiryDate: string;
  patronTypeId: string;
  groupId: string;
  gender: "" | "male" | "female";
  ic: string;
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

export type PatronField = keyof PatronFormValues;

/** Every field, in the order of the form. */
export const formOrder: readonly PatronField[] = [
  "firstName",
  "lastName",
  "chineseName",
  "dateEnrolled",
  "expiryDate",
  "patronTypeId",
  "groupId",
  "gender",
  "ic",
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

export const requiredMessage = "This field is required.";

/** The messages of brief 003, part 3, that the form repeats (brief 005, part 3). */
export const expiryDateMessage =
  "Expiration date must be a valid date later than Registration date.";
export const icMessage = "The IC must have from 1 to 32 letters and digits.";
export const mobileMessage =
  "The mobile number must have from 1 to 32 characters.";
export const emailMessage = "The email must be a valid email address.";
export const noteMessage =
  "The note must have at most 1000 characters and must not contain < or >.";

/** A date as an `<input type="date">` holds it, `YYYY-MM-DD`, in the browser's own time zone. */
export function localDate(now: Date): string {
  const year = String(now.getFullYear()).padStart(4, "0");
  const month = String(now.getMonth() + 1).padStart(2, "0");
  const day = String(now.getDate()).padStart(2, "0");
  return `${year}-${month}-${day}`;
}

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

/**
 * An empty form, with Registration date filled in with today's date and
 * Country with "Malaysia" (brief 024, decision 5).
 */
export function emptyForm(today: string): PatronFormValues {
  return {
    firstName: "",
    lastName: "",
    chineseName: "",
    dateEnrolled: today,
    expiryDate: "",
    patronTypeId: "",
    groupId: "",
    gender: "",
    ic: "",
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
 * Every problem of the form at once (brief 005, part 3). White space around a
 * text field is ignored, as in the backend. The length limits other than the
 * mobile number's are left to the backend (brief 005, part 3).
 */
export function patronFormProblems(
  values: PatronFormValues,
): Problems<PatronField> {
  const problems: Problems<PatronField> = {};
  const text = (field: PatronField) => values[field].trim();

  for (const field of [
    "firstName",
    "lastName",
    "dateEnrolled",
    "expiryDate",
    "patronTypeId",
    "groupId",
    "gender",
    "ic",
    "mobile",
  ] as const) {
    if (text(field) === "") {
      problems[field] = requiredMessage;
    }
  }

  // An <input type="date"> holds "" or YYYY-MM-DD, so the text order is the
  // date order.
  if (
    problems.expiryDate === undefined &&
    values.dateEnrolled !== "" &&
    values.expiryDate <= values.dateEnrolled
  ) {
    problems.expiryDate = expiryDateMessage;
  }

  if (
    problems.ic === undefined &&
    !/^[A-Za-z0-9]{1,32}$/.test(text("ic").replace(/[ -]/g, ""))
  ) {
    problems.ic = icMessage;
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
 * The form's values after staff changed `field`, with Expiration date set from
 * the membership length (brief 004, part 2, step 10). On the edit patron form,
 * choosing a patron type leaves Expiration date as it is (brief 009, part 2,
 * step 2). While the form waits for an answer, nothing changes, so that what
 * is on screen is what was sent (brief 005, part 2, step 6).
 */
export function valuesAfterChange<Field extends PatronField>(
  values: PatronFormValues,
  field: Field,
  value: PatronFormValues[Field],
  patronTypes: readonly PatronType[],
  {
    sending,
    patronTypeSetsExpiry,
  }: { sending: boolean; patronTypeSetsExpiry: boolean },
): PatronFormValues {
  if (sending) {
    return values;
  }
  const changed = { ...values, [field]: value };
  if (field === "patronTypeId" && !patronTypeSetsExpiry) {
    return changed;
  }
  return withMembershipExpiry(changed, field, patronTypes);
}

/**
 * The add request, with what staff typed. The backend removes the white space
 * and checks every field. An optional field that is empty is left out.
 */
export function newPatronRequest(values: PatronFormValues): NewPatron {
  const request: NewPatron = {
    firstName: values.firstName,
    lastName: values.lastName,
    dateEnrolled: values.dateEnrolled,
    expiryDate: values.expiryDate,
    patronTypeId: values.patronTypeId,
    groupId: values.groupId,
    gender: values.gender,
    ic: values.ic,
    mobile: values.mobile,
  };
  for (const field of optionalFields) {
    if (values[field] !== "") {
      request[field] = values[field];
    }
  }
  return request;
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
] as const satisfies readonly (PatronField & keyof NewPatron)[];

/** The field that each public code of an invalid field names (brief 003, part 3). For the address, it is its first field. */
const fieldOfCode: Readonly<Record<string, PatronField>> = {
  "patrons.invalid_first_name": "firstName",
  "patrons.invalid_last_name": "lastName",
  "patrons.invalid_chinese_name": "chineseName",
  "patrons.invalid_date_enrolled": "dateEnrolled",
  "patrons.invalid_expiry_date": "expiryDate",
  "patrons.invalid_patron_type": "patronTypeId",
  "patrons.invalid_group": "groupId",
  "patrons.invalid_gender": "gender",
  "patrons.invalid_ic": "ic",
  "patrons.invalid_mobile": "mobile",
  "patrons.invalid_email": "email",
  "patrons.invalid_address": "addressLine1",
  "patrons.invalid_note": "note",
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

/** What the add page shows in place of the form, or the form with its two lists (brief 003, part 2, step 2). */
export type FormListsState =
  | { kind: "failed"; failure: Failure }
  | { kind: "empty"; message: string }
  | { kind: "ready"; patronTypes: PatronType[]; groups: PatronGroup[] };

export const noPatronTypesMessage =
  "No patron types are set up in Koha. Ask the maintainer.";
export const noGroupsMessage =
  "No groups are set up in Koha. Ask the maintainer.";

/**
 * A failure of either list comes first, the patron types' before the groups'.
 * Then an empty list, the patron types before the groups.
 */
export function formListsState(
  patronTypes: Outcome<PatronType[]>,
  groups: Outcome<PatronGroup[]>,
): FormListsState {
  if (!patronTypes.ok) {
    return { kind: "failed", failure: patronTypes.failure };
  }
  if (!groups.ok) {
    return { kind: "failed", failure: groups.failure };
  }
  if (patronTypes.data.length === 0) {
    return { kind: "empty", message: noPatronTypesMessage };
  }
  if (groups.data.length === 0) {
    return { kind: "empty", message: noGroupsMessage };
  }
  return { kind: "ready", patronTypes: patronTypes.data, groups: groups.data };
}

/** The enrolment fee of the chosen patron type, or `undefined` while none is chosen. */
export function chosenFee(
  patronTypes: readonly PatronType[],
  patronTypeId: string,
): number | undefined {
  if (patronTypeId === "") {
    return undefined;
  }
  return patronTypes.find((type) => type.id === patronTypeId)?.enrolmentFee;
}
