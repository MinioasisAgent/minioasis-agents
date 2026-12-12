import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { afterEach, expect, test, vi } from "vitest";
import { fakeStorage } from "@/test/fakeStorage";
import {
  ResizableTable,
  watchTableContent,
  type TableColumn,
} from "./ResizableTable";

/**
 * The shared table of FE-009 (brief 020, part 2, steps 9 to 12, and brief
 * 025, part 2, steps 1 to 3). The server renderer draws the table as it is
 * before it measures its content; the measuring and the drag are checked in
 * a browser.
 */

const columns: TableColumn[] = [
  { key: "number", header: "#", className: "text-right" },
  { key: "name", header: "Name" },
  { key: "note", header: "Note" },
];

function draw(storageKey: string) {
  return renderToStaticMarkup(
    createElement(ResizableTable, { storageKey, columns }),
  );
}

/** The width of each column, or undefined for a column without one. */
const colWidths = (html: string) =>
  [...html.matchAll(/<col(?: style="width:(\d+)px")?\/>/g)].map((match) =>
    match[1] === undefined ? undefined : Number(match[1]),
  );

afterEach(() => {
  vi.unstubAllGlobals();
});

test("before it measures its content, the table names no width, so that the browser sizes each column to its content", () => {
  vi.stubGlobal("window", { localStorage: fakeStorage() });
  const html = draw("patrons");

  expect(colWidths(html)).toEqual([undefined, undefined, undefined]);
  expect(html).toMatch(/<table[^>]*class="[^"]*\btable-auto\b/);
  expect(html).not.toMatch(/<table[^>]*style=/);
  // The table scrolls sideways when it is wider than its area.
  expect(html).toMatch(
    /data-slot="table-container" class="[^"]*overflow-x-auto/,
  );
});

test("a column keeps the width that staff dragged in this browser, and another table's widths are not used", () => {
  const storage = fakeStorage();
  storage.setItem("minioasis.columnWidths.patrons", '{"note":400}');
  storage.setItem("minioasis.columnWidths.titles", '{"name":90}');
  vi.stubGlobal("window", { localStorage: storage });

  const html = draw("patrons");

  expect(colWidths(html)).toEqual([undefined, undefined, 400]);
});

test("every header has a handle on its right border, and keeps its own classes", () => {
  vi.stubGlobal("window", { localStorage: fakeStorage() });
  const html = draw("patrons");

  const headers = html.match(/<th\b[^>]*>/g) ?? [];
  expect(headers).toHaveLength(3);
  expect(headers[0]).toMatch(/\btext-right\b/);
  expect(html.match(/data-slot="column-handle"/g)).toHaveLength(3);
  expect(html).toMatch(
    /data-slot="column-handle" class="absolute top-0 right-0 /,
  );
});

test("a header and a cell cut text that does not fit with …, on one line", () => {
  vi.stubGlobal("window", { localStorage: fakeStorage() });
  const html = draw("patrons");

  expect(html).toMatch(
    /<th\b[^>]*class="[^"]*\boverflow-hidden\b[^"]*\btext-ellipsis\b[^"]*\bwhitespace-nowrap\b/,
  );
});

test("a browser without storage draws the table, with no dragged width", () => {
  vi.stubGlobal("window", {
    get localStorage(): Storage {
      throw new Error("The operation is insecure.");
    },
  });

  expect(colWidths(draw("patrons"))).toEqual([undefined, undefined, undefined]);
});

/** A stand-in for the browser's MutationObserver, which the test triggers. */
class FakeMutationObserver {
  static last: FakeMutationObserver | undefined;
  target: Node | undefined;
  options: MutationObserverInit | undefined;
  disconnected = false;
  readonly callback: MutationCallback;

  constructor(callback: MutationCallback) {
    this.callback = callback;
    FakeMutationObserver.last = this;
  }

  observe(target: Node, options: MutationObserverInit) {
    this.target = target;
    this.options = options;
  }

  disconnect() {
    this.disconnected = true;
  }

  /** The browser reports that the content of the target changed. */
  change() {
    this.callback([], this as unknown as MutationObserver);
  }
}

test("the table fits again when a row changes its own content, such as a copy that staff edit, but not when the table sets its own widths", () => {
  vi.stubGlobal("MutationObserver", FakeMutationObserver);
  const table = {} as Node;
  const changed = vi.fn();

  const stop = watchTableContent(table, changed);
  const observer = FakeMutationObserver.last;

  expect(observer?.target).toBe(table);
  // A row, a cell, or a text that appears, goes, or changes anywhere inside.
  expect(observer?.options).toEqual({
    childList: true,
    subtree: true,
    characterData: true,
  });
  observer?.change();
  expect(changed).toHaveBeenCalledTimes(1);

  stop();
  expect(observer?.disconnected).toBe(true);
});
