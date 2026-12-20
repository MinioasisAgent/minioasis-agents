import type { Outcome } from "@/api/settle";
import { readItem, writeItem, type StorageSource } from "@/lib/browserStorage";
import type { PatronRecord } from "@/patrons/answers";
import type { EditPageState } from "@/patrons/editPatron";
import { patronSummary } from "@/patrons/patronPage";

/**
 * The patrons whose page staff opened last on this computer (brief 043,
 * part 2, step 6, and part 3, rule 2). The browser keeps them in
 * localStorage, as Koha's patron IDs only, never a name, card number, or
 * other personal data. Each patron's name and portrait come from the
 * backend when the home page shows them.
 */

/** The localStorage key of the list. */
export const recentPatronsKey = "minioasis.recentPatrons";

/** The list holds at most 6 IDs. */
export const recentPatronsMax = 6;

/** What the card says when it has no patron to show, also when the storage cannot be read. */
export const noRecentPatronsMessage = "Patrons you open will appear here.";

/** What an entry shows when its patron cannot be loaded for a reason other than 404. */
export const notAvailableText = "Not available";

export const localStorageSource: StorageSource = () => window.localStorage;

/**
 * The stored IDs, most recent first, or `undefined` when the storage cannot
 * be read. A value that is not a list of IDs counts as no list, so that a
 * damaged value gives the empty card rather than a broken page.
 */
export function readRecentPatrons(source: StorageSource): string[] | undefined {
  const stored = readItem(source, recentPatronsKey);
  if (stored === undefined) {
    return undefined;
  }
  if (stored === null) {
    return [];
  }
  let value: unknown;
  try {
    value = JSON.parse(stored);
  } catch {
    return [];
  }
  if (!Array.isArray(value)) {
    return [];
  }
  const ids = value.filter(
    (id): id is string => typeof id === "string" && id !== "",
  );
  return [...new Set(ids)].slice(0, recentPatronsMax);
}

/**
 * Puts `id` at the front of the list, when the patron's page has loaded: a
 * repeated ID moves to the front, and the list keeps at most 6 IDs. Nothing
 * happens when the storage cannot be read or written.
 */
export function rememberRecentPatron(source: StorageSource, id: string): void {
  const ids = readRecentPatrons(source);
  if (ids === undefined) {
    return;
  }
  const next = [id, ...ids.filter((each) => each !== id)].slice(
    0,
    recentPatronsMax,
  );
  writeItem(source, recentPatronsKey, JSON.stringify(next));
}

/**
 * What the patron's page does once it has loaded or failed: only a page that
 * loaded successfully puts its patron at the front of the list (part 3,
 * rule 2).
 */
export function rememberLoadedPatron(
  source: StorageSource,
  page: EditPageState,
): void {
  if (page.kind === "ready") {
    rememberRecentPatron(source, page.record.id);
  }
}

/** Removes `id` from the list, when the backend answers that its patron does not exist. */
export function forgetRecentPatron(source: StorageSource, id: string): void {
  const ids = readRecentPatrons(source);
  if (ids === undefined || !ids.includes(id)) {
    return;
  }
  writeItem(
    source,
    recentPatronsKey,
    JSON.stringify(ids.filter((each) => each !== id)),
  );
}

/**
 * What one entry of the card shows, after the answer to the read of its
 * patron:
 * - `patron`: the name and the card number, as staff see them.
 * - `gone`: the backend answered 404, so the entry leaves the list without a
 *   message.
 * - `unavailable`: any other failure; the entry shows "Not available".
 */
export type RecentPatronView =
  | { kind: "patron"; name: string; card: string }
  | { kind: "gone" }
  | { kind: "unavailable" };

export function recentPatronView(
  outcome: Outcome<PatronRecord>,
): RecentPatronView {
  if (outcome.ok) {
    // The name and the card number as the patron's page shows them; the
    // patron type is not shown, so no list of types is needed.
    const { name, card } = patronSummary(outcome.data, []);
    return { kind: "patron", name, card };
  }
  const { failure } = outcome;
  return failure.kind === "problem" && failure.status === 404
    ? { kind: "gone" }
    : { kind: "unavailable" };
}
