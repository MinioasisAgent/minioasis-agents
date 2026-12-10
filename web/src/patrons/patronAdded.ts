import {
  isEnrolmentFeePayment,
  type AddedPatron,
  type EnrolmentFeePayment,
} from "./answers";

/**
 * What the add page passes to the patron's page through the router's
 * navigation state, so that the panel "Patron added" shows only after an add
 * (brief 003, part 7).
 */
export interface PatronAdded {
  enrolmentFee: number;
  enrolmentFeePayment: EnrolmentFeePayment;
}

interface PatronAddedState {
  patronAdded: PatronAdded;
}

export function patronAddedState(patron: AddedPatron): PatronAddedState {
  return {
    patronAdded: {
      enrolmentFee: patron.enrolmentFee,
      enrolmentFeePayment: patron.enrolmentFeePayment,
    },
  };
}

/** The add that led to the patron's page, or `undefined` when the page was reached another way. */
export function readPatronAdded(state: unknown): PatronAdded | undefined {
  if (typeof state !== "object" || state === null) {
    return undefined;
  }
  const { patronAdded } = state as Partial<Record<string, unknown>>;
  if (typeof patronAdded !== "object" || patronAdded === null) {
    return undefined;
  }
  const { enrolmentFee, enrolmentFeePayment } = patronAdded as Partial<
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
