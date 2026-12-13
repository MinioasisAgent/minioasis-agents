import { expect, test } from "vitest";
import {
  changeRow,
  copyCount,
  everyCopySaved,
  everyRowSelected,
  firstRefusedRow,
  newRowSource,
  removeSelectedLabel,
  removeSelectedRows,
  savedOfTotal,
  selectedRows,
  toggleEveryRow,
  toggleRow,
} from "./copyRows";
import { emptyCopyRow, type CopyRow } from "./titleForm";

/** The rows of the section "Copies" (brief 019, part 2, steps 1, 3, and 7). */

function copyRow(
  key: number,
  barcode: string,
  status: CopyRow["status"] = { kind: "not-sent" },
): CopyRow {
  return { ...emptyCopyRow(key), barcode, status };
}

const refused: CopyRow["status"] = {
  kind: "refused",
  reason: "Barcode already in use. Another copy already has the barcode B2.",
};

const rows = [
  copyRow(1, "B1", { kind: "saved" }),
  copyRow(2, "B2", refused),
  copyRow(3, "B3"),
  copyRow(4, ""),
];

test("the tick box in the heading selects every row that is not saved, and then none (step 3)", () => {
  const all = toggleEveryRow(rows, new Set());

  expect([...all]).toEqual([2, 3, 4]);
  expect(everyRowSelected(rows, all)).toBe(true);
  expect(everyRowSelected(rows, new Set([2, 3]))).toBe(false);
  expect([...toggleEveryRow(rows, all)]).toEqual([]);
  // With every row that is not saved selected, a saved row adds nothing.
  expect(everyRowSelected(rows, new Set([1, 2, 3, 4]))).toBe(true);
  expect(everyRowSelected([rows[0] ?? never()], new Set())).toBe(false);
});

test("a row's tick box selects it and selects it no more", () => {
  const one = toggleRow(new Set(), 3);
  expect([...one]).toEqual([3]);
  expect([...toggleRow(one, 3)]).toEqual([]);
});

test("Remove selected removes the selected rows that are not saved, and counts them (step 3)", () => {
  const selected = new Set([1, 2, 4]);

  expect(selectedRows(rows, selected).map((row) => row.key)).toEqual([2, 4]);
  expect(removeSelectedRows(rows, selected).map((row) => row.key)).toEqual([
    1, 3,
  ]);
  expect(removeSelectedLabel(2)).toBe("Remove selected (2)");
  expect(removeSelectedLabel(0)).toBe("Remove selected");
});

test("changing a refused row's barcode takes away its reason, and changing its shelf mark does not (step 7)", () => {
  const byShelfMark = changeRow(rows, 2, {
    part: "shelfMark",
    value: "851.486",
  });
  expect(byShelfMark[1]).toEqual({
    ...copyRow(2, "B2", refused),
    shelfMark: "851.486",
  });

  const byBarcode = changeRow(rows, 2, { part: "barcode", value: "B2a" });
  expect(byBarcode[1]).toEqual(copyRow(2, "B2a"));
  expect(byBarcode.filter((row) => row.key !== 2)).toEqual(
    rows.filter((row) => row.key !== 2),
  );
});

test("a saved row is read-only", () => {
  expect(changeRow(rows, 1, { part: "barcode", value: "X" })).toEqual(rows);
});

test("the heading counts every row that is not empty, and the panel counts the saved rows of the copies to save (steps 1 and 7)", () => {
  expect(copyCount(rows)).toBe(3);
  expect(savedOfTotal(rows)).toEqual({ saved: 1, total: 3 });
});

test("the title's page opens once no copy is left to save, and the focus goes to the first refused row (steps 6 and 7)", () => {
  expect(everyCopySaved(rows)).toBe(false);
  expect(everyCopySaved([rows[0] ?? never(), copyRow(4, "")])).toBe(true);
  expect(firstRefusedRow(rows)?.key).toBe(2);
  expect(firstRefusedRow([copyRow(3, "B3")])).toBeUndefined();
});

const donation = { id: "3", name: "Donation", inList: true };
const bookshop = { id: "4", name: "Popular Bookshop", inList: true };

function never(): never {
  throw new Error("Not reached.");
}

test("a new row starts with the source of the row above it, and the first row with none (brief 026, part 2, step 7)", () => {
  expect(newRowSource([])).toBeNull();
  expect(
    newRowSource([
      { ...copyRow(1, "B1"), source: donation },
      { ...copyRow(2, "B2"), source: bookshop },
    ]),
  ).toBe(bookshop);
});

test("changing a row's source keeps its barcode, its shelf mark, and its reason (brief 026, part 2, step 7)", () => {
  const changed = changeRow(rows, 2, { part: "source", value: donation });
  expect(changed[1]).toEqual({
    ...copyRow(2, "B2", refused),
    source: donation,
  });
  expect(changeRow(rows, 1, { part: "source", value: donation })).toEqual(rows);
});
