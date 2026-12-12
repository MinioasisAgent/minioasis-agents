/**
 * The width of the sidebar and whether it is closed (brief 015, part 2,
 * step 1). The browser keeps both in localStorage, as it keeps the theme.
 */

/** The key in localStorage that keeps the sidebar's width, in pixels. */
export const sidebarWidthKey = "minioasis.sidebarWidth";
/** The key in localStorage that keeps whether the sidebar is closed: "true" or "false". */
export const sidebarClosedKey = "minioasis.sidebarClosed";

export const defaultSidebarWidth = 248;
export const minSidebarWidth = 180;
export const maxSidebarWidth = 400;
/** How far one press of an arrow key moves the sidebar's edge. */
export const sidebarKeyStep = 16;

/** A width within the limits, in whole pixels. */
export function clampSidebarWidth(width: number): number {
  return Math.min(
    maxSidebarWidth,
    Math.max(minSidebarWidth, Math.round(width)),
  );
}

/** The stored width, within the limits, or the default width when none is stored or it is not a number. */
export function storedSidebarWidth(stored: string | null | undefined): number {
  if (stored === null || stored === undefined || !/^\d{1,4}$/.test(stored)) {
    return defaultSidebarWidth;
  }
  return clampSidebarWidth(Number(stored));
}

/** Whether the stored state says that the sidebar is closed. Anything else leaves it open. */
export function storedSidebarClosed(
  stored: string | null | undefined,
): boolean {
  return stored === "true";
}

/** The width while staff drag the edge that started at `startX` with the width `startWidth`. */
export function widthAfterDrag(
  startWidth: number,
  startX: number,
  x: number,
): number {
  return clampSidebarWidth(startWidth + x - startX);
}

/** The width after a key press on the edge, or `undefined` for a key that does not resize. */
export function widthAfterKey(width: number, key: string): number | undefined {
  switch (key) {
    case "ArrowLeft":
      return clampSidebarWidth(width - sidebarKeyStep);
    case "ArrowRight":
      return clampSidebarWidth(width + sidebarKeyStep);
    case "Home":
      return minSidebarWidth;
    case "End":
      return maxSidebarWidth;
    default:
      return undefined;
  }
}
