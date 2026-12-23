import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { formListsState, type PatronDetailsValues } from "./addPatronForm";
import type { PatronRecord, PatronType } from "./answers";

/**
 * Filling the fields of the patron's page with the record (brief 009, part 2,
 * steps 2 and 3, which brief 017, part 2, steps 2 and 9, keep).
 */

/**
 * The form filled in with the patron's record (step 2). A field that Koha
 * holds no value for is empty. The patron type and the dates are not fields
 * (brief 028, part 2, step 6).
 */
export function formValuesOfRecord(record: PatronRecord): PatronDetailsValues {
  const text = (value: string | null | undefined) => value ?? "";

  return {
    firstName: text(record.firstName),
    lastName: text(record.lastName),
    chineseName: text(record.chineseName),
    gender: record.gender ?? "",
    idNumber: text(record.idNumber),
    mobile: text(record.mobile),
    email: text(record.email),
    addressLine1: text(record.addressLine1),
    addressLine2: text(record.addressLine2),
    city: text(record.city),
    state: text(record.state),
    postcode: text(record.postcode),
    country: text(record.country),
    note: text(record.note),
  };
}

/**
 * What the details of the patron's page show (brief 009, step 3, and brief
 * 017, step 9). The fields hold the record once it and the list of patron
 * types have arrived. A patron that Koha does not have is shown without "Try
 * again", as on the patron's page. Every other failure, of the record or of
 * the list, is shown with it. An empty list shows its message in place of
 * the fields, as on the add page.
 */
export type EditPageState =
  | { kind: "loading" }
  | { kind: "not-found"; failure: Failure }
  | { kind: "failed"; failure: Failure }
  | { kind: "empty"; message: string }
  | {
      kind: "ready";
      record: PatronRecord;
      patronTypes: PatronType[];
    };

export const loadingEditPage: EditPageState = { kind: "loading" };

export function editPageState(
  patron: Outcome<PatronRecord>,
  patronTypes: Outcome<PatronType[]>,
): EditPageState {
  if (!patron.ok) {
    const { failure } = patron;
    return failure.kind === "problem" && failure.code === "patrons.not_found"
      ? { kind: "not-found", failure }
      : { kind: "failed", failure };
  }
  const lists = formListsState(patronTypes);
  if (lists.kind !== "ready") {
    return lists;
  }
  return {
    kind: "ready",
    record: patron.data,
    patronTypes: lists.patronTypes,
  };
}

/**
 * What the edit title page passes to the title's page through the router's
 * navigation state, so that the panel "Changes saved" shows only after a save
 * (brief 014).
 */
interface ChangesSavedState {
  changesSaved: true;
}

export const changesSavedState: ChangesSavedState = { changesSaved: true };

/** Whether the page was reached from a successful save. */
export function readChangesSaved(state: unknown): boolean {
  return (
    typeof state === "object" &&
    state !== null &&
    (state as Partial<Record<string, unknown>>).changesSaved === true
  );
}
