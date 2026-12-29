import type { MouseEvent } from "react";

/**
 * Gives a cut text a tooltip with the whole text, as staff point at it
 * (brief 020, part 2, step 9, and brief 010, part 2, step 4). A table or a
 * list of cards uses it as its `onMouseOver`. It looks at the element under
 * the pointer and its parents, up to the table's cell or the list, and only
 * at elements whose own box cuts their text.
 * An inline element has no box of its own, so its block or cell answers.
 */
export function showCutText(event: MouseEvent<HTMLElement>) {
  // React also passes on the events of a dialog that a cell or a card opens, such
  // as an enlarged photo, although the dialog is outside the list in the page.
  const { target } = event;
  if (!(target instanceof Node) || !event.currentTarget.contains(target)) {
    return;
  }
  let element = target instanceof HTMLElement ? target : null;
  while (element !== null && element !== event.currentTarget) {
    const ownTitle =
      element.hasAttribute("title") && !("cutText" in element.dataset);
    if (!ownTitle && element.clientWidth > 0) {
      if (isCut(element)) {
        element.title = element.textContent.trim();
        element.dataset.cutText = "";
      } else if ("cutText" in element.dataset) {
        element.removeAttribute("title");
        delete element.dataset.cutText;
      }
    }
    if (element instanceof HTMLTableCellElement) {
      return;
    }
    element = element.parentElement;
  }
}

/**
 * Whether the element's own box is narrower than its text or, where a class
 * such as `line-clamp-6` limits the lines of a wrapped text, lower than it.
 */
function isCut(element: HTMLElement): boolean {
  return (
    element.scrollWidth > element.clientWidth ||
    (getComputedStyle(element).webkitLineClamp !== "none" &&
      element.scrollHeight > element.clientHeight)
  );
}
