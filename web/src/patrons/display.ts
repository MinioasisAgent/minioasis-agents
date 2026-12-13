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

/** The line about the enrolment fee in the panel "Patron added". */
export function enrolmentFeeLine(
  fee: number,
  payment: EnrolmentFeePayment,
): string {
  const line = `Enrolment fee: ${formatFee(fee)}`;
  return payment === "recorded" ? `${line}, recorded as paid` : line;
}

/** The line about the deposit in the panel "Patron added" (brief 030, part 2, step 2), or undefined when the type has none. */
export function depositLine(deposit: number): string | undefined {
  return deposit > 0 ? `Deposit: ${formatFee(deposit)}, collected.` : undefined;
}

export const paymentNotConfirmedWarning =
  "The payment of the enrolment fee could not be confirmed in Koha. Koha may hold the fee as owed, and the patron may then be unable to borrow. Check the patron's Fines tab.";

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
