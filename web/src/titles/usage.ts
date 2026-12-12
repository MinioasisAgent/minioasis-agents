import { dash } from "@/patrons/display";

/**
 * How the title's page and the titles list show a copy's status, the
 * checkouts, and the last change of a title (brief 027, part 2). The values
 * are the backend's; only the words and the layout are chosen here.
 */

/** The word that staff see for each of Koha's status codes (step 1). */
const statusWords: Readonly<Record<string, string>> = {
  available: "Available",
  checked_out: "Checked out",
  local_use: "Local use",
  in_transit: "In transit",
  lost: "Lost",
  withdrawn: "Withdrawn",
  damaged: "Damaged",
  not_for_loan: "Not for loan",
  // Minioasis calls a hold a reservation (brief 027, decision 2).
  on_hold: "Reserved",
  recalled: "Recalled",
  restricted: "Restricted",
};

/**
 * A copy's statuses in Koha's order, joined with ", ". A code that the table
 * does not name is shown as Koha's code.
 */
export function copyStatusText(status: readonly string[]): string {
  if (status.length === 0) {
    return dash;
  }
  return status
    .map((code) =>
      Object.hasOwn(statusWords, code) ? statusWords[code] : code,
    )
    .join(", ");
}

/** The date of the last checkout, `YYYY-MM-DD`, or "Never". */
export function lastCheckoutText(date: string | null): string {
  return date ?? "Never";
}

// The date and the time as Koha's timestamp writes them, before the seconds
// and the offset, such as "2026-12-10T14:05:31+08:00".
const timestampParts = /^(\d{4}-\d{2}-\d{2})T(\d{2}:\d{2})/;

/**
 * The title's last change, `YYYY-MM-DD HH:mm`, in the library's time (step 2
 * and rule 4). The library's time is the time that the offset of the value
 * states, so the date and the time are taken as written and never converted
 * to the browser's time zone.
 */
export function lastModifiedText(timestamp: string | null): string {
  if (timestamp === null) {
    return dash;
  }
  const parts = timestampParts.exec(timestamp);
  return parts === null ? timestamp : parts.slice(1, 3).join(" ");
}

/** The date of the title's last change, `YYYY-MM-DD`, as written in the value (step 3). */
export function lastModifiedDate(timestamp: string | null): string {
  if (timestamp === null) {
    return dash;
  }
  return timestampParts.exec(timestamp)?.[1] ?? timestamp;
}
