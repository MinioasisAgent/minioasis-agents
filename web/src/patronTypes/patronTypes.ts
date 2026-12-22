import type { Failure } from "@/api/failure";
import type { components } from "@/api/generated/schema";
import type { PatronType } from "@/patrons/answers";
import type { Problems } from "@/lib/saveButton";
import { membershipLength, requiredMessage } from "@/patrons/addPatronForm";
import { formatFee } from "@/patrons/display";

/**
 * The logic of the patron types page (brief 004, part 2) that the frontend
 * owns: how values are shown, the checks of the form that brief 005, part 3,
 * repeats from the backend (FE-002), which field a public error code names,
 * and how the form's text becomes a request. The backend keeps every check.
 * How a failure is shown is brief 003's (`@/api/failure`), and so is the
 * formatting of an amount (`formatFee`).
 */

export type NewPatronType = components["schemas"]["NewPatronType"];
export type PatronTypeLimits = components["schemas"]["PatronTypeLimits"];

/**
 * The fields of the Add form, in the order of brief 004, part 2, step 3, with
 * the two values of brief 023, part 2, step 10, after "Fine per day", and the
 * deposit of brief 030, part 2, step 1, after the enrolment fee.
 */
export const addFields = [
  "name",
  "bookLimit",
  "enrolmentFee",
  "deposit",
  "membershipMonths",
  "loanDays",
  "renewals",
  "renewalDays",
  "finePerDay",
  "reservationsAllowed",
  "pickupDays",
] as const;

/**
 * The fields of the Change form, in the same order. Fine per day is one of
 * them only while the type has none (brief 028, part 2, step 4): see
 * `changeFieldsOf`.
 */
export const limitFields = [
  "bookLimit",
  "loanDays",
  "renewals",
  "renewalDays",
  "finePerDay",
  "reservationsAllowed",
  "pickupDays",
] as const;

export type AddField = (typeof addFields)[number];
export type LimitField = (typeof limitFields)[number];

/**
 * The fields that staff can change in the Change form of `type`. A fine per
 * day that is set cannot be changed, so it is shown with the name; a type
 * whose fine is "Not set" has the field, empty and required (brief 028,
 * part 2, step 4). The request always sends the fine (`limitsOf`).
 */
export function changeFieldsOf(type: PatronType): readonly LimitField[] {
  return type.finePerDay === null
    ? limitFields
    : limitFields.filter((field) => field !== "finePerDay");
}

/** What staff typed, one string for each field. A number field holds the browser's value. */
export type FormValues<Field extends string> = Record<Field, string>;

export const fieldLabels: Record<AddField, string> = {
  name: "Name",
  bookLimit: "Book limit",
  enrolmentFee: "Enrolment fee",
  deposit: "Deposit",
  membershipMonths: "Membership",
  loanDays: "Loan days",
  renewals: "Renewals",
  renewalDays: "Renewal days",
  finePerDay: "Fine per day",
  reservationsAllowed: "Reservations",
  pickupDays: "Pickup days",
};

export const notSet = "Not set";

/** A whole-number value of the table, or "Not set". */
export function shownCount(value: number | null): string {
  return value === null ? notSet : String(value);
}

/** A membership length: "1 month", "1 year", or "Not usable" (brief 028, part 2, step 2). */
export function shownMembership(months: number | null): string {
  return membershipLength(months) ?? "Not usable";
}

/** The two choices of the list Membership of the Add form (brief 028, part 2, step 3). */
export const membershipChoices = [
  { value: "1", label: "1 month" },
  { value: "12", label: "1 year" },
] as const;

/** An amount of the table, with two decimal places, or "Not set". */
export function shownAmount(value: number | null): string {
  return value === null ? notSet : formatFee(value);
}

/** The fine cap that Koha holds for a type, with two decimal places, or "None" (brief 051, part 2, step 1). */
export function shownFineCap(fineCap: number | null): string {
  return fineCap === null ? "None" : formatFee(fineCap);
}

/**
 * The yellow line of the column "Fine cap per book" when what Koha holds is not
 * what a save sets, or `undefined` when it is (brief 051, part 2, step 2).
 * A cap that is not up to date gives its line; only when the cap is up to
 * date does a price limit that is not up to date give its line. The caps are
 * compared as amounts in cents; no cap and a cap differ. The backend computes
 * what a save sets; the frontend only compares.
 */
