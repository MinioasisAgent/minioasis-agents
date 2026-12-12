import { describe, expect, test } from "vitest";
import { enrolmentFeeLine, formatCardNumber, formatFee } from "./display";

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
