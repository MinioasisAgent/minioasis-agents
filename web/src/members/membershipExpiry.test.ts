import { expect, test } from "vitest";
import { emptyForm, type MemberFormValues } from "./addMemberForm";
import type { MemberType } from "./answers";
import { withMembershipExpiry } from "./membershipExpiry";

const type = (id: string, membershipMonths: number | null): MemberType => ({
  id,
  name: id,
  enrolmentFee: 0,
  membershipMonths,
  bookLimit: null,
  loanDays: null,
  renewals: null,
  renewalDays: null,
  finePerDay: null,
});

const memberTypes = [type("YEAR", 12), type("MONTH", 1), type("OPEN", null)];

function form(changes: Partial<MemberFormValues>): MemberFormValues {
  return { ...emptyForm("2026-01-31"), ...changes };
}

test("choosing a type with a membership length sets Expiry Date", () => {
  const values = form({ memberTypeId: "YEAR" });
  expect(
    withMembershipExpiry(values, "memberTypeId", memberTypes).expiryDate,
  ).toBe("2027-01-31");
});

test("choosing a type sets Expiry Date also when staff typed one before", () => {
  const values = form({ expiryDate: "2030-06-01", memberTypeId: "MONTH" });
  expect(
    withMembershipExpiry(values, "memberTypeId", memberTypes).expiryDate,
  ).toBe("2026-02-28");
});

test("changing Date Enrolled while such a type is chosen sets Expiry Date", () => {
  const values = form({
    memberTypeId: "MONTH",
    dateEnrolled: "2028-01-31",
    expiryDate: "2026-02-28",
  });
  expect(
    withMembershipExpiry(values, "dateEnrolled", memberTypes).expiryDate,
  ).toBe("2028-02-29");
});

test("staff can still change Expiry Date afterwards", () => {
  const values = form({ memberTypeId: "YEAR", expiryDate: "2026-12-31" });
  expect(withMembershipExpiry(values, "expiryDate", memberTypes)).toBe(values);
});

test.each([
  [
    "a type without a membership length",
    { memberTypeId: "OPEN" },
    "memberTypeId",
  ],
  ["choosing no type", { memberTypeId: "" }, "memberTypeId"],
  ["a type that is not in the list", { memberTypeId: "GONE" }, "memberTypeId"],
  [
    "an empty Date Enrolled",
    { memberTypeId: "YEAR", dateEnrolled: "" },
    "dateEnrolled",
  ],
  [
    "a change of Date Enrolled while a type without a length is chosen",
    { memberTypeId: "OPEN", dateEnrolled: "2026-03-01" },
    "dateEnrolled",
  ],
  [
    "a change of another field",
    { memberTypeId: "YEAR", firstName: "Mei" },
    "firstName",
  ],
] as const)("%s leaves Expiry Date as it is", (_, changes, changed) => {
  const values = form({ ...changes, expiryDate: "2026-07-01" });
  expect(withMembershipExpiry(values, changed, memberTypes).expiryDate).toBe(
    "2026-07-01",
  );
});
