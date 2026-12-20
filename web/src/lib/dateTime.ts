import { dash } from "@/patrons/display";

/**
 * How a page shows a date-time that the backend sends with Koha's offset,
 * such as "2026-12-10T14:05:31+08:00" (brief 027, part 2, step 2, and brief
 * 034, part 2, step 6). The library's time is the time that the offset of
 * the value states, so the date and the time are taken as written and never
 * converted to the browser's time zone.
 */

// The date and the time as Koha writes them, before the seconds and the offset.
const dateTimeParts = /^(\d{4}-\d{2}-\d{2})T(\d{2}:\d{2})/;

/** A date-time as `YYYY-MM-DD HH:mm`, a dash when Koha holds none, or the value as it is when it is not a date-time. */
export function dateTimeText(value: string | null): string {
  if (value === null) {
    return dash;
  }
  const parts = dateTimeParts.exec(value);
  return parts === null ? value : parts.slice(1, 3).join(" ");
}

/** The date of a date-time, `YYYY-MM-DD`, as written in the value, or a dash when Koha holds none. */
export function dateOfDateTime(value: string | null): string {
  if (value === null) {
    return dash;
  }
  return dateTimeParts.exec(value)?.[1] ?? value;
}

/** The time of a date-time, `HH:mm`, as written in the value, or a dash when Koha holds none (brief 043, part 2, step 4). */
export function timeOfDateTime(value: string | null): string {
  if (value === null) {
    return dash;
  }
  return dateTimeParts.exec(value)?.[2] ?? value;
}
