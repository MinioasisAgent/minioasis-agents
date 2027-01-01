import { createElement, useEffect, type ReactNode } from "react";
import type { ResizableTable as RealTable } from "@/components/ResizableTable";

/**
 * Plain forms of the parts that need a browser, for the tests that use
 * `screen.ts`: a dialog, which Base UI draws in a portal, a table, which
 * measures its columns, and the page size, which the window gives.
 */

interface Parts {
  children?: ReactNode;
}

const inPlace =
  (name: string) =>
  ({ children }: Parts) =>
    createElement(name, null, children);

/** For `@/components/ui/dialog`. */
export const dialogParts = {
  Dialog: inPlace("dialog-root"),
  DialogContent: inPlace("dialog"),
  DialogHeader: inPlace("header"),
  DialogTitle: inPlace("h2"),
  DialogDescription: inPlace("p"),
  DialogFooter: inPlace("footer"),
  DialogClose: ({ children, disabled }: Parts & { disabled?: boolean }) =>
    createElement("button", { type: "button", disabled }, children),
};

/** For `@/components/ResizableTable`. */
export const tableParts = {
  ResizableTable: ({ columns, children }: Parameters<typeof RealTable>[0]) =>
    createElement(
      "table",
      null,
      createElement(
        "thead",
        null,
        columns.map(({ key, header }) => createElement("th", { key }, header)),
      ),
      children,
    ),
};

/** The page size of every list on a test's screen. */
export const screenPageSize = 20;

/** For `@/lib/useWindowPageSize`. */
export const pageSizeParts = {
  useWindowPageSize: (
    _list: unknown,
    _rowHeight: unknown,
    onPageSize: (size: number) => void,
  ) => {
    useEffect(() => {
      onPageSize(screenPageSize);
    }, []);
  },
};