export function fineCapNotice(type: PatronType): string | undefined {
  const cents = (amount: number | null) =>
    amount === null ? null : Math.round(amount * 100);
  if (cents(type.fineCap) !== cents(type.fineCapToSet)) {
    return type.fineCapToSet === null
      ? "Change and save to remove"
      : `Change and save to set ${formatFee(type.fineCapToSet)}`;
  }
  if (type.fineStopsAtPrice !== type.fineStopsAtPriceToSet) {
    return type.fineStopsAtPriceToSet
      ? "Change and save to stop fines at the book's price"
      : "Change and save to stop fines at the cap";
  }
  return undefined;
}

/** The line below the Add and the Change form (brief 051, part 2, step 3). */
export const fineCapNote =
  "The fine of each book stops at the deposit divided by the book limit.";

/**
 * The check of each number field (brief 004, part 3): its value, times
 * 10^`places`, must be a whole number from `min` to `max`. So `places` 0 is a
 * whole number, and `places` 2 an amount with at most two decimal places,
 * whose range is in hundredths. Membership is a list whose two choices are
 * both valid (brief 028), so it is only required.
 */
const numberChecks: Record<
  Exclude<AddField, "name" | "membershipMonths">,
  { places: number; min: bigint; max: bigint; message: string }
> = {
  bookLimit: {
    places: 0,
    min: 1n,
    max: 99n,
    message: "The book limit must be a whole number from 1 to 99.",
  },
  enrolmentFee: {
    places: 2,
    min: 0n,
    max: 999999n,
    message:
      "The enrolment fee must be an amount from 0 to 9999.99, with at most two decimal places.",
  },
  deposit: {
    places: 0,
    min: 0n,
    max: 99999n,
    message: "The deposit must be a whole amount from 0 to 99999.",
  },
  loanDays: {
    places: 0,
    min: 1n,
    max: 365n,
    message: "The loan days must be a whole number from 1 to 365.",
  },
  renewals: {
    places: 0,
    min: 0n,
    max: 99n,
    message: "The renewals must be a whole number from 0 to 99.",
  },
  renewalDays: {
    places: 0,
    min: 1n,
    max: 365n,
    message: "The renewal days must be a whole number from 1 to 365.",
  },
  finePerDay: {
    places: 2,
    min: 0n,
    max: 99999n,
    message:
      "The fine per day must be an amount from 0 to 999.99, with at most two decimal places.",
  },
  reservationsAllowed: {
    places: 0,
    min: 0n,
    max: 99n,
    message: "The reservations must be a whole number from 0 to 99.",
  },
  pickupDays: {
    places: 0,
    min: 1n,
    max: 99n,
    message: "The pickup days must be a whole number from 1 to 99.",
  },
};

/**
 * Every problem of the form at once (brief 005, part 3), for the fields that
 * the form shows. A field that is empty, a name of white space only, and a
 * number field whose content the browser does not read as a number (its
 * value is then "") show "This field is required.". The name's length is
 * left to the backend.
 */
export function patronTypeProblems<Field extends AddField>(
  fields: readonly Field[],
  values: FormValues<Field>,
): Problems<Field> {
  const problems: Problems<Field> = {};
  for (const field of fields) {
    const text = values[field].trim();
    const kind: AddField = field;
    if (text === "") {
      problems[field] = requiredMessage;
    } else if (kind !== "name" && kind !== "membershipMonths") {
      const check = numberChecks[kind];
      const value = scaledValue(text, check.places);
      if (value === undefined || value < check.min || value > check.max) {
        problems[field] = check.message;
      }
    }
  }
  return problems;
}

/**
 * The exact value of a number's text times 10^`places`, when that is a whole
 * number, and otherwise `undefined`. The text is read digit by digit, never as
 * a floating-point number, so `1.15` and `0.07` are exact, and `3.0` and `3e0`
 * are the whole number 3. A value of more than 12 digits before the point is
 * `undefined`: it is beyond every range of the form.
 */
