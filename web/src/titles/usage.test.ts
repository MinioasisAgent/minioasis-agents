import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, test } from "vitest";
import {
  AvailableIcon,
  CheckOutIcon,
  DamagedIcon,
  InTransitIcon,
  LocalUseIcon,
  LostIcon,
  NotForLoanIcon,
  ReadyForPickupIcon,
  RecalledIcon,
  RestrictedIcon,
  WithdrawnIcon,
  type ColourIcon,
} from "@/components/ColourIcons";
import { iconHtml } from "@/test/iconHtml";
import { CopyStatus } from "./CopyListRow";
import {
  borrowerCell,
  copyStatusIcon,
  copyStatusText,
  lastCheckoutText,
} from "./usage";

/** Brief 027, part 2, and rule 4. */

describe("a copy's status (step 1)", () => {
  test("shows each of Koha's codes with the brief's word", () => {
    expect(
      [
        "available",
        "checked_out",
        "local_use",
        "in_transit",
        "lost",
        "withdrawn",
        "damaged",
        "not_for_loan",
        "on_hold",
        "recalled",
        "restricted",
      ].map((code) => copyStatusText([code])),
    ).toEqual([
      "Available",
      "Checked out",
      "Local use",
      "In transit",
      "Lost",
      "Withdrawn",
      "Damaged",
      "Not for loan",
      "Reserved",
      "Recalled",
      "Restricted",
    ]);
  });

  test("keeps Koha's order and joins the words with a comma", () => {
    expect(copyStatusText(["checked_out", "on_hold"])).toBe(
      "Checked out, Reserved",
    );
    expect(copyStatusText(["on_hold", "checked_out"])).toBe(
      "Reserved, Checked out",
    );
  });

  test("shows a code that the table does not name as Koha's code", () => {
    expect(copyStatusText(["in_repair", "lost"])).toBe("in_repair, Lost");
    expect(copyStatusText(["toString"])).toBe("toString");
  });
});

describe("the icon of a copy's status (brief 015, part 2, step 8)", () => {
  test.each([
    ["available", AvailableIcon],
    ["checked_out", CheckOutIcon],
    ["on_hold", ReadyForPickupIcon],
    ["lost", LostIcon],
    ["withdrawn", WithdrawnIcon],
    ["damaged", DamagedIcon],
    ["not_for_loan", NotForLoanIcon],
    ["local_use", LocalUseIcon],
    ["in_transit", InTransitIcon],
    ["recalled", RecalledIcon],
    ["restricted", RestrictedIcon],
  ])("%s has its own icon", (code, icon) => {
    expect(copyStatusIcon(code)).toBe(icon);
  });

  test("stands before each word of a copy with several statuses, and an unknown code has none", () => {
    const html = renderToStaticMarkup(
      createElement(CopyStatus, {
        status: ["checked_out", "in_repair", "on_hold"],
      }),
    );

    const icon = (each: ColourIcon, space = "") =>
      iconHtml(each, `mr-2 inline-block size-5 align-[-5px]${space}`);
    expect(html).toBe(
      `${icon(CheckOutIcon)}Checked out, in_repair, ${icon(ReadyForPickupIcon, " ml-2")}Reserved`,
    );
  });
});

test("the last checkout is its date, or Never", () => {
  expect(lastCheckoutText("2026-12-11")).toBe("2026-12-11");
  expect(lastCheckoutText(null)).toBe("Never");
});

describe("the borrower of a copy (step 4)", () => {
  test("is the patron as on Return books, with the card number of at least four digits, which opens the patron's page", () => {
    expect(
      borrowerCell({ id: "5", cardNumber: "123", name: "Ali bin Ahmad" }),
    ).toEqual({ link: "/patrons/5", text: "Ali bin Ahmad (0123)" });
    expect(borrowerCell({ id: "6", cardNumber: null, name: "Tan" })).toEqual({
      link: "/patrons/6",
      text: "Tan",
    });
  });

  test("is nothing for a copy that is not on loan, so that its cell stays empty", () => {
    expect(borrowerCell(null)).toBeUndefined();
  });
});
