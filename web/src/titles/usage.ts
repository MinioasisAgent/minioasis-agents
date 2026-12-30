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
import type { LinkCell } from "@/lib/links";
import { dash, patronLink } from "@/patrons/display";
import type { Copy } from "./answers";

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

const statusIcons: Readonly<Record<string, ColourIcon>> = {
  available: AvailableIcon,
  checked_out: CheckOutIcon,
  local_use: LocalUseIcon,
  in_transit: InTransitIcon,
  lost: LostIcon,
  withdrawn: WithdrawnIcon,
  damaged: DamagedIcon,
  not_for_loan: NotForLoanIcon,
  on_hold: ReadyForPickupIcon,
  recalled: RecalledIcon,
  restricted: RestrictedIcon,
};

/** The icon of a status code, or undefined for a code that Minioasis does not know (brief 015, part 2, step 8). */
export function copyStatusIcon(code: string): ColourIcon | undefined {
  return Object.hasOwn(statusIcons, code) ? statusIcons[code] : undefined;
}

/**
 * The borrower of a copy on loan, written and linked as "Return books" writes
 * a patron (brief 027, part 2, step 4; brief 049), or nothing for a copy that
 * is not on loan, whose cell stays empty.
 */
export function borrowerCell(borrower: Copy["borrower"]): LinkCell | undefined {
  return borrower === null ? undefined : patronLink(borrower);
}

/** The date of the last checkout, `YYYY-MM-DD`, or "Never". */
export function lastCheckoutText(date: string | null): string {
  return date ?? "Never";
}
