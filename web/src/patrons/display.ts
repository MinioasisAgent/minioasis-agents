import type { LinkCell } from "@/lib/links";
import type { EnrolmentFeePayment, PatronRecord } from "./answers";

/**
 * How the patron pages show values (brief 003, part 2, steps 1 and 4, brief 016, and brief 017).
 * This is presentation only: every rule about the values is the backend's.
 */

/** What a value that Koha does not hold is shown as. */
export const dash = "—";

/** A card number with at least four digits: `123` is `0123`. A card number that is not digits only is unchanged. */
export function formatCardNumber(cardNumber: string): string {
  return /^[0-9]+$/.test(cardNumber) ? cardNumber.padStart(4, "0") : cardNumber;
}

/** What `patronText` needs of a patron: the name and the card number, as the backend sends them. */
export interface NamedPatron {
  /** "{first name} {last name}", or the part that Koha holds. */
  name: string | null;
  cardNumber: string | null;
}

/**
 * The one way a return, the history, and the home page's cards write a
 * patron (brief 049, part 2, step 1): "{name} ({card number})", such as
 * "Mei Ling Tan (0123)", with the card number shown with at least four
 * digits. Without a card number, only the name; without a name, only the
 * card number; and without a patron, or without either, a dash.
 */
export function patronText(patron: NamedPatron | null): string {
  if (patron === null) {
    return dash;
  }
  const name = patron.name?.trim() ?? "";
  const card =
    patron.cardNumber === null || patron.cardNumber === ""
      ? ""
      : formatCardNumber(patron.cardNumber);
  if (name === "" && card === "") {
    return dash;
  }
  if (card === "") {
    return name;
  }
  return name === "" ? card : `${name} (${card})`;
}

/**
 * A patron written as `patronText` says, which opens the patron's page,
 * `/patrons/{id}`. A dash is not a link (brief 049, rule 5).
 */
export function patronLink(
  patron: (NamedPatron & { id: string }) | null,
): LinkCell {
  const text = patronText(patron);
  return {
    link: patron === null || text === dash ? undefined : patronPath(patron.id),
    text,
  };
}

/** The page of the patron `id`. */
export function patronPath(id: string): string {
  return `/patrons/${encodeURIComponent(id)}`;
}

/** An enrolment fee with two decimal places and no currency sign. */
export function formatFee(fee: number): string {
  return fee.toFixed(2);
}

/**
 * The sum of amounts that have at most two decimal places, added in cents so
 * that 10.1 + 0.2 is 10.3 exactly. A screen uses it only for a sum that a
 * brief names, such as the enrolment fee and the deposit (brief 030).
 */
export function sumOfAmounts(...amounts: number[]): number {
  return (
    amounts.reduce((total, amount) => total + Math.round(amount * 100), 0) / 100
  );
}

/**
 * The line about the enrolment fee in the panel "Patron added". The payment
 * can also be recorded for the deposit alone (brief 060, rule 2), so a fee of
 * 0 is never "recorded as paid".
 */
export function enrolmentFeeLine(
  fee: number,
  payment: EnrolmentFeePayment,
): string {
  const line = `Enrolment fee: ${formatFee(fee)}`;
  return fee > 0 && payment === "recorded" ? `${line}, recorded as paid` : line;
}

/** The line about the deposit in the panel "Patron added" (brief 030, part 2, step 2), or undefined when the type has none. */
export function depositLine(deposit: number): string | undefined {
  return deposit > 0 ? `Deposit: ${formatFee(deposit)}, collected.` : undefined;
}

export const paymentNotConfirmedWarning =
  "The payment of the enrolment fee could not be confirmed. The fee may be recorded as owed, and the patron may then be unable to check out books. Check the patron's Fines tab.";

/** After the entry of a deposit that staff collected failed: a patron who joins, or a higher deposit at an upgrade or a renewal (brief 060, part 5, first row). */
export const depositNotCollectedWarning =
  "The deposit could not be recorded. On the Fines tab, press Pay for what is owed, then Collect if the tab still shows it.";

/** After an entry of handing back a deposit, or of the deposit of a termination, failed (brief 060, part 5, third row). */
export const depositNotHandedBackWarning =
  "The deposit could not be recorded. Open the Fines tab. If it shows Finish, press Finish; if it shows Hand back, press Hand back.";

export function formatGender(gender: PatronRecord["gender"]): string {
  switch (gender) {
    case "male":
      return "Male";
    case "female":
      return "Female";
    default:
      return dash;
  }
}
