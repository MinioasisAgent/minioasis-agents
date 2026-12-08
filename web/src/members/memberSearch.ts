import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { MemberSearchResult, MemberSummary } from "./answers";
import { dash, formatCardNumber } from "./display";

/**
 * What the find member page shows (brief 006, part 2). This is presentation
 * only: which members match, their order, the limit of 50, the member type
 * name, and whether a member has expired are all the backend's.
 */

export const emptySearchMessage =
  "Type a card number, name, IC, or mobile number.";

export const noMatchMessage = "No member matches this search.";

/** Whether the box holds nothing to search for, so that the page sends nothing (step 2). */
export function isEmptySearch(text: string): boolean {
  return text.trim() === "";
}

/** One row of the results table, with every value as staff see it. */
export interface ResultRow {
  id: string;
  cardNumber: string;
  name: string;
  chineseName: string;
  ic: string;
  mobile: string;
  memberType: string;
  expiryDate: string;
  expired: boolean;
}

/**
 * What the page shows below the box after a search:
 * - `empty-text`: the box was empty; nothing was sent (step 2).
 * - `invalid`: a 400 answer, shown below the box (step 6).
 * - `failed`: any other failure, shown with "Try again" (step 7).
 * - `found`: the rows, in the order of the answer, and the line about more
 *   matches when the answer holds fewer members than `total` (steps 3 to 5).
 */
export type SearchView =
  | { kind: "none" }
  | { kind: "empty-text" }
  | { kind: "invalid"; failure: Failure & { kind: "problem" } }
  | { kind: "failed"; failure: Failure }
  | { kind: "found"; rows: ResultRow[]; moreLine?: string };

export function searchView(outcome: Outcome<MemberSearchResult>): SearchView {
  if (!outcome.ok) {
    const { failure } = outcome;
    return failure.kind === "problem" && failure.status === 400
      ? { kind: "invalid", failure }
      : { kind: "failed", failure };
  }
  const { total, members } = outcome.data;
  return {
    kind: "found",
    rows: members.map(resultRow),
    ...(total > members.length
      ? {
          moreLine: `Showing the first ${String(members.length)} of ${String(total)} members. Type more to narrow the search.`,
        }
      : {}),
  };
}

function shown(value: string | null): string {
  return value === null || value === "" ? dash : value;
}

/** The first name, a space, and the last name; the one that Koha holds when it holds only one. */
export function fullName(member: MemberSummary): string {
  const parts = [member.firstName, member.lastName].filter(
    (part): part is string => part !== null && part !== "",
  );
  return parts.length > 0 ? parts.join(" ") : dash;
}

export function resultRow(member: MemberSummary): ResultRow {
  return {
    id: member.id,
    cardNumber:
      member.cardNumber === null || member.cardNumber === ""
        ? dash
        : formatCardNumber(member.cardNumber),
    name: fullName(member),
    chineseName: shown(member.chineseName),
    ic: shown(member.ic),
    mobile: shown(member.mobile),
    memberType: shown(member.memberTypeName),
    expiryDate: shown(member.expiryDate),
    expired: member.expired,
  };
}

/**
 * The last search, kept in memory only, so that Back from a member's page
 * shows the same text and result again (step 8), while the text stays out of
 * the address, the browser's history, and its storage. It belongs to one
 * history entry: a new visit to the page starts empty.
 */
export interface RememberedSearch {
  entry: string;
  text: string;
  view: SearchView;
}

let remembered: RememberedSearch | undefined;

export function rememberSearch(search: RememberedSearch): void {
  remembered = search;
}

/** The search to show again on the history entry `entry`, if the page showed one there. */
export function rememberedSearch(entry: string): RememberedSearch | undefined {
  return remembered?.entry === entry ? remembered : undefined;
}
