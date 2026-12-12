import { describe, expect, test } from "vitest";
import { fakeStorage } from "@/test/fakeStorage";
import {
  columnWidthAfterDrag,
  columnWidthsKey,
  fittedColumnWidth,
  loadColumnWidths,
  minColumnWidth,
  parseColumnWidths,
  shownColumnWidth,
  storeColumnWidths,
  withColumnWidth,
  withoutColumnWidth,
} from "./columnWidths";

/**
 * The widths of a table's columns (FE-009, brief 020, part 2, steps 9 to 11,
 * and brief 025, part 2, steps 1 to 3).
 */

describe("a column that staff have not resized (brief 025, step 1)", () => {
  test("is as wide as its widest content, in whole pixels rounded up", () => {
    expect(fittedColumnWidth(123)).toBe(123);
    expect(fittedColumnWidth(123.2)).toBe(124);
  });

  test("is at least 40 and at most 400 pixels", () => {
    expect(fittedColumnWidth(12)).toBe(40);
    expect(fittedColumnWidth(399.5)).toBe(400);
    expect(fittedColumnWidth(1250)).toBe(400);
  });

  test("shows its fitted width, and no width before the table has measured it", () => {
    expect(shownColumnWidth({}, { note: 180 }, "note")).toBe(180);
    expect(shownColumnWidth({}, undefined, "note")).toBeUndefined();
  });
});

describe("dragging a handle (step 9)", () => {
  test("changes the width by the distance that the pointer moved", () => {
    expect(columnWidthAfterDrag(200, 500, 560)).toBe(260);
    expect(columnWidthAfterDrag(200, 500, 430)).toBe(130);
  });

  test("stops at 40 pixels", () => {
    expect(minColumnWidth).toBe(40);
    expect(columnWidthAfterDrag(200, 500, 300)).toBe(40);
    expect(columnWidthAfterDrag(200, 500, -900)).toBe(40);
    expect(withColumnWidth({}, "note", 12)).toEqual({ note: 40 });
  });

  test("keeps whole pixels", () => {
    expect(columnWidthAfterDrag(200, 500.4, 560.9)).toBe(261);
  });

  test("changes only that column", () => {
    const widths = withColumnWidth({ name: 300, note: 180 }, "note", 260);

    expect(widths).toEqual({ name: 300, note: 260 });
    expect(shownColumnWidth(widths, { mobile: 124 }, "mobile")).toBe(124);
  });
});

describe("double-clicking a handle (brief 025, step 3)", () => {
  test("forgets the dragged width of that column only, which then fits its content", () => {
    const widths = withoutColumnWidth({ name: 300, note: 180 }, "note");
    const fitted = { name: 240, note: 220 };

    expect(widths).toEqual({ name: 300 });
    expect(shownColumnWidth(widths, fitted, "note")).toBe(220);
    // A dragged column keeps its width and does not fit again.
    expect(shownColumnWidth(widths, fitted, "name")).toBe(300);
  });
});

describe("the widths that the browser keeps (step 11)", () => {
  test("stay after a reload", () => {
    const storage = fakeStorage();
    storeColumnWidths(() => storage, "patrons", { note: 320, name: 180 });

    expect(storage.getItem("minioasis.columnWidths.patrons")).toBe(
      '{"note":320,"name":180}',
    );
    expect(loadColumnWidths(() => storage, "patrons")).toEqual({
      note: 320,
      name: 180,
    });
  });

  test("are kept under one key for each table", () => {
    const storage = fakeStorage();
    storeColumnWidths(() => storage, "patrons", { note: 320 });
    storeColumnWidths(() => storage, "titles", { note: 90 });

    expect(columnWidthsKey("titles")).toBe("minioasis.columnWidths.titles");
    expect(loadColumnWidths(() => storage, "patrons")).toEqual({ note: 320 });
    expect(loadColumnWidths(() => storage, "titles")).toEqual({ note: 90 });
    expect(loadColumnWidths(() => storage, "recentReturns")).toEqual({});
  });

  test("leave nothing behind once every column fits its content again", () => {
    const storage = fakeStorage();
    storeColumnWidths(() => storage, "patrons", { note: 320 });
    storeColumnWidths(() => storage, "patrons", {});

    expect(storage.length).toBe(0);
  });

  test("a browser that refuses storage keeps no dragged width, and nothing fails", () => {
    const refused = (): Storage => {
      throw new Error("The operation is insecure.");
    };

    expect(loadColumnWidths(refused, "patrons")).toEqual({});
    expect(() => {
      storeColumnWidths(refused, "patrons", { note: 320 });
    }).not.toThrow();
  });

  test.each<[string, string]>([
    ["text that is not JSON", "320"],
    ["a list", "[320]"],
    ["null", "null"],
  ])("%s counts as no stored width", (_, stored) => {
    expect(parseColumnWidths(stored)).toEqual({});
  });

  test("an entry that is not a positive number is left out, and a narrow one is widened to 40 pixels", () => {
    expect(
      parseColumnWidths(
        '{"note":"wide","name":-5,"mobile":0,"status":12,"portrait":114.6}',
      ),
    ).toEqual({ status: 40, portrait: 115 });
  });
});
