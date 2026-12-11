import { useEffectEvent, useLayoutEffect, type RefObject } from "react";
import { windowPageSize } from "./paging";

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
      report(windowPageSize(listTop, height, rowHeight));
    }

    measure();
    window.addEventListener("resize", measure);
    return () => {
      window.removeEventListener("resize", measure);
    };
  }, [list, rowHeight]);
}
