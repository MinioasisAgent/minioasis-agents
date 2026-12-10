import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { PatronGroup, PatronRecord, PatronType } from "./answers";
import { recordRows, type RecordRow } from "./display";

/**
 * What the patron's page shows (brief 003, part 2, step 8). While its three
 * calls run, it shows every label of the record with no value. Once they have
 * answered, a patron that Koha does not have is shown without "Try again";
 * every other failure of the record is shown with it. A list that could not
 * be loaded leaves its codes in place of the names.
 */
export type PatronPageState =
  | { kind: "loading"; rows: RecordRow[] }
  | { kind: "not-found"; failure: Failure }
  | { kind: "failed"; failure: Failure }
  | { kind: "loaded"; rows: RecordRow[] };

/** The labels of the record, in the order of `recordRows`. */
export const recordLabels = [
  "Card number",
  "First name",
  "Last name",
  "Chinese name",
  "Date enrolled",
  "Expiry date",
  "Patron type",
  "Group",
  "Gender",
  "IC",
  "Mobile",
  "Email",
  "Address",
  "Note",
];

export const loadingPatronPage: PatronPageState = {
  kind: "loading",
  rows: recordLabels.map((label) => ({ label, lines: [] })),
};

export function patronPageState(
  patron: Outcome<PatronRecord>,
  patronTypes: Outcome<PatronType[]>,
  groups: Outcome<PatronGroup[]>,
): PatronPageState {
  if (!patron.ok) {
    const { failure } = patron;
    return failure.kind === "problem" && failure.code === "patrons.not_found"
      ? { kind: "not-found", failure }
      : { kind: "failed", failure };
  }
  return {
    kind: "loaded",
    rows: recordRows(patron.data, {
      ...(patronTypes.ok ? { patronTypes: patronTypes.data } : {}),
      ...(groups.ok ? { groups: groups.data } : {}),
    }),
  };
}
