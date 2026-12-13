import { describe, expect, test } from "vitest";
import { dash } from "@/patrons/display";
import { dateOfDateTime, dateTimeText } from "./dateTime";

/** Brief 027, part 2, step 2 and rule 4, and brief 034, part 2, step 6. */

describe("a date-time, in the library's time", () => {
  test("shows the date and time as the value writes them, whatever the offset", () => {
    expect(dateTimeText("2026-12-10T14:05:31+08:00")).toBe("2026-12-10 14:05");
    // Late in the evening in the library is the next day in UTC; the page
    // still shows the library's date.
    expect(dateTimeText("2026-12-10T23:59:59+08:00")).toBe("2026-12-10 23:59");
    expect(dateTimeText("2026-12-10T00:30:00-05:00")).toBe("2026-12-10 00:30");
    expect(dateOfDateTime("2026-12-10T23:59:59+08:00")).toBe("2026-12-10");
  });

  test("shows a dash when Koha holds no value", () => {
    expect(dateTimeText(null)).toBe(dash);
    expect(dateOfDateTime(null)).toBe(dash);
  });

  test("shows a value that is not a date-time as it is", () => {
    expect(dateTimeText("soon")).toBe("soon");
    expect(dateOfDateTime("soon")).toBe("soon");
  });
});
