import { useEffectEvent, useLayoutEffect, type RefObject } from "react";
import { rowsThatFit } from "./paging";

/** The height of a table's heading row and its line (brief 015, part 2, step 2). */
const headingRowHeight = 41;

/**
 * The space below the last row: the table's border, the gap, the paging line
 * with its buttons, and the page's bottom padding.
 */
const spaceBelowRows = 73;

/**
 * Tells `onPageSize` how many rows of `rowHeight` pixels fit between the top
 * of the list, the element `list`, and the bottom of the window (FE-008). It
 * measures when the list opens, before the browser paints, and again each
 * time the window's height changes. The page then decides whether the size
 * changed.
 */
export function useWindowPageSize(
  list: RefObject<HTMLElement | null>,
  rowHeight: number,
  onPageSize: (pageSize: number) => void,
): void {
  const report = useEffectEvent(onPageSize);

  useLayoutEffect(() => {
    let height: number | undefined;

    function measure() {
      const element = list.current;
      if (element === null || window.innerHeight === height) {
        return;
      }
      height = window.innerHeight;
      const listTop = element.getBoundingClientRect().top + window.scrollY;
      report(
        rowsThatFit(
          listTop + headingRowHeight,
          height - spaceBelowRows,
          rowHeight,
        ),
      );
    }

    measure();
    window.addEventListener("resize", measure);
    return () => {
      window.removeEventListener("resize", measure);
    };
  }, [list, rowHeight]);
}
