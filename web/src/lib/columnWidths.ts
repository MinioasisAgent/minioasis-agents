import {
  readItem,
  removeItem,
  writeItem,
  type StorageSource,
} from "./browserStorage";

/**
 * The widths of a table's columns, which staff set by dragging the handle on
 * a column header's right border (FE-009, brief 020, part 2, steps 9 to 11).
 * The browser keeps the widths that staff set, in localStorage, under one key
 * for each table. A column that staff have not resized, or have reset, has
 * its normal width and is not stored.
 */

/** The narrowest width of a column, in pixels. */
export const minColumnWidth = 40;

/** The widths that staff set, in whole pixels, by the column's key. */
export type ColumnWidths = Readonly<Record<string, number>>;

/** The localStorage key of the table named `table`. */
export function columnWidthsKey(table: string): string {
  return `minioasis.columnWidths.${table}`;
}

/** A width of at least 40 pixels, in whole pixels. */
export function clampColumnWidth(width: number): number {
  return Math.max(minColumnWidth, Math.round(width));
}

/** The width while staff drag a handle that started at `startX`, on a column `startWidth` wide. */
export function columnWidthAfterDrag(
  startWidth: number,
  startX: number,
  x: number,
): number {
  return clampColumnWidth(startWidth + x - startX);
}

/**
 * The widths that the stored text holds. Text that is not a JSON object, and
 * any entry that is not a positive number, count as no stored width, so that
 * a damaged value gives the normal widths instead of a broken table.
 */
export function parseColumnWidths(
  stored: string | null | undefined,
): ColumnWidths {
  if (stored === null || stored === undefined) {
    return {};
  }
  let parsed: unknown;
  try {
    parsed = JSON.parse(stored);
  } catch {
    return {};
  }
  if (typeof parsed !== "object" || parsed === null || Array.isArray(parsed)) {
    return {};
  }
  const widths: Record<string, number> = {};
  for (const [key, value] of Object.entries(parsed)) {
    if (typeof value === "number" && Number.isFinite(value) && value > 0) {
      widths[key] = clampColumnWidth(value);
    }
  }
  return widths;
}

/** The width that a column shows: the stored one, or its normal width. */
export function shownColumnWidth(
  widths: ColumnWidths,
  key: string,
  normalWidth: number,
): number {
  return widths[key] ?? normalWidth;
}

/** The widths after staff set the column `key` to `width`. */
export function withColumnWidth(
  widths: ColumnWidths,
  key: string,
  width: number,
): ColumnWidths {
  return { ...widths, [key]: clampColumnWidth(width) };
}

/** The widths after staff reset the column `key` to its normal width (step 10). */
export function withoutColumnWidth(
  widths: ColumnWidths,
  key: string,
): ColumnWidths {
  return Object.fromEntries(
    Object.entries(widths).filter(([column]) => column !== key),
  );
}

/** The widths that the browser keeps for the table `table`. */
export function loadColumnWidths(
  source: StorageSource,
  table: string,
): ColumnWidths {
  return parseColumnWidths(readItem(source, columnWidthsKey(table)));
}

/**
 * Keeps the widths of the table `table`. A table whose every column has its
 * normal width leaves nothing behind. A browser that refuses storage keeps
 * the widths until the page is reloaded.
 */
export function storeColumnWidths(
  source: StorageSource,
  table: string,
  widths: ColumnWidths,
): void {
  const key = columnWidthsKey(table);
  if (Object.keys(widths).length === 0) {
    removeItem(source, key);
  } else {
    writeItem(source, key, JSON.stringify(widths));
  }
}
