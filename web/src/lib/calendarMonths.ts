/**
 * A date plus a number of calendar months (brief 004, part 2, step 10): the
 * same day of the month that many months later, or the last day of that
 * month when it has no such day. 2026-01-31 plus one month is 2026-02-28.
 *
 * Dates are written as `YYYY-MM-DD`, the value of an HTML date input, and are
 * calculated as calendar dates, so no time zone takes part.
 *
 * Returns null when the date is not a calendar date written that way, or the
 * number of months is not a whole number.
 */
export function addCalendarMonths(date: string, months: number): string | null {
  const match = /^(\d{4,})-(\d{2})-(\d{2})$/.exec(date);
  if (match === null || !Number.isSafeInteger(months)) {
    return null;
  }

  const year = Number(match[1]);
  const month = Number(match[2]);
  const day = Number(match[3]);
  if (month < 1 || month > 12 || day < 1 || day > daysInMonth(year, month)) {
    return null;
  }

  // Months counted from year 0, with January as 0.
  const total = year * 12 + (month - 1) + months;
  const nextYear = Math.floor(total / 12);
  const nextMonth = total - nextYear * 12 + 1;
  if (nextYear < 0) {
    return null;
  }
  const nextDay = Math.min(day, daysInMonth(nextYear, nextMonth));

  return `${String(nextYear).padStart(4, "0")}-${twoDigits(nextMonth)}-${twoDigits(nextDay)}`;
}

function daysInMonth(year: number, month: number): number {
  if (month === 2) {
    return isLeapYear(year) ? 29 : 28;
  }
  return [4, 6, 9, 11].includes(month) ? 30 : 31;
}

function isLeapYear(year: number): boolean {
  return (year % 4 === 0 && year % 100 !== 0) || year % 400 === 0;
}

function twoDigits(value: number): string {
  return String(value).padStart(2, "0");
}
