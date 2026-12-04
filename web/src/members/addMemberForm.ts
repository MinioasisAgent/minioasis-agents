import { isServerFailureOrNoAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { MemberGroup, MemberType, NewMember } from "./answers";

/**
 * The logic of the add member form (brief 003, part 2, steps 1 to 5). The
 * form checks one thing itself: that no required field is empty (FE-002).
 * Every other check is the backend's, and the form only shows its answer.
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

/** The required fields, in the order of the form. */
export const requiredFields: readonly MemberField[] = [
  "firstName",
  "lastName",
  "dateEnrolled",
  "expiryDate",
  "memberTypeId",
  "groupId",
  "gender",
  "ic",
  "mobile",
];

export const requiredMessage = "This field is required.";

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
 * The first required field that is empty, or `undefined`. A field that holds
 * only white space is not empty here: whether it is valid is the backend's
 * rule, and its answer names the field.
 */
export function firstEmptyRequiredField(
  values: MemberFormValues,
): MemberField | undefined {
  return requiredFields.find((field) => values[field] === "");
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
 * Where the keyboard focus goes after a failed add. The failure panel stays
 * at the top of the visible area while the form scrolls, so that staff see
 * it. When the answer names a field (step 5), that field takes the focus and
 * is scrolled into view below the panel. Otherwise (steps 6 and 7) the panel
 * itself takes it.
 */
export type FocusAfterFailedAdd =
  { kind: "field"; field: MemberField } | { kind: "panel" };

export function focusAfterFailedAdd(failure: Failure): FocusAfterFailedAdd {
  const field = fieldOfFailure(failure);
  return field === undefined ? { kind: "panel" } : { kind: "field", field };
}

/**
 * The failure panel that stays after a later submit stops on an empty
 * required field. The panel of an invalid field or of a conflict is about the
 * values on the form, which staff have changed since, so it goes. The panel of
 * a server failure or of no answer (step 7) says what Koha may already hold,
 * which stays true until the next request is sent, so it stays.
 */
export function failureAfterEmptyFieldStop(
  failure: Failure | undefined,
): Failure | undefined {
  return failure !== undefined && isServerFailureOrNoAnswer(failure)
    ? failure
    : undefined;
}

/** The distance in pixels between the top of the visible area and the panel while it stays there. */
export const failurePanelTop = 16;

/**
 * The room in pixels that a control needs above it while the panel stays at
 * the top of the visible area: the panel, the gap above it, and room for the
 * control's label below it, so that the panel never covers the control that
 * has the focus.
 */
export function failurePanelClearance(panelHeight: number): number {
  return Math.ceil(failurePanelTop + panelHeight + 40);
}

/** The room in pixels that a focused control keeps below it, to the bottom of the visible area. */
export const bottomClearance = 16;

/**
 * How far to scroll the page, in pixels, so that a focused control is wholly
 * in the visible area and below the room that `topClearance` keeps free for
 * the failure panel. Positive scrolls down. A control that already fits needs
 * no scroll. A control that is too tall to fit keeps its top in view.
 */
export function scrollToReveal(
  control: { top: number; bottom: number },
  topClearance: number,
  viewportHeight: number,
): number {
  if (control.top < topClearance) {
    return control.top - topClearance;
  }
  const overflow = control.bottom - (viewportHeight - bottomClearance);
  if (overflow > 0) {
    return Math.min(overflow, control.top - topClearance);
  }
  return 0;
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
