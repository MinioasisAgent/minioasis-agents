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
 * for each table. A column that staff have not resized, or have reset, fits
 * its content and is not stored (brief 025, part 2, steps 1 to 3).
 */

/** The narrowest width of a column, in pixels. */
export const minColumnWidth = 40;

/** The widest width of a column that fits its content, in pixels (brief 025, step 1). */
export const maxFittedColumnWidth = 400;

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

/**
 * The width of a column that fits its content, from the width that its
 * widest content needs, padding included: whole pixels, rounded up so that
 * no text is cut by a fraction of a pixel, from 40 to 400 pixels (step 1).
 */
export function fittedColumnWidth(contentWidth: number): number {
  return Math.min(
    maxFittedColumnWidth,
    Math.max(minColumnWidth, Math.ceil(contentWidth)),
  );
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
 * a damaged value gives fitted widths instead of a broken table.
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

/**
 * The width that a column shows: the one that staff set, or else the width
 * that fits its content. Before the table has measured its content, a column
 * that staff have not resized has no width yet.
 */
export function shownColumnWidth(
  widths: ColumnWidths,
  fitted: ColumnWidths | undefined,
  key: string,
): number | undefined {
  return widths[key] ?? fitted?.[key];
}

/** The widths after staff set the column `key` to `width`. */
export function withColumnWidth(
  widths: ColumnWidths,
  key: string,
  width: number,
): ColumnWidths {
  return { ...widths, [key]: clampColumnWidth(width) };
}

/** The widths after staff reset the column `key`, which then fits its content again (brief 025, step 3). */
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
 * Keeps the widths of the table `table`. A table whose every column fits its
 * content leaves nothing behind. A browser that refuses storage keeps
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
