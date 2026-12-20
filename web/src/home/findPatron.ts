import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { PatronSearch, PatronSearchResult } from "@/patrons/answers";

/**
 * "Find a patron" on the home page (brief 047, part 2, steps 5 to 11): the
 * patron with the card number that staff type opens at once. Which patron
 * holds the card number is the backend's decision (decision 3); the frontend
 * checks only that the text is digits (FE-002).
 */

export const findPatronPlaceholder = "Card number";

export const findPatronHint = "Opens the patron's page.";

/** Step 7. */
export const notDigitsMessage = "Type the card number in digits only.";

/** Step 10. */
export const noPatronMessage = "No patron has this card number.";

/** The request for the patron whose card number is `cardNumber` (part 3). */
export function cardNumberSearch(cardNumber: string): PatronSearch {
  return { text: "", advanced: { cardNumber }, page: 1, pageSize: 1 };
}

/**
 * What one search answers:
 * - `found`: one patron has the card number; their page opens (rule 4).
 * - `no-patron`: no patron has it (rule 5).
 * - `failed`: the search failed or was refused (step 11).
 * - `left`: staff left the home page before the answer, which opens
 *   nothing (rule 6).
 */
export type FindPatronAnswer =
  | { kind: "found"; patronId: string }
  | { kind: "no-patron" }
  | { kind: "failed"; failure: Failure }
  | { kind: "left" };

/**
 * What one press of Enter does:
 * - `ignored`: a search still runs, so nothing is sent (rule 6).
 * - `empty`: the field is empty or holds only white space, so nothing is
 *   sent and nothing is shown (brief 043, part 3, rule 3).
 * - `not-digits`: the text is not digits only, so nothing is sent (rule 3).
 * - `sent`: the search was sent; `answer` says what follows.
 */
export type FindPatronPress =
  | { kind: "ignored" }
  | { kind: "empty" }
  | { kind: "not-digits" }
  | { kind: "sent"; answer: Promise<FindPatronAnswer> };

/** The answer to a search, or `left` when `signal` was aborted before it arrived. */
function findPatronAnswer(
  outcome: Outcome<PatronSearchResult>,
  signal: AbortSignal,
): FindPatronAnswer {
  if (signal.aborted) {
    return { kind: "left" };
  }
  if (!outcome.ok) {
    return { kind: "failed", failure: outcome.failure };
  }
  const { total, patrons } = outcome.data;
  const patron = total === 1 ? patrons[0] : undefined;
  return patron === undefined
    ? { kind: "no-patron" }
    : { kind: "found", patronId: patron.id };
}

/**
 * Sends searches one at a time. The decision is made at once, at the press,
 * so that a second Enter before the answer arrives sends nothing (rule 6).
 * `signal` is aborted when staff leave the home page: the request stops, and
 * its answer is `left`. The digits are sent as staff typed them, without the
 * white space around them; the backend ignores leading zeros (step 9).
 */
export function createPatronFinder(
  search: (
    request: PatronSearch,
    signal: AbortSignal,
  ) => Promise<Outcome<PatronSearchResult>>,
): (text: string, signal: AbortSignal) => FindPatronPress {
  let running = false;
  return (text, signal) => {
    if (running) {
      return { kind: "ignored" };
    }
    const cardNumber = text.trim();
    if (cardNumber === "") {
      return { kind: "empty" };
    }
    if (!/^[0-9]+$/.test(cardNumber)) {
      return { kind: "not-digits" };
    }
    running = true;
    // settle() turns every failure into an outcome, so the answer always arrives.
    const answer = search(cardNumberSearch(cardNumber), signal).then(
      (outcome) => {
        running = false;
        return findPatronAnswer(outcome, signal);
      },
    );
    return { kind: "sent", answer };
  };
}
