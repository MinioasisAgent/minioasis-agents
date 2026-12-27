import {
  useEffect,
  useLayoutEffect,
  useReducer,
  useRef,
  useState,
  type ComponentProps,
  type MouseEvent,
  type PointerEvent,
  type ReactNode,
} from "react";
import {
  columnWidthAfterDrag,
  fittedColumnWidth,
  loadColumnWidths,
  shownColumnWidth,
  storeColumnWidths,
  withColumnWidth,
  withoutColumnWidth,
  type ColumnWidths,
} from "@/lib/columnWidths";
import { TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { cn } from "@/lib/utils";

/** One column of a `ResizableTable`. It names no width: the column fits its content (FE-009). */
export interface TableColumn {
  /** The column's name in the stored widths. It never changes. */
  key: string;
  /** What the header cell shows. */
  header: ReactNode;
  /** Classes of the header cell, such as `text-right`. */
  className?: string;
}

const storage = () => window.localStorage;

/**
 * The one table of Minioasis whose columns staff resize (FE-009, brief 020,
 * part 2, steps 9 to 12, and brief 025, part 2, steps 1 to 3). The table
 * names its columns, and the body rows are its children:
 *
 * - A column that staff have not resized is as wide as its widest content
 *   among its heading and the rows on screen, padding included, from 40 to
 *   400 pixels. It fits again whenever the rows change.
 * - Each column header has a handle on its right border. Dragging it changes
 *   that column's width only, down to 40 pixels, and the column keeps that
 *   width; double-clicking it forgets the dragged width, and the column fits
 *   its content again.
 * - The table is as wide as its columns. When that is wider than the space
 *   it has, it scrolls sideways.
 * - The rows keep their height: a cell's text that no longer fits is cut
 *   with "…", and pointing at a cut text shows it whole. A cell with two
 *   lines gives each line the class `truncate`. A cell that wraps its text
 *   gives it a class such as `line-clamp-6`, which cuts it after that line.
 * - The browser keeps the dragged widths under the key `storageKey`, one per
 *   table.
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
  // The width that fits each column's content, once the table has measured it.
  const [fitted, setFitted] = useState<ColumnWidths>();
  const table = useRef<HTMLTableElement>(null);
  // What the table held when it was last measured.
  const measuredContent = useRef<string | undefined>(undefined);
  // A new number measures the table again: after the web font has loaded,
  // and after a row has changed its own content without a render of the
  // table, such as a copy that staff edit in place.
  const [changes, changed] = useReducer((count: number) => count + 1, 0);

  useEffect(() => {
    void document.fonts.ready.then(changed);
  }, []);

  useEffect(() => {
    if (table.current === null) {
      return;
    }
    return watchTableContent(table.current, changed);
  }, []);

  // The table measures its content before the browser paints, after the
  // first render and whenever its text changes: another page, another
  // search, or a reload (brief 025, step 2). A drag changes no text, so it
  // measures nothing.
  useLayoutEffect(() => {
    const element = table.current;
    if (element === null) {
      return;
    }
    const content = `${String(changes)}\u0000${columns.map((column) => column.key).join("\u0000")}\u0000${element.textContent}`;
    if (content === measuredContent.current) {
      return;
    }
    measuredContent.current = content;
    const next = measureColumns(element, columns);
    setFitted((current) => (sameWidths(current, next) ? current : next));
  });

  const shown = columns.map((column) =>
    shownColumnWidth(widths, fitted, column.key),
  );
  const measured = shown.every((width) => width !== undefined);
  const tableWidth = shown.reduce<number>(
    (sum, width) => sum + (width ?? 0),
    0,
  );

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
        ref={table}
        data-slot="table"
        // Until every column has a width, the browser sizes the columns to
        // their content.
        className={cn(
          measured ? "table-fixed" : "table-auto",
          "text-body",
          className,
        )}
        style={measured ? { width: tableWidth } : undefined}
        onMouseOver={showCutText}
        {...props}
      >
        <colgroup>
          {columns.map((column, index) => (
            <col
              key={column.key}
              style={
                shown[index] === undefined ? undefined : { width: shown[index] }
              }
            />
          ))}
        </colgroup>
        <TableHeader>
          <TableRow className="hover:bg-transparent">
            {columns.map((column) => (
              <TableHead
                key={column.key}
                className={cn("relative", column.className)}
              >
                {column.header}
                <ColumnHandle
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
 * Calls `changed` whenever a row, a cell, or a text inside `table` appears,
 * goes, or changes, and returns a function that stops watching. Attributes
 * are not watched: measuring and the widths that the table sets change only
 * attributes, so that they never start another measurement.
 */
export function watchTableContent(
  table: Node,
  changed: () => void,
): () => void {
  const observer = new MutationObserver(() => {
    changed();
  });
  observer.observe(table, {
    childList: true,
    subtree: true,
    characterData: true,
  });
  return () => {
    observer.disconnect();
  };
}

function sameWidths(a: ColumnWidths | undefined, b: ColumnWidths): boolean {
  return (
    a !== undefined &&
    Object.keys(a).length === Object.keys(b).length &&
    Object.entries(b).every(([key, width]) => a[key] === width)
  );
}

/**
 * The width that fits each column (brief 025, step 1). For a moment before
 * the browser paints, the table lays its columns out by their content, with
 * no width of its own and none for any column; each header cell is then as
 * wide as the widest cell of its column, padding included. A row with a cell
 * that spans several columns, such as a message below a copy, is left out,
 * so that it widens no column. The table is then put back as it was.
 */
function measureColumns(
  table: HTMLTableElement,
  columns: readonly TableColumn[],
): ColumnWidths {
  const cols = [
    ...table.querySelectorAll<HTMLElement>(":scope > colgroup > col"),
  ];
  const headers = [
    ...table.querySelectorAll<HTMLElement>(":scope > thead > tr > th"),
  ];
  const spanningRows = [
    ...table.querySelectorAll<HTMLElement>(":scope > tbody > tr"),
  ].filter((row) =>
    [...row.children].some(
      (cell) => cell instanceof HTMLTableCellElement && cell.colSpan > 1,
    ),
  );
  const tableStyle = {
    layout: table.style.tableLayout,
    width: table.style.width,
  };
  const colWidths = cols.map((col) => col.style.width);
  const rowDisplays = spanningRows.map((row) => row.style.display);

  table.style.tableLayout = "auto";
  table.style.width = "max-content";
  for (const col of cols) {
    col.style.width = "";
  }
  for (const row of spanningRows) {
    row.style.display = "none";
  }
  const contentWidths = headers.map(
    (header) => header.getBoundingClientRect().width,
  );
  table.style.tableLayout = tableStyle.layout;
  table.style.width = tableStyle.width;
  cols.forEach((col, index) => {
    col.style.width = colWidths[index] ?? "";
  });
  spanningRows.forEach((row, index) => {
    row.style.display = rowDisplays[index] ?? "";
  });

  return Object.fromEntries(
    columns.map((column, index) => [
      column.key,
      fittedColumnWidth(contentWidths[index] ?? 0),
    ]),
  );
}

/**
 * The handle on a header's right border. It is for the pointer only: resizing
 * a column with the keyboard is out of scope (brief 020, part 4), so the
 * handle is hidden from assistive technology.
 */
function ColumnHandle({
  onResize,
  onResizeEnd,
  onReset,
}: {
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
    // The drag starts from the width that the header cell has on screen.
    const header = event.currentTarget.parentElement;
    drag.current = {
      x: event.clientX,
      width: header?.getBoundingClientRect().width ?? 0,
    };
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
 * the cell, and only at elements whose own box cuts their text.
 * An inline element has no box of its own, so its block or cell answers.
 */
function showCutText(event: MouseEvent<HTMLTableElement>) {
  // React also passes on the events of a dialog that a cell opens, such as an
  // enlarged photo, although the dialog is outside the table in the page.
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
