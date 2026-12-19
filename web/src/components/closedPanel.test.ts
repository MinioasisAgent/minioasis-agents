import { expect, test } from "vitest";
import { panelShows } from "./closedPanel";

test("the cross hides the panel, and a new message shows it again, even with the same text (brief 040, steps 2 and 5)", () => {
  const first = { kind: "refused", title: "Not for loan" };
  const repeated = { kind: "refused", title: "Not for loan" };

  expect(panelShows(undefined, first)).toBe(true);

  const closed = { message: first };
  expect(panelShows(closed, first)).toBe(false);
  expect(panelShows(closed, repeated)).toBe(true);
});

test("a panel whose message is a text shows again when the text changes", () => {
  const closed = { message: "The patron owes 2.00." };

  expect(panelShows(closed, "The patron owes 2.00.")).toBe(false);
  expect(panelShows(closed, "The patron owes 3.50.")).toBe(true);
});

test("a panel without a message stays closed until the page draws it anew", () => {
  expect(panelShows({ message: undefined }, undefined)).toBe(false);
});
