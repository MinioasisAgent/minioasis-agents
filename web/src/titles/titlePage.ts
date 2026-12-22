import { isServerFailureOrNoAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { Loaded } from "@/lib/load";
import { formatAmount } from "@/fines/fines";
import { formatCount } from "@/lib/paging";
import type { ListValue } from "@/catalogueLists/answers";
import { listValueLabel } from "@/catalogueLists/catalogueBox";
import { dash } from "@/patrons/display";
import type { AddedCopy, Copy, TitleRecord } from "./answers";
import { bindings } from "./titleForm";
import { dateTimeText } from "@/lib/dateTime";
import { lastCheckoutText } from "./usage";
import { titleFieldLabels } from "./labels";

/**
 * What the title's page shows (brief 013, part 2, steps 10 and 11). The page
 * loads the title and its copies with one call. After a copy is added, it
 * loads them again and keeps the last title on screen meanwhile, and also
 * when that load fails; the failure then shows under "Copies" with "Try
 * again". `last` is the title of the last load that succeeded.
 */
export type TitlePageView =
  | { kind: "not-found"; failure: Failure }
  | { kind: "failed"; failure: Failure }
  | {
      kind: "shown";
      /** Undefined while the first load runs: the labels show with no value. */
      title: TitleRecord | undefined;
      loading: boolean;
      reloadFailure?: Failure;
    };

export function titlePageView(
  state: Loaded<TitleRecord>,
  last: TitleRecord | undefined,
): TitlePageView {
  if (state.state !== "failed") {
    return {
      kind: "shown",
      title: state.data ?? last,
      loading: state.state === "loading",
    };
  }
  const { failure } = state;
  if (failure.kind === "problem" && failure.code === "titles.not_found") {
    return { kind: "not-found", failure };
  }
  return last === undefined
    ? { kind: "failed", failure }
    : { kind: "shown", title: last, loading: false, reloadFailure: failure };
}

/** One row of the title's fields: a label and its value. A value that Koha does not hold is a dash. */
export interface TitleRow {
  label: string;
  value: string;
}

export const titleLabels = [
  titleFieldLabels.title,
  titleFieldLabels.materialType,
  titleFieldLabels.isbn,
  // Brief 048, part 2, step 3.
  titleFieldLabels.issn,
  titleFieldLabels.classMark,
  titleFieldLabels.author,
  titleFieldLabels.publisher,
  // Brief 032, part 2, step 6.
  titleFieldLabels.series,
  titleFieldLabels.subject,
  titleFieldLabels.languages,
  titleFieldLabels.tags,
  titleFieldLabels.binding,
  // Brief 034, part 2, step 6.
  "Added",
  // Brief 027, part 2, step 2.
  "Last modified",
  "Checkouts",
  "Last checkout",
];

const shown = (value: string | null | undefined) =>
  value === null || value === undefined || value === "" ? dash : value;

/**
 * A list's value, or several joined with ", ", with "(not in the list)"
 * after a value that is not an entry of its list (brief 032, part 2, steps 6
 * and 7).
 */
export function listValuesText(values: readonly ListValue[]): string {
  return shown(values.map(listValueLabel).join(", "));
}

/** The name of a binding of rule 5, or the value as Koha holds it. */
function bindingName(binding: string | null): string {
  return bindings.find((entry) => entry.id === binding)?.name ?? shown(binding);
}

export function titleRows(title: TitleRecord | undefined): TitleRow[] {
  if (title === undefined) {
    return titleLabels.map((label) => ({ label, value: "" }));
  }
  const values = [
    shown(title.title),
    shown(title.materialType?.name),
    shown(title.isbn),
    shown(title.issn),
    shown(title.classMark),
    shown(title.author),
    listValuesText(title.publisher === null ? [] : [title.publisher]),
    listValuesText(title.series === null ? [] : [title.series]),
    shown(title.subject),
    shown(title.languages.map((language) => language.name).join(", ")),
    listValuesText(title.tags),
    bindingName(title.binding),
    shown(title.dateAdded),
    dateTimeText(title.lastModified),
    formatCount(title.checkoutCount),
    lastCheckoutText(title.lastCheckout),
  ];
  return titleLabels.map((label, index) => ({
    label,
    value: values[index] ?? dash,
  }));
}

/** A copy's source as the list "Copies" shows it. */
export function sourceCell(source: ListValue | null): string {
  return listValuesText(source === null ? [] : [source]);
}

/** A copy's barcode or shelf mark as the list "Copies" shows it. */
export function copyCell(value: Copy["barcode"]): string {
  return shown(value);
}

/** A copy's price as the list "Copies" shows it, with two decimals, or a dash when it has none (brief 031, part 2, step 1). */
export function priceCell(price: number | null): string {
  return price === null ? dash : formatAmount(price);
}

/** A copy's price in its edit row, or the empty string when it has none (brief 031, part 2, step 1). */
export function priceFieldValue(price: number | null): string {
  return price === null ? "" : formatAmount(price);
}

/** The text that follows a server failure or no usable answer to "Add copy" (step 10). */
export const copyMayHaveBeenAddedText =
  "The copy may have been added. If it is not in the list, choose Add copy again.";

/**
 * What the form "Add a copy" does after its answer (step 10). After a
 * success, the list reloads and the form empties. After a refusal, the form
 * keeps what staff typed. After a server failure or no usable answer, the
 * list also reloads, because Koha may hold the copy.
 */
export type AddCopyView =
  | { kind: "none" }
  | { kind: "added" }
  | { kind: "refused"; failure: Failure }
  | { kind: "unknown"; failure: Failure };

export function addCopyView(outcome: Outcome<AddedCopy>): AddCopyView {
  if (outcome.ok) {
    return { kind: "added" };
  }
  return isServerFailureOrNoAnswer(outcome.failure)
    ? { kind: "unknown", failure: outcome.failure }
    : { kind: "refused", failure: outcome.failure };
}

export function reloadsCopies(view: AddCopyView): boolean {
  return view.kind === "added" || view.kind === "unknown";
}
