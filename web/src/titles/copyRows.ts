import type { ListValue } from "@/catalogueLists/answers";
import { isEmptyCopyRow, rowsToSend, type CopyRow } from "./titleForm";

/**
 * The rows of the section "Copies" of the add title form (brief 019, part 2,
 * steps 1, 3, and 7): which rows staff may select and remove, and what a
 * change does to a row. Nothing here is sent to Koha.
 */

/** A row that is not saved has a tick box (step 3). */
export function isSelectable(row: CopyRow): boolean {
  return row.status.kind !== "saved";
}

/** The selected rows that can still be removed. A saved row is never among them. */
export function selectedRows(
  rows: readonly CopyRow[],
  selected: ReadonlySet<number>,
): CopyRow[] {
  return rows.filter((row) => isSelectable(row) && selected.has(row.key));
}

/** Whether the tick box in the heading is ticked: every row that is not saved is selected, and there is one. */
export function everyRowSelected(
  rows: readonly CopyRow[],
  selected: ReadonlySet<number>,
): boolean {
  const selectable = rows.filter(isSelectable);
  return (
    selectable.length > 0 && selectable.every((row) => selected.has(row.key))
  );
}

/** The tick box in the heading selects every row that is not saved, or, when they all are, none. */
export function toggleEveryRow(
  rows: readonly CopyRow[],
  selected: ReadonlySet<number>,
): Set<number> {
  return everyRowSelected(rows, selected)
    ? new Set()
    : new Set(rows.filter(isSelectable).map((row) => row.key));
}

export function toggleRow(
  selected: ReadonlySet<number>,
  key: number,
): Set<number> {
  const next = new Set(selected);
  if (next.has(key)) {
    next.delete(key);
  } else {
    next.add(key);
  }
  return next;
}

/** "Remove selected" takes the selected rows out of the form. A saved row stays. */
export function removeSelectedRows(
  rows: readonly CopyRow[],
  selected: ReadonlySet<number>,
): CopyRow[] {
  return rows.filter((row) => !isSelectable(row) || !selected.has(row.key));
}

/** The label of "Remove selected", with the number of selected rows once there is one. */
export function removeSelectedLabel(count: number): string {
  return count === 0 ? "Remove selected" : `Remove selected (${String(count)})`;
}

/** A change of one field of a copy row. */
export type CopyRowChange =
  | { part: "barcode" | "shelfMark" | "price"; value: string }
  | { part: "source"; value: ListValue | null };

/**
 * Changes the barcode, the shelf mark, the source, or the price of a row
 * that is not saved. A change of the barcode of a refused row takes away its
 * reason and its red background (step 7). A saved row is read-only.
 */
export function changeRow(
  rows: readonly CopyRow[],
  key: number,
  change: CopyRowChange,
): CopyRow[] {
  return rows.map((row) => {
    if (row.key !== key || row.status.kind === "saved") {
      return row;
    }
    return {
      ...row,
      [change.part]: change.value,
      status:
        change.part === "barcode" && row.status.kind === "refused"
          ? { kind: "not-sent" }
          : row.status,
    };
  });
}

/** The number in the heading "Copies ({N})": every row that is not empty, saved or not. */
export function copyCount(rows: readonly CopyRow[]): number {
  return rows.filter((row) => !isEmptyCopyRow(row)).length;
}

/** The numbers of the panel of step 7: the rows saved, and those plus the rows still to save. */
export function savedOfTotal(rows: readonly CopyRow[]): {
  saved: number;
  total: number;
} {
  const saved = rows.filter((row) => row.status.kind === "saved").length;
  return { saved, total: saved + rowsToSend(rows).length };
}

/**
 * Whether every copy that staff entered is saved, so that the title's page
 * opens (steps 6 and 7). An empty row is not a copy.
 */
export function everyCopySaved(rows: readonly CopyRow[]): boolean {
  return rowsToSend(rows).length === 0;
}

/** The first row that the last save refused, which takes the focus (step 7). */
export function firstRefusedRow(rows: readonly CopyRow[]): CopyRow | undefined {
  return rows.find((row) => row.status.kind === "refused");
}

/**
 * The source that a new row starts with: the source of the row above it, the
 * last row, because copies that are added together usually come from the
 * same place (brief 026, part 2, step 7).
 */
export function newRowSource(rows: readonly CopyRow[]): ListValue | null {
  return rows.at(-1)?.source ?? null;
}
