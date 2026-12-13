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
