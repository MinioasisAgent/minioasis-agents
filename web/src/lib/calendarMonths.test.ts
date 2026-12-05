import { expect, test } from "vitest";
import { addCalendarMonths } from "./calendarMonths";

test.each([
  ["2026-12-04", 12, "2027-12-04"],
  ["2026-01-15", 1, "2026-02-15"],
  ["2026-11-30", 3, "2027-02-28"],
  ["2026-05-31", 120, "2036-05-31"],
  ["2026-12-31", 1, "2027-01-31"],
  ["2026-01-01", 0, "2026-01-01"],
])("%s plus %i months is %s", (date, months, expected) => {
  expect(addCalendarMonths(date, months)).toBe(expected);
});

test.each([
  ["2026-01-31", 1, "2026-02-28"],
  ["2026-03-31", 1, "2026-04-30"],
  ["2026-08-31", 6, "2027-02-28"],
  ["2026-10-31", 1, "2026-11-30"],
])(
  "%s plus %i months has no such day, so it is the last day of that month, %s",
  (date, months, expected) => {
    expect(addCalendarMonths(date, months)).toBe(expected);
  },
);

test.each([
  ["2028-01-31", 1, "2028-02-29"],
  ["2027-08-31", 6, "2028-02-29"],
  ["2024-02-29", 12, "2025-02-28"],
  ["2024-02-29", 48, "2028-02-29"],
  ["2000-01-31", 1, "2000-02-29"],
  ["2100-01-31", 1, "2100-02-28"],
])("leap years: %s plus %i months is %s", (date, months, expected) => {
  expect(addCalendarMonths(date, months)).toBe(expected);
});

test.each([
  ["", 12],
  ["2026-02-30", 12],
  ["2026-13-01", 1],
  ["2026-00-10", 1],
  ["04/12/2026", 1],
  [" 2026-12-04", 1],
  ["2026-12-04", 1.5],
  ["2026-12-04", Number.NaN],
])("%j plus %d months is no date", (date, months) => {
  expect(addCalendarMonths(date, months)).toBeNull();
});