export function scaledValue(text: string, places: number): bigint | undefined {
  const parts = /^(-?)(\d*)(?:\.(\d*))?(?:[eE]([+-]?\d+))?$/.exec(text);
  if (parts === null) {
    return undefined;
  }
  const [, sign = "", whole = "", fraction = "", exponent = "0"] = parts;
  if (whole === "" && fraction === "") {
    return undefined;
  }
  const digits = (whole + fraction).replace(/^0+/, "");
  if (digits === "") {
    return 0n;
  }
  // The value is digits × 10^power.
  const power = Number(exponent) - fraction.length + places;
  if (power > 12) {
    return undefined;
  }
  let scaled: bigint;
  if (power >= 0) {
    scaled = BigInt(digits) * 10n ** BigInt(power);
  } else if (-power < digits.length && /^0+$/.test(digits.slice(power))) {
    scaled = BigInt(digits.slice(0, power));
  } else {
    return undefined;
  }
  return sign === "-" ? -scaled : scaled;
}

/** The field that each public code of brief 004, part 3, names. */
const fieldOfCode: Readonly<Record<string, AddField>> = {
  "patron_types.invalid_name": "name",
  "patron_types.name_taken": "name",
  "patron_types.invalid_book_limit": "bookLimit",
  "patron_types.invalid_enrolment_fee": "enrolmentFee",
  "patron_types.invalid_deposit": "deposit",
  "patron_types.invalid_membership_months": "membershipMonths",
  "patron_types.invalid_loan_days": "loanDays",
  "patron_types.invalid_renewals": "renewals",
  "patron_types.invalid_renewal_days": "renewalDays",
  "patron_types.invalid_fine_per_day": "finePerDay",
  "patron_types.fine_fixed": "finePerDay",
  "patron_types.invalid_reservations": "reservationsAllowed",
  "patron_types.invalid_pickup_days": "pickupDays",
};

/** The field of the form that a failed request names, which then gets the keyboard focus, or `undefined`. */
export function fieldOfFailure<Field extends string>(
  failure: Failure,
  order: readonly Field[],
): Field | undefined {
  if (
    failure.kind !== "problem" ||
    failure.code === undefined ||
    !Object.hasOwn(fieldOfCode, failure.code)
  ) {
    return undefined;
  }
  const field = fieldOfCode[failure.code];
  return order.find((candidate) => candidate === field);
}

/** The values of the Add form when it opens. */
export function emptyAddValues(): FormValues<AddField> {
  return {
    name: "",
    bookLimit: "",
    enrolmentFee: "",
    deposit: "",
    membershipMonths: "",
    loanDays: "",
    renewals: "",
    renewalDays: "",
    finePerDay: "",
    reservationsAllowed: "",
    pickupDays: "",
  };
}

/** The values of the Change form when it opens: the type's present limits, and "" for "Not set". */
export function limitValuesOf(type: PatronType): FormValues<LimitField> {
  const text = (value: number | null) => (value === null ? "" : String(value));
  return {
    bookLimit: text(type.bookLimit),
    loanDays: text(type.loanDays),
    renewals: text(type.renewals),
    renewalDays: text(type.renewalDays),
    finePerDay: text(type.finePerDay),
    reservationsAllowed: text(type.reservationsAllowed),
    pickupDays: text(type.pickupDays),
  };
}

/**
 * The request of the Add form. The name is sent as staff typed it, because
 * the backend removes the white space around it. Each number field holds a
 * value that the browser read as a number, so it is sent as that number.
 * Membership holds "1" or "12": the form cannot be sent while it is empty.
 */
export function newPatronTypeOf(values: FormValues<AddField>): NewPatronType {
  return {
    name: values.name,
    bookLimit: Number(values.bookLimit),
    enrolmentFee: Number(values.enrolmentFee),
    membershipMonths: values.membershipMonths === "12" ? 12 : 1,
    loanDays: Number(values.loanDays),
    renewals: Number(values.renewals),
    renewalDays: Number(values.renewalDays),
    finePerDay: Number(values.finePerDay),
    reservationsAllowed: Number(values.reservationsAllowed),
    pickupDays: Number(values.pickupDays),
    deposit: Number(values.deposit),
  };
}

/** The request of the Change form. A fine that is set is sent as the type has it (`changeFieldsOf`). */
export function limitsOf(values: FormValues<LimitField>): PatronTypeLimits {
  return {
    bookLimit: Number(values.bookLimit),
    loanDays: Number(values.loanDays),
    renewals: Number(values.renewals),
    renewalDays: Number(values.renewalDays),
    finePerDay: Number(values.finePerDay),
    reservationsAllowed: Number(values.reservationsAllowed),
    pickupDays: Number(values.pickupDays),
  };
}
