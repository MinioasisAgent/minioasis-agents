import {
  isEnrolmentFeePayment,
  type AddedMember,
  type EnrolmentFeePayment,
} from "./answers";

/**
 * What the add page passes to the member's page through the router's
 * navigation state, so that the panel "Member added" shows only after an add
 * (brief 003, part 7).
 */
export interface MemberAdded {
  enrolmentFee: number;
  enrolmentFeePayment: EnrolmentFeePayment;
}

interface MemberAddedState {
  memberAdded: MemberAdded;
}

export function memberAddedState(member: AddedMember): MemberAddedState {
  return {
    memberAdded: {
      enrolmentFee: member.enrolmentFee,
      enrolmentFeePayment: member.enrolmentFeePayment,
    },
  };
}

/** The add that led to the member's page, or `undefined` when the page was reached another way. */
export function readMemberAdded(state: unknown): MemberAdded | undefined {
  if (typeof state !== "object" || state === null) {
    return undefined;
  }
  const { memberAdded } = state as Partial<Record<string, unknown>>;
  if (typeof memberAdded !== "object" || memberAdded === null) {
    return undefined;
  }
  const { enrolmentFee, enrolmentFeePayment } = memberAdded as Partial<
    Record<string, unknown>
  >;
  if (
    typeof enrolmentFee !== "number" ||
    !Number.isFinite(enrolmentFee) ||
    !isEnrolmentFeePayment(enrolmentFeePayment)
  ) {
    return undefined;
  }
  return { enrolmentFee, enrolmentFeePayment };
}
