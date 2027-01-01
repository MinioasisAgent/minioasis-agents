import { api } from "@/api/api";
import { settle, type Outcome } from "@/api/settle";
import type {
  DepositsHeldPage,
  DepositsHeldSearch,
  MoneyPage,
  MoneySearch,
} from "./answers";

/** The two calls of the page "Money" (brief 061, part 3), through the one API client (FE-005). */

/** Reads the totals of a period and one page of its entries, newest first. */
export function searchMoney(
  search: MoneySearch,
  signal: AbortSignal,
): Promise<Outcome<MoneyPage>> {
  return settle(() =>
    api.POST("/api/v1/money/search", { body: search, signal }),
  );
}

/** Reads one page of the patrons who hold a deposit at the end of a day, the largest deposit first. */
export function searchDepositsHeld(
  search: DepositsHeldSearch,
  signal: AbortSignal,
): Promise<Outcome<DepositsHeldPage>> {
  return settle(() =>
    api.POST("/api/v1/money/deposits/search", { body: search, signal }),
  );
}
