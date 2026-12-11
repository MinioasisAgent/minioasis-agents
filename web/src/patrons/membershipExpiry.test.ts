import { expect, test } from "vitest";
import { emptyForm, type PatronFormValues } from "./addPatronForm";
import type { PatronType } from "./answers";
import { withMembershipExpiry } from "./membershipExpiry";

const type = (id: string, membershipMonths: number | null): PatronType => ({
  id,
  name: id,
  enrolmentFee: 0,
  membershipMonths,
  bookLimit: null,
  loanDays: null,
  renewals: null,
  renewalDays: null,
  finePerDay: null,
  reservationsAllowed: null,
  pickupDays: null,
});

const patronTypes = [type("YEAR", 12), type("MONTH", 1), type("OPEN", null)];

function form(changes: Partial<PatronFormValues>): PatronFormValues {
  return { ...emptyForm("2026-01-31"), ...changes };
}

test("choosing a type with a membership length sets Expiry date", () => {
  const values = form({ patronTypeId: "YEAR" });
  expect(
    withMembershipExpiry(values, "patronTypeId", patronTypes).expiryDate,
  ).toBe("2027-01-31");
});

test("choosing a type sets Expiry date also when staff typed one before", () => {
  const values = form({ expiryDate: "2030-06-01", patronTypeId: "MONTH" });
  expect(
    withMembershipExpiry(values, "patronTypeId", patronTypes).expiryDate,
  ).toBe("2026-02-28");
});

test("changing Date enrolled while such a type is chosen sets Expiry date", () => {
  const values = form({
    patronTypeId: "MONTH",
    dateEnrolled: "2028-01-31",
    expiryDate: "2026-02-28",
  });
  expect(
    withMembershipExpiry(values, "dateEnrolled", patronTypes).expiryDate,
  ).toBe("2028-02-29");
});

test("staff can still change Expiry date afterwards", () => {
  const values = form({ patronTypeId: "YEAR", expiryDate: "2026-12-31" });
  expect(withMembershipExpiry(values, "expiryDate", patronTypes)).toBe(values);
});

test.each([
  [
    "a type without a membership length",
    { patronTypeId: "OPEN" },
    "patronTypeId",
  ],
  ["choosing no type", { patronTypeId: "" }, "patronTypeId"],
  ["a type that is not in the list", { patronTypeId: "GONE" }, "patronTypeId"],
  [
    "an empty Date enrolled",
    { patronTypeId: "YEAR", dateEnrolled: "" },
    "dateEnrolled",
  ],
  [
    "a change of Date enrolled while a type without a length is chosen",
    { patronTypeId: "OPEN", dateEnrolled: "2026-03-01" },
    "dateEnrolled",
  ],
  [
    "a change of another field",
    { patronTypeId: "YEAR", firstName: "Mei" },
    "firstName",
  ],
] as const)("%s leaves Expiry date as it is", (_, changes, changed) => {
  const values = form({ ...changes, expiryDate: "2026-07-01" });
  expect(withMembershipExpiry(values, changed, patronTypes).expiryDate).toBe(
    "2026-07-01",
  );
});
