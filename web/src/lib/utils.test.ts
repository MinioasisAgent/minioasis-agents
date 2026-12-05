import { expect, test } from "vitest";
import { cn } from "./utils";

test("keeps a text size of the design beside a text colour", () => {
  expect(cn("text-label text-foreground")).toBe("text-label text-foreground");
  expect(cn("text-label", "text-primary-foreground")).toBe(
    "text-label text-primary-foreground",
  );
});

test("lets a later text size of the design win over an earlier one", () => {
  expect(cn("text-label", "text-body")).toBe("text-body");
  expect(cn("text-body text-small")).toBe("text-small");
});

test("lets a later text colour win over an earlier one", () => {
  expect(cn("text-foreground", "text-destructive")).toBe("text-destructive");
});
