import { expect, test } from "vitest";
import type { Failure } from "@/api/failure";
import type { MemberType } from "@/members/answers";
import {
  addFields,
  emptyAddValues,
  fieldOfFailure,
  firstEmptyField,
  limitFields,
  limitsOf,
  limitValuesOf,
  newMemberTypeOf,
  shownAmount,
  shownCount,
} from "./memberTypes";

const threeBook: MemberType = {
  id: "3BOOKMEMBE",
  name: "3-book member",
  enrolmentFee: 10,
  membershipMonths: 12,
  bookLimit: 3,
  loanDays: 21,
  renewals: 0,
  renewalDays: 14,
  finePerDay: 0.5,
};

const notSetType: MemberType = {
  id: "M5",
  name: "5-book member",
  enrolmentFee: 20,
  membershipMonths: null,
  bookLimit: null,
  loanDays: null,
  renewals: null,
  renewalDays: null,
  finePerDay: null,
};

test.each([
  [0, "0.00"],
  [10, "10.00"],
  [0.5, "0.50"],
  [10.25, "10.25"],
  [9999.99, "9999.99"],
])("the amount %d is shown as %s", (value, shown) => {
  expect(shownAmount(value)).toBe(shown);
});

test("a value that Koha does not hold is shown as Not set", () => {
  expect(shownAmount(null)).toBe("Not set");
  expect(shownCount(null)).toBe("Not set");
});

test("a whole number is shown as it is, 0 included", () => {
  expect(shownCount(0)).toBe("0");
  expect(shownCount(21)).toBe("21");
});

test("the first empty field in the form's order is the one marked", () => {
  const values = {
    ...emptyAddValues(),
    name: "3-book member",
    bookLimit: "3",
    enrolmentFee: "10",
    loanDays: "21",
  };
  expect(firstEmptyField(addFields, values)).toBe("membershipMonths");
});

test("a form whose fields are all filled in has no empty field", () => {
  expect(firstEmptyField(limitFields, limitValuesOf(threeBook))).toBe(
    undefined,
  );
});

test("a field with white space only is not empty: the backend judges it", () => {
  const values = { ...limitValuesOf(threeBook) };
  expect(
    firstEmptyField(addFields, {
      ...emptyAddValues(),
      ...values,
      name: "   ",
      enrolmentFee: "0",
      membershipMonths: "12",
    }),
  ).toBe(undefined);
});

test("a number field that the browser does not read as a number has the value '', so it is empty", () => {
  // The browser gives a number input the value "" when its content is not a
  // number, such as "1e" or "abc".
  expect(
    firstEmptyField(limitFields, { ...limitValuesOf(threeBook), renewals: "" }),
  ).toBe("renewals");
});

const problem = (code: string | undefined, status = 400): Failure => ({
  kind: "problem",
  status,
  title: "A title",
  ...(code === undefined ? {} : { code }),
});

test.each([
  ["member_types.invalid_name", "name"],
  ["member_types.invalid_book_limit", "bookLimit"],
  ["member_types.invalid_enrolment_fee", "enrolmentFee"],
  ["member_types.invalid_membership_months", "membershipMonths"],
  ["member_types.invalid_loan_days", "loanDays"],
  ["member_types.invalid_renewals", "renewals"],
  ["member_types.invalid_renewal_days", "renewalDays"],
  ["member_types.invalid_fine_per_day", "finePerDay"],
])("in the Add form, %s names the field %s", (code, field) => {
  expect(fieldOfFailure(problem(code), addFields)).toBe(field);
});

test("in the Add form, the 409 member_types.name_taken names the name", () => {
  expect(
    fieldOfFailure(problem("member_types.name_taken", 409), addFields),
  ).toBe("name");
});

test.each([
  ["member_types.invalid_book_limit", "bookLimit"],
  ["member_types.invalid_loan_days", "loanDays"],
  ["member_types.invalid_renewals", "renewals"],
  ["member_types.invalid_renewal_days", "renewalDays"],
  ["member_types.invalid_fine_per_day", "finePerDay"],
])("in the Change form, %s names the field %s", (code, field) => {
  expect(fieldOfFailure(problem(code), limitFields)).toBe(field);
});

test.each([
  ["member_types.invalid_request", addFields],
  ["member_types.not_found", limitFields],
  ["toString", addFields],
  ["member_types.invalid_name", limitFields],
  ["member_types.invalid_enrolment_fee", limitFields],
  [undefined, addFields],
])("%s names no field of the form", (code, fields) => {
  expect(fieldOfFailure(problem(code), fields)).toBe(undefined);
});

test("a server failure and no answer name no field", () => {
  expect(fieldOfFailure({ kind: "internal", status: 503 }, addFields)).toBe(
    undefined,
  );
  expect(fieldOfFailure({ kind: "no-answer" }, limitFields)).toBe(undefined);
});

test("the Change form opens with the type's present limits", () => {
  expect(limitValuesOf(threeBook)).toEqual({
    bookLimit: "3",
    loanDays: "21",
    renewals: "0",
    renewalDays: "14",
    finePerDay: "0.5",
  });
});

test("a limit that is Not set is empty in the Change form", () => {
  expect(limitValuesOf(notSetType)).toEqual({
    bookLimit: "",
    loanDays: "",
    renewals: "",
    renewalDays: "",
    finePerDay: "",
  });
});

test("the Add form sends the name as typed and each number as a JSON number", () => {
  const body = newMemberTypeOf({
    name: "  3-book member  ",
    bookLimit: "3",
    enrolmentFee: "10.50",
    membershipMonths: "12",
    loanDays: "21",
    renewals: "0",
    renewalDays: "14",
    finePerDay: "1e-1",
  });
  expect(JSON.stringify(body)).toBe(
    '{"name":"  3-book member  ","bookLimit":3,"enrolmentFee":10.5,"membershipMonths":12,"loanDays":21,"renewals":0,"renewalDays":14,"finePerDay":0.1}',
  );
});

test("the Add form sends a value out of range as it is: the backend judges it", () => {
  const body = newMemberTypeOf({
    ...emptyAddValues(),
    name: "x",
    bookLimit: "0",
    enrolmentFee: "-0.01",
    membershipMonths: "1.5",
    loanDays: "400",
    renewals: "-1",
    renewalDays: "0",
    finePerDay: "1.005",
  });
  expect(body).toMatchObject({
    bookLimit: 0,
    enrolmentFee: -0.01,
    membershipMonths: 1.5,
    loanDays: 400,
    renewals: -1,
    renewalDays: 0,
    finePerDay: 1.005,
  });
});

test("the Change form sends exactly the five limits", () => {
  expect(
    JSON.stringify(
      limitsOf({
        bookLimit: "5",
        loanDays: "7",
        renewals: "2",
        renewalDays: "7",
        finePerDay: "0.25",
      }),
    ),
  ).toBe(
    '{"bookLimit":5,"loanDays":7,"renewals":2,"renewalDays":7,"finePerDay":0.25}',
  );
});
