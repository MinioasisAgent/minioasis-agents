/**
 * The paging of a list that can grow (FE-008): the page size that fits the
 * window, and the lines that tell staff where they are. Presentation only:
 * the backend reads the page and counts the total.
 */

export const minPageSize = 3;
export const maxPageSize = 100;

/**
 * The number of rows of `rowHeight` pixels that fit between `rowsTop`, the
 * top of the first row, and `rowsBottom`, the lowest point that a row may
 * reach, at least 3 and at most 100.
 */
export function rowsThatFit(
  rowsTop: number,
  rowsBottom: number,
  rowHeight: number,
): number {
  const rows = Math.floor((rowsBottom - rowsTop) / rowHeight);
  return Math.min(maxPageSize, Math.max(minPageSize, rows));
}

/** The height of a table's heading row and its line (brief 015, part 2, step 2). */
export const headingRowHeight = 41;

/**
 * The space below the last row: the table's border, the gap, the paging line
 * with its buttons, and the page's bottom padding (73px), and room for the
 * sideways scroll bar that the table shows when staff make its columns wider
 * than its area (16px, FE-009), so that the paging line stays in the window.
 */
export const spaceBelowRows = 73 + 16;

/**
 * The page size of a list whose top, the top of its table, is `listTop`
 * pixels below the top of the page, in a window `windowHeight` pixels high,
 * for rows of `rowHeight` pixels (FE-008).
 */
export function windowPageSize(
  listTop: number,
  windowHeight: number,
  rowHeight: number,
): number {
  return rowsThatFit(
    listTop + headingRowHeight,
    windowHeight - spaceBelowRows,
    rowHeight,
  );
}

/** The number of pages that hold `total` rows; one page when there is no row. */
export function pageCount(total: number, pageSize: number): number {
  return Math.max(1, Math.ceil(total / pageSize));
}

const numberFormat = new Intl.NumberFormat("en-US");

/** A count as staff read it: 1284 is "1,284". */
export function formatCount(count: number): string {
  return numberFormat.format(count);
}

/**
 * One page of a list, as the backend answered it. Where Koha can count, the
 * answer holds the total; otherwise it says only whether more rows follow
 * (FE-008).
 */
export type ListPage = {
  /** The page number, counted from 1. */
  page: number;
  pageSize: number;
  /** The number of rows on this page. */
  rowCount: number;
} & (
  | {
      /** The number of all rows of the list. */
      total: number;
    }
  | {
      /** Whether at least one more row follows this page. */
      hasMore: boolean;
    }
);

/** The position of a row of the page in the whole list, from 1; `index` counts the rows of the page from 0. */
export function rowNumber(
  { page, pageSize }: Pick<ListPage, "page" | "pageSize">,
  index: number,
): number {
  return (page - 1) * pageSize + index + 1;
}

/**
 * The line below the list: "Showing 21 to 40 of 1,284. Page 2 of 65." A page
 * past the end, which holds no row, says only which page it is. A list
 * without a total shows only "Page 2".
 */
export function pagingLine(list: ListPage): string {
  if (!("total" in list)) {
    return `Page ${formatCount(list.page)}`;
  }
  const pages = formatCount(pageCount(list.total, list.pageSize));
  const where = `Page ${formatCount(list.page)} of ${pages}.`;
  if (list.rowCount === 0) {
    return where;
  }
  const from = rowNumber(list, 0);
  const to = from + list.rowCount - 1;
  return `Showing ${formatCount(from)} to ${formatCount(to)} of ${formatCount(list.total)}. ${where}`;
}

/** Whether "Previous" and "Next" lead to a page. */
export function pagingButtons(list: ListPage): {
  previous: boolean;
  next: boolean;
} {
  return {
    previous: list.page > 1,
    next:
      "total" in list
        ? list.page < pageCount(list.total, list.pageSize)
        : list.hasMore,
  };
}
