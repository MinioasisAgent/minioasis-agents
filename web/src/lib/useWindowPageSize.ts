import { useEffectEvent, useLayoutEffect, type RefObject } from "react";
import { windowPageSize } from "./paging";

/**
 * Tells `onPageSize` how many rows of `rowHeight` pixels fit between the top
 * of the list, the element `list`, and the bottom of the window (FE-008). It
 * measures when the list opens, before the browser paints, again each time
 * the window's height changes, and again when `layout` changes, such as when
 * an advanced search's form takes the place of the simple field and moves
 * the list down. The page then decides whether the size changed. Without a
 * `rowHeight`, it measures nothing.
 */
export function useWindowPageSize(
  list: RefObject<HTMLElement | null>,
  rowHeight: number | undefined,
  onPageSize: (pageSize: number) => void,
  layout?: unknown,
): void {
  const report = useEffectEvent(onPageSize);

  useLayoutEffect(() => {
    let height: number | undefined;

    function measure() {
      const element = list.current;
      if (
        rowHeight === undefined ||
        element === null ||
        window.innerHeight === height
      ) {
        return;
      }
      height = window.innerHeight;
      const listTop = element.getBoundingClientRect().top + window.scrollY;
      report(windowPageSize(listTop, height, rowHeight));
    }

    measure();
    window.addEventListener("resize", measure);
    return () => {
      window.removeEventListener("resize", measure);
    };
  }, [list, rowHeight, layout]);
}
