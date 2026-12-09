import { isServerFailureOrNoAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { MemberGroup, MemberType, NewMember } from "./answers";
import { withMembershipExpiry } from "./membershipExpiry";

/**
 * The logic of the add member form (brief 003, part 2, steps 1 to 5, and
 * brief 005). The form repeats the basic format checks of brief 005, part 3,
 * so that it can show every problem at once (FE-002, FE-007). The backend
 * keeps every check, and the form shows its answer too.
 */

/** What staff typed, field by field. An empty field is the empty string. */
export interface MemberFormValues {
  firstName: string;
  lastName: string;
  chineseName: string;
  dateEnrolled: string;
  expiryDate: string;
  memberTypeId: string;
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

export type MemberField = keyof MemberFormValues;

/** Every field, in the order of the form. */
export const formOrder: readonly MemberField[] = [
  "firstName",
  "lastName",
  "chineseName",
  "dateEnrolled",
  "expiryDate",
  "memberTypeId",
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
  "Expiry Date must be a valid date later than Date Enrolled.";
export const icMessage = "The IC must have from 1 to 32 letters and digits.";
export const mobileMessage =
  "The mobile number must have from 1 to 32 characters.";
export const emailMessage = "The email must be a valid email address.";
export const noteMessage =
  "The note must have at most 1000 characters and must not contain < or >.";

/** The message of each field that fails a check. A field without a problem has no entry. */
export type Problems<Field extends string> = Partial<Record<Field, string>>;

/** The first field, in `order`, that has a problem: it takes the keyboard focus. */
export function firstProblemField<Field extends string>(
  order: readonly Field[],
  problems: Problems<Field>,
): Field | undefined {
  return order.find((field) => problems[field] !== undefined);
}

/** A date as an `<input type="date">` holds it, `YYYY-MM-DD`, in the browser's own time zone. */
export function localDate(now: Date): string {
  const year = String(now.getFullYear()).padStart(4, "0");
  const month = String(now.getMonth() + 1).padStart(2, "0");
  const day = String(now.getDate()).padStart(2, "0");
  return `${year}-${month}-${day}`;
}

/** An empty form, with Date Enrolled filled in with today's date. */
export function emptyForm(today: string): MemberFormValues {
  return {
    firstName: "",
    lastName: "",
    chineseName: "",
    dateEnrolled: today,
    expiryDate: "",
    memberTypeId: "",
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
    country: "",
    note: "",
  };
}

/**
 * Every problem of the form at once (brief 005, part 3). White space around a
 * text field is ignored, as in the backend. The length limits other than the
 * mobile number's are left to the backend (brief 005, part 3).
 */
export function memberFormProblems(
  values: MemberFormValues,
): Problems<MemberField> {
  const problems: Problems<MemberField> = {};
  const text = (field: MemberField) => values[field].trim();

  for (const field of [
    "firstName",
    "lastName",
    "dateEnrolled",
    "expiryDate",
    "memberTypeId",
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
 * The form's values after staff changed `field`, with Expiry Date set from the
 * membership length (brief 004, part 2, step 10). On the edit member form,
 * choosing a member type leaves Expiry Date as it is (brief 009, part 2,
 * step 2). While the form waits for an answer, nothing changes, so that what
 * is on screen is what was sent (brief 005, part 2, step 6).
 */
export function valuesAfterChange<Field extends MemberField>(
  values: MemberFormValues,
  field: Field,
  value: MemberFormValues[Field],
  memberTypes: readonly MemberType[],
  {
    sending,
    memberTypeSetsExpiry,
  }: { sending: boolean; memberTypeSetsExpiry: boolean },
): MemberFormValues {
  if (sending) {
    return values;
  }
  const changed = { ...values, [field]: value };
  if (field === "memberTypeId" && !memberTypeSetsExpiry) {
    return changed;
  }
  return withMembershipExpiry(changed, field, memberTypes);
}

/**
 * The add request, with what staff typed. The backend removes the white space
 * and checks every field. An optional field that is empty is left out.
 */
export function newMemberRequest(values: MemberFormValues): NewMember {
  const request: NewMember = {
    firstName: values.firstName,
    lastName: values.lastName,
    dateEnrolled: values.dateEnrolled,
    expiryDate: values.expiryDate,
    memberTypeId: values.memberTypeId,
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
] as const satisfies readonly (MemberField & keyof NewMember)[];

/** The field that each public code of an invalid field names (brief 003, part 3). For the address, it is its first field. */
const fieldOfCode: Readonly<Record<string, MemberField>> = {
  "members.invalid_first_name": "firstName",
  "members.invalid_last_name": "lastName",
  "members.invalid_chinese_name": "chineseName",
  "members.invalid_date_enrolled": "dateEnrolled",
  "members.invalid_expiry_date": "expiryDate",
  "members.invalid_member_type": "memberTypeId",
  "members.invalid_group": "groupId",
  "members.invalid_gender": "gender",
  "members.invalid_ic": "ic",
  "members.invalid_mobile": "mobile",
  "members.invalid_email": "email",
  "members.invalid_address": "addressLine1",
  "members.invalid_note": "note",
};

/** The field that a failed add names, which then gets the keyboard focus, or `undefined`. */
export function fieldOfFailure(failure: Failure): MemberField | undefined {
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
  { kind: "field"; field: MemberField } | { kind: "panel" };

export function focusAfterFailedAdd(failure: Failure): FocusAfterFailedAdd {
  const field = fieldOfFailure(failure);
  return field === undefined ? { kind: "panel" } : { kind: "field", field };
}

/**
 * The failure panel that stays after a later submit stops on a check of the
 * form. The panel of an invalid field or of a conflict is about the
 * values on the form, which staff have changed since, so it goes. The panel of
 * a server failure or of no answer (step 7) says what Koha may already hold,
 * which stays true until the next request is sent, so it stays.
 */
export function failureAfterCheckStop(
  failure: Failure | undefined,
): Failure | undefined {
  return failure !== undefined && isServerFailureOrNoAnswer(failure)
    ? failure
    : undefined;
}

/** What the add page shows in place of the form, or the form with its two lists (brief 003, part 2, step 2). */
export type FormListsState =
  | { kind: "failed"; failure: Failure }
  | { kind: "empty"; message: string }
  | { kind: "ready"; memberTypes: MemberType[]; groups: MemberGroup[] };

export const noMemberTypesMessage =
  "No member types are set up in Koha. Ask the maintainer.";
export const noGroupsMessage =
  "No groups are set up in Koha. Ask the maintainer.";

/**
 * A failure of either list comes first, the member types' before the groups'.
 * Then an empty list, the member types before the groups.
 */
export function formListsState(
  memberTypes: Outcome<MemberType[]>,
  groups: Outcome<MemberGroup[]>,
): FormListsState {
  if (!memberTypes.ok) {
    return { kind: "failed", failure: memberTypes.failure };
  }
  if (!groups.ok) {
    return { kind: "failed", failure: groups.failure };
  }
  if (memberTypes.data.length === 0) {
    return { kind: "empty", message: noMemberTypesMessage };
  }
  if (groups.data.length === 0) {
    return { kind: "empty", message: noGroupsMessage };
  }
  return { kind: "ready", memberTypes: memberTypes.data, groups: groups.data };
}

/** The enrolment fee of the chosen member type, or `undefined` while none is chosen. */
export function chosenFee(
  memberTypes: readonly MemberType[],
  memberTypeId: string,
): number | undefined {
  if (memberTypeId === "") {
    return undefined;
  }
  return memberTypes.find((type) => type.id === memberTypeId)?.enrolmentFee;
}
