import { expect, test } from "vitest";
import { chooseInitialTheme } from "./theme";

test("the stored choice wins over the system's preference", () => {
  expect(chooseInitialTheme("light", true)).toBe("light");
  expect(chooseInitialTheme("dark", false)).toBe("dark");
});

test.each([null, undefined, "", "blue"])(
  "without a valid stored choice (%s), the system's preference decides",
  (stored) => {
    expect(chooseInitialTheme(stored, true)).toBe("dark");
    expect(chooseInitialTheme(stored, false)).toBe("light");
  },
);
