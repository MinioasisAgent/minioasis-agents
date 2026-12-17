import type { AddedPatron, EnrolmentFeePayment } from "./answers";

/**
 * What the add page passes to the patron's page through the router's
 * navigation state, so that the panel "Patron added" shows only after an add
 * (brief 003, part 7), and the panel about the portrait only after an add
 * whose portrait was not saved (brief 018, part 2, step 5).
 */
export interface PatronAdded {
  enrolmentFee: number;
  enrolmentFeePayment: EnrolmentFeePayment;
  /** The deposit that staff collected (brief 030, part 2, step 2). */
  deposit: number;
  portraitNotSaved: boolean;
}

interface PatronAddedState {
  patronAdded: PatronAdded;
}

export function patronAddedState(
  patron: AddedPatron,
  portraitNotSaved: boolean,
): PatronAddedState {
  return {
    patronAdded: {
      enrolmentFee: patron.enrolmentFee,
      enrolmentFeePayment: patron.enrolmentFeePayment,
      deposit: patron.deposit,
      portraitNotSaved,
    },
  };
}

const payments: readonly unknown[] = [
  "none",
  "recorded",
  "not_confirmed",
] satisfies EnrolmentFeePayment[];

function isEnrolmentFeePayment(value: unknown): value is EnrolmentFeePayment {
  return payments.includes(value);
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
  const { enrolmentFee, enrolmentFeePayment, deposit, portraitNotSaved } =
    patronAdded as Partial<Record<string, unknown>>;
  if (
    typeof enrolmentFee !== "number" ||
    !Number.isFinite(enrolmentFee) ||
    !isEnrolmentFeePayment(enrolmentFeePayment) ||
    typeof deposit !== "number" ||
    !Number.isFinite(deposit) ||
    typeof portraitNotSaved !== "boolean"
  ) {
    return undefined;
  }
  return { enrolmentFee, enrolmentFeePayment, deposit, portraitNotSaved };
}

/** The panel after an add whose portrait was not saved (brief 018, part 2, step 5). */
export const portraitNotSavedTitle =
  "The patron was added, but the portrait was not saved.";
export const uploadAgainText = "Upload it again here.";

/**
 * The navigation state after staff saved a portrait on the patron's page. The
 * panel about the portrait no longer shows, also after a reload, because the
 * browser keeps this state for the page. The panel "Patron added" stays. A
 * state that holds no add is returned unchanged.
 */
export function withPortraitSaved(state: unknown): unknown {
  const added = readPatronAdded(state);
  if (added === undefined) {
    return state;
  }
  return {
    ...(state as object),
    patronAdded: { ...added, portraitNotSaved: false },
  };
}
