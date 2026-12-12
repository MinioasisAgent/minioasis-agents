import type { PatronState, PatronStatus } from "./answers";
import { dash, formatFee } from "./display";

/**
 * How a patron's status is shown (brief 030, part 2, steps 5 and 6). This is
 * presentation only: the state, the reason, and the amounts are the
 * backend's (rule 2).
 */

/** "Active", "Suspended", or "Terminated", as the Patrons list shows it (step 6). */
export function stateLabel(state: PatronState): string {
  switch (state) {
    case "active":
      return "Active";
    case "suspended":
      return "Suspended";
    case "terminated":
      return "Terminated";
  }
}

/** The text of the row "Status" of the patron's page (step 5). */
export function statusText(status: PatronStatus): string {
  switch (status.state) {
    case "active":
      return "Active";
    case "suspended":
      return status.suspendedBecause === "owes"
        ? `Suspended: owes ${formatFee(status.owed)}, deposit ${formatFee(status.deposit)}`
        : "Suspended: membership expired";
    case "terminated": {
      const reason =
        status.terminationReason === "rules_broken"
          ? "rules broken"
          : "deposit withdrawn";
      return `Terminated on ${status.terminatedOn ?? dash}: ${reason}`;
    }
  }
}
