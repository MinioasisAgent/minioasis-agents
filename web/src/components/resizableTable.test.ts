import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { afterEach, expect, test, vi } from "vitest";
import { fakeStorage } from "@/test/fakeStorage";
import { ResizableTable, type TableColumn } from "./ResizableTable";

/**
 * The shared table of FE-009 (brief 020, part 2, steps 9 to 12). The server
 * renderer draws the table as the page first shows it; the drag itself is
 * checked in a browser.
 */

const columns: TableColumn[] = [
  { key: "number", header: "#", width: 56, className: "text-right" },
  { key: "name", header: "Name", width: 240 },
  { key: "note", header: "Note", width: 220 },
];

function draw(storageKey: string) {
  return renderToStaticMarkup(
    createElement(ResizableTable, { storageKey, columns }),
  );
}

const colWidths = (html: string) =>
  [...html.matchAll(/<col style="width:(\d+)px"/g)].map((match) =>
    Number(match[1]),
  );

afterEach(() => {
  vi.unstubAllGlobals();
});

test("each column starts at its normal width, and the table is as wide as its columns", () => {
  vi.stubGlobal("window", { localStorage: fakeStorage() });
  const html = draw("patrons");

  expect(colWidths(html)).toEqual([56, 240, 220]);
  expect(html).toContain('style="width:516px"');
  expect(html).toMatch(/class="[^"]*\btable-fixed\b/);
  // The table scrolls sideways when it is wider than its area.
  expect(html).toMatch(
    /data-slot="table-container" class="[^"]*overflow-x-auto/,
  );
});

test("the widths that this browser keeps for the table are shown, and another table's are not", () => {
  const storage = fakeStorage();
  storage.setItem("minioasis.columnWidths.patrons", '{"note":400}');
  storage.setItem("minioasis.columnWidths.titles", '{"name":90}');
  vi.stubGlobal("window", { localStorage: storage });

  const html = draw("patrons");

  expect(colWidths(html)).toEqual([56, 240, 400]);
  expect(html).toContain('style="width:696px"');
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

test("a browser without storage shows the normal widths", () => {
  vi.stubGlobal("window", {
    get localStorage(): Storage {
      throw new Error("The operation is insecure.");
    },
  });

  expect(colWidths(draw("patrons"))).toEqual([56, 240, 220]);
});
