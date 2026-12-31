import { holdAfterFailureMs } from "@/lib/holds";
import type { AddedPatron, EnrolmentFeePayment } from "./answers";
import {
  depositNotCollectedWarning,
  paymentNotConfirmedWarning,
} from "./display";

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
  /** Where the recording of the money stopped, or null when it finished (brief 060, part 5). */
  stoppedAt: AddedPatron["stoppedAt"];
  /** When the answer to the add arrived, in milliseconds since 1970 (see `holdAfterAddMs`). */
  addedAt: number;
  portraitNotSaved: boolean;
}

interface PatronAddedState {
  patronAdded: PatronAdded;
}

export function patronAddedState(
  patron: AddedPatron,
  portraitNotSaved: boolean,
  addedAt: number,
): PatronAddedState {
  return {
    patronAdded: {
      enrolmentFee: patron.enrolmentFee,
      enrolmentFeePayment: patron.enrolmentFeePayment,
      deposit: patron.deposit,
      stoppedAt: patron.stoppedAt,
      addedAt,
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

const stops: readonly unknown[] = [
  "deposit",
  "payment",
  null,
] satisfies PatronAdded["stoppedAt"][];

function isStoppedAt(value: unknown): value is PatronAdded["stoppedAt"] {
  return stops.includes(value);
}

/**
 * The warning of the panel "Patron added", or undefined when the money was
 * recorded or there was none: the deposit could not be recorded, so that no
 * payment was sent (brief 060, part 5), or the payment was not confirmed
 * (brief 003, part 2, step 4).
 */
export function patronAddedWarning(added: PatronAdded): string | undefined {
  if (added.stoppedAt === "deposit") {
    return depositNotCollectedWarning;
  }
  return added.enrolmentFeePayment === "not_confirmed"
    ? paymentNotConfirmedWarning
    : undefined;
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
  const {
    enrolmentFee,
    enrolmentFeePayment,
    deposit,
    stoppedAt,
    addedAt,
    portraitNotSaved,
  } = patronAdded as Partial<Record<string, unknown>>;
  if (
    typeof enrolmentFee !== "number" ||
    !Number.isFinite(enrolmentFee) ||
    !isEnrolmentFeePayment(enrolmentFeePayment) ||
    typeof deposit !== "number" ||
    !Number.isFinite(deposit) ||
    !isStoppedAt(stoppedAt) ||
    typeof addedAt !== "number" ||
    !Number.isFinite(addedAt) ||
    typeof portraitNotSaved !== "boolean"
  ) {
    return undefined;
  }
  return {
    enrolmentFee,
    enrolmentFeePayment,
    deposit,
    stoppedAt,
    addedAt,
    portraitNotSaved,
  };
}

/**
 * How much longer the Fines tab hides its buttons after an add that stopped
 * half-way, because Koha may still be recording an entry (brief 060, part 2,
 * step 6). The browser keeps the state of the add for the page, so the time
 * counts from the add: a page that opens again later hides nothing.
 */
export function holdAfterAddMs(
  added: PatronAdded | undefined,
  now: number,
): number {
  if (added === undefined || added.stoppedAt === null) {
    return 0;
  }
  const left = added.addedAt + holdAfterFailureMs - now;
  return Math.min(Math.max(left, 0), holdAfterFailureMs);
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
