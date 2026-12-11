import {
  useRef,
  useState,
  type ComponentProps,
  type MouseEvent,
  type PointerEvent,
  type ReactNode,
} from "react";
import {
  columnWidthAfterDrag,
  loadColumnWidths,
  shownColumnWidth,
  storeColumnWidths,
  withColumnWidth,
  withoutColumnWidth,
  type ColumnWidths,
} from "@/lib/columnWidths";
import { TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { cn } from "@/lib/utils";

/** One column of a `ResizableTable`. */
export interface TableColumn {
  /** The column's name in the stored widths. It never changes. */
  key: string;
  /** What the header cell shows. */
  header: ReactNode;
  /** The normal width, in pixels, padding included. */
  width: number;
  /** Classes of the header cell, such as `text-right`. */
  className?: string;
}

const storage = () => window.localStorage;

/**
 * The one table of Minioasis whose columns staff resize (FE-009, brief 020,
 * part 2, steps 9 to 12). The table names its columns, and the body rows are
 * its children:
 *
 * - Each column header has a handle on its right border. Dragging it changes
 *   that column's width only, down to 40 pixels; double-clicking it returns
 *   the column to its normal width.
 * - The table is as wide as its columns. When that is wider than the space
 *   it has, it scrolls sideways.
 * - The rows keep their height: a cell's text that no longer fits is cut
 *   with "…", and pointing at a cut text shows it whole. A cell with two
 *   lines gives each line the class `truncate`.
 * - The browser keeps the widths under the key `storageKey`, one per table.
 *
 * `framed` draws the table in its own bordered card; a table inside a
 * bordered section leaves it out.
 */
export function ResizableTable({
  storageKey,
  columns,
  framed = true,
  className,
  children,
  ...props
}: Omit<ComponentProps<"table">, "style"> & {
  storageKey: string;
  columns: readonly TableColumn[];
  framed?: boolean;
}) {
  const [widths, setWidths] = useState<ColumnWidths>(() =>
    loadColumnWidths(storage, storageKey),
  );
  const shown = columns.map((column) =>
    shownColumnWidth(widths, column.key, column.width),
  );
  const tableWidth = shown.reduce((sum, width) => sum + width, 0);

  function store(next: ColumnWidths) {
    setWidths(next);
    storeColumnWidths(storage, storageKey, next);
  }

  return (
    <div
      data-slot="table-container"
      className={cn(
        "relative w-fit max-w-full overflow-x-auto",
        framed && "rounded-xl border border-border bg-card shadow-xs",
      )}
    >
      <table
        data-slot="table"
        className={cn("table-fixed text-body", className)}
        style={{ width: tableWidth }}
        onMouseOver={showCutText}
        {...props}
      >
        <colgroup>
          {columns.map((column, index) => (
            <col key={column.key} style={{ width: shown[index] }} />
          ))}
        </colgroup>
        <TableHeader>
          <TableRow className="hover:bg-transparent">
            {columns.map((column, index) => (
              <TableHead
                key={column.key}
                className={cn("relative", column.className)}
              >
                {column.header}
                <ColumnHandle
                  width={shown[index] ?? column.width}
                  onResize={(width) => {
                    setWidths(withColumnWidth(widths, column.key, width));
                  }}
                  onResizeEnd={(width) => {
                    store(withColumnWidth(widths, column.key, width));
                  }}
                  onReset={() => {
                    store(withoutColumnWidth(widths, column.key));
                  }}
                />
              </TableHead>
            ))}
          </TableRow>
        </TableHeader>
        {children}
      </table>
    </div>
  );
}

/**
 * The handle on a header's right border. It is for the pointer only: resizing
 * a column with the keyboard is out of scope (brief 020, part 4), so the
 * handle is hidden from assistive technology.
 */
function ColumnHandle({
  width,
  onResize,
  onResizeEnd,
  onReset,
}: {
  width: number;
  onResize: (width: number) => void;
  onResizeEnd: (width: number) => void;
  onReset: () => void;
}) {
  // Where the drag started, while staff drag.
  const drag = useRef<{ x: number; width: number } | undefined>(undefined);
  // The width during the drag, which is stored when it ends. It stays
  // undefined until the pointer moves, so that a click stores nothing.
  const dragged = useRef<number | undefined>(undefined);

  function start(event: PointerEvent<HTMLDivElement>) {
    if (event.button !== 0) {
      return;
    }
    // No text is selected while staff drag.
    event.preventDefault();
    event.currentTarget.setPointerCapture(event.pointerId);
    drag.current = { x: event.clientX, width };
    dragged.current = undefined;
  }

  function move(event: PointerEvent<HTMLDivElement>) {
    if (drag.current === undefined) {
      return;
    }
    dragged.current = columnWidthAfterDrag(
      drag.current.width,
      drag.current.x,
      event.clientX,
    );
    onResize(dragged.current);
  }

  function end() {
    if (drag.current === undefined) {
      return;
    }
    drag.current = undefined;
    if (dragged.current !== undefined) {
      onResizeEnd(dragged.current);
    }
  }

  return (
    <div
      aria-hidden="true"
      data-slot="column-handle"
      onPointerDown={start}
      onPointerMove={move}
      onPointerUp={end}
      onPointerCancel={end}
      onDoubleClick={onReset}
      className="absolute top-0 right-0 z-10 flex h-full w-2 cursor-col-resize touch-none justify-end select-none hover:bg-brand/30"
    >
      <span className="h-full w-px bg-border" />
    </div>
  );
}

/**
 * Gives a cut text a tooltip with the whole text, as staff point at it
 * (step 9). It looks at the element under the pointer and its parents up to
 * the cell, and only at elements whose own box is narrower than their text.
 * An inline element has no box of its own, so its block or cell answers.
 */
function showCutText(event: MouseEvent<HTMLTableElement>) {
  let element = event.target instanceof HTMLElement ? event.target : null;
  while (element !== null && element !== event.currentTarget) {
    const ownTitle =
      element.hasAttribute("title") && !("cutText" in element.dataset);
    if (!ownTitle && element.clientWidth > 0) {
      if (element.scrollWidth > element.clientWidth) {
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
