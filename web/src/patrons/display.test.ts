import { describe, expect, test } from "vitest";
import {
  depositLine,
  enrolmentFeeLine,
  formatCardNumber,
  formatFee,
  sumOfAmounts,
} from "./display";

describe("formatCardNumber", () => {
  test.each([
    ["1", "0001"],
    ["123", "0123"],
    ["0123", "0123"],
    ["1234", "1234"],
    ["12345", "12345"],
  ])("shows %s as %s", (cardNumber, shown) => {
    expect(formatCardNumber(cardNumber)).toBe(shown);
  });

  test.each(["A12", "12-3", " 12", "１２"])(
    "shows %s, which is not digits only, unchanged",
    (cardNumber) => {
      expect(formatCardNumber(cardNumber)).toBe(cardNumber);
    },
  );
});

describe("the enrolment fee", () => {
  test.each([
    [0, "0.00"],
    [30, "30.00"],
    [10.5, "10.50"],
    [0.25, "0.25"],
  ])("shows %s as %s", (fee, shown) => {
    expect(formatFee(fee)).toBe(shown);
  });

  test("a payment that was recorded ends the line with recorded as paid", () => {
    expect(enrolmentFeeLine(30, "recorded")).toBe(
      "Enrolment fee: 30.00, recorded as paid",
    );
  });

  test("a patron type without a fee shows the fee alone", () => {
    expect(enrolmentFeeLine(0, "none")).toBe("Enrolment fee: 0.00");
  });

  test("a payment that was not confirmed shows the fee alone", () => {
    expect(enrolmentFeeLine(30, "not_confirmed")).toBe("Enrolment fee: 30.00");
  });
});

describe("sumOfAmounts", () => {
  test("adds and subtracts in cents, without floating-point error", () => {
    expect(sumOfAmounts(10.1, 0.2)).toBe(10.3);
    expect(sumOfAmounts(50, -12.35)).toBe(37.65);
    expect(sumOfAmounts(0.1, 0.2, 0.3)).toBe(0.6);
  });
});

describe("depositLine (brief 030, part 2, step 2)", () => {
  test("says that the deposit was collected", () => {
    expect(depositLine(50)).toBe("Deposit: 50.00, collected.");
  });

  test("says nothing of a deposit of 0", () => {
    expect(depositLine(0)).toBeUndefined();
  });
});
