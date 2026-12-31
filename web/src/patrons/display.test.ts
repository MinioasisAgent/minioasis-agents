import { describe, expect, test } from "vitest";
import {
  dash,
  depositLine,
  depositNotCollectedWarning,
  depositNotHandedBackWarning,
  enrolmentFeeLine,
  formatCardNumber,
  formatFee,
  patronLink,
  patronText,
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

describe("a patron in returns, the history, and the home cards (brief 049, step 1 and rule 5)", () => {
  test.each([
    [{ cardNumber: "123", name: "Mei Ling Tan" }, "Mei Ling Tan (0123)"],
    [{ cardNumber: "12345", name: " Ah Kow Lim " }, "Ah Kow Lim (12345)"],
    [{ cardNumber: "A-12", name: "Tan" }, "Tan (A-12)"],
    [{ cardNumber: null, name: "Tan" }, "Tan"],
    [{ cardNumber: "", name: "Tan" }, "Tan"],
    [{ cardNumber: "9", name: null }, "0009"],
    [{ cardNumber: "9", name: " " }, "0009"],
    [{ cardNumber: null, name: null }, dash],
    [{ cardNumber: "", name: "" }, dash],
    [null, dash],
  ])("%j is written %j", (patron, text) => {
    expect(patronText(patron)).toBe(text);
  });

  test("the patron opens the patron's page, and a dash is not a link", () => {
    expect(
      patronLink({ id: "51", cardNumber: "123", name: "Mei Ling Tan" }),
    ).toEqual({ link: "/patrons/51", text: "Mei Ling Tan (0123)" });
    expect(patronLink({ id: "7", cardNumber: "9", name: null })).toEqual({
      link: "/patrons/7",
      text: "0009",
    });
    expect(patronLink({ id: "7", cardNumber: null, name: null })).toEqual({
      link: undefined,
      text: dash,
    });
    expect(patronLink(null)).toEqual({ link: undefined, text: dash });
  });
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

  test("a fee of 0 is not recorded as paid when the payment was for the deposit alone (brief 060, rule 2)", () => {
    expect(enrolmentFeeLine(0, "recorded")).toBe("Enrolment fee: 0.00");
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

test("the two texts of brief 060, part 5, for a deposit that could not be recorded", () => {
  expect(depositNotCollectedWarning).toBe(
    "The deposit could not be recorded. On the Fines tab, press Pay for what is owed, then Collect if the tab still shows it.",
  );
  expect(depositNotHandedBackWarning).toBe(
    "The deposit could not be recorded. Open the Fines tab. If it shows Finish, press Finish; if it shows Hand back, press Hand back.",
  );
});

describe("depositLine (brief 030, part 2, step 2)", () => {
  test("says that the deposit was collected", () => {
    expect(depositLine(50)).toBe("Deposit: 50.00, collected.");
  });

  test("says nothing of a deposit of 0", () => {
    expect(depositLine(0)).toBeUndefined();
  });
});
