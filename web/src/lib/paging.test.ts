import { describe, expect, test } from "vitest";
import {
  formatCount,
  pageCount,
  pagingButtons,
  pagingLine,
  rowNumber,
  rowsThatFit,
  windowPageSize,
} from "./paging";
import { thumbnailRowHeight } from "@/photos/thumbnailSize";

describe("the page size that fits the window (FE-008)", () => {
  test("is the number of whole rows between the list's top and the window's bottom", () => {
    expect(rowsThatFit(300, 1000, 53)).toBe(13);
    expect(rowsThatFit(300, 300 + 53 * 10, 53)).toBe(10);
  });

  test("is at least 3 in a short window", () => {
    expect(rowsThatFit(600, 700, 53)).toBe(3);
    expect(rowsThatFit(800, 700, 53)).toBe(3);
  });

  test("is 4 where 4 rows fit, above the minimum of 3", () => {
    expect(rowsThatFit(300, 300 + 53 * 4, 53)).toBe(4);
  });

  test("is at most 100 in a very tall window", () => {
    expect(rowsThatFit(0, 53 * 150, 53)).toBe(100);
  });
});

describe("the page size of a list with 90 × 120 thumbnails (brief 020, part 2, step 8)", () => {
  test("a row is the thumbnail, 6px above and below it, and the row's line", () => {
    expect(thumbnailRowHeight).toBe(133);
  });

  test("counts the rows between the table's heading row and the room for the paging line", () => {
    // The table starts 200px down a window 1000px high: the heading row takes
    // 41px, and the paging line and the scroll bar need 89px, which leaves
    // 670px, room for 5 rows of 133px.
    expect(windowPageSize(200, 1000, thumbnailRowHeight)).toBe(5);
    expect(windowPageSize(200, 1200, thumbnailRowHeight)).toBe(6);
    expect(
      windowPageSize(200, 200 + 41 + 133 * 8 + 89, thumbnailRowHeight),
    ).toBe(8);
    expect(
      windowPageSize(200, 200 + 41 + 133 * 8 + 89 - 1, thumbnailRowHeight),
    ).toBe(7);
  });
});

describe("where staff are", () => {
  test("a count has a comma for thousands", () => {
    expect(formatCount(1284)).toBe("1,284");
    expect(formatCount(7)).toBe("7");
  });

  test("the pages hold every row, and an empty list has one page", () => {
    expect(pageCount(1284, 20)).toBe(65);
    expect(pageCount(40, 20)).toBe(2);
    expect(pageCount(0, 20)).toBe(1);
  });

  test("the paging line names the rows and the page", () => {
    expect(
      pagingLine({ page: 2, pageSize: 20, total: 1284, rowCount: 20 }),
    ).toBe("Showing 21 to 40 of 1,284. Page 2 of 65.");
    expect(
      pagingLine({ page: 65, pageSize: 20, total: 1284, rowCount: 4 }),
    ).toBe("Showing 1,281 to 1,284 of 1,284. Page 65 of 65.");
  });

  test("a page past the end, which holds no row, says only which page it is", () => {
    expect(pagingLine({ page: 3, pageSize: 20, total: 40, rowCount: 0 })).toBe(
      "Page 3 of 2.",
    );
  });

  test("# counts the rows of the whole list, from 1", () => {
    expect(rowNumber({ page: 1, pageSize: 20 }, 0)).toBe(1);
    expect(rowNumber({ page: 3, pageSize: 20 }, 4)).toBe(45);
  });

  test("Previous is off on the first page, and Next is off on the last", () => {
    expect(
      pagingButtons({ page: 1, pageSize: 20, total: 41, rowCount: 20 }),
    ).toEqual({ previous: false, next: true });
    expect(
      pagingButtons({ page: 2, pageSize: 20, total: 41, rowCount: 20 }),
    ).toEqual({ previous: true, next: true });
    expect(
      pagingButtons({ page: 3, pageSize: 20, total: 41, rowCount: 1 }),
    ).toEqual({ previous: true, next: false });
    expect(
      pagingButtons({ page: 1, pageSize: 20, total: 20, rowCount: 20 }),
    ).toEqual({ previous: false, next: false });
  });

  test("a list without a total shows only the page number (brief 010, decision 1)", () => {
    expect(
      pagingLine({ page: 2, pageSize: 20, hasMore: true, rowCount: 20 }),
    ).toBe("Page 2");
    expect(
      pagingLine({ page: 1234, pageSize: 20, hasMore: false, rowCount: 3 }),
    ).toBe("Page 1,234");
  });

  test("in a list without a total, Next is on while the backend reports more rows", () => {
    expect(
      pagingButtons({ page: 1, pageSize: 20, hasMore: true, rowCount: 20 }),
    ).toEqual({ previous: false, next: true });
    expect(
      pagingButtons({ page: 2, pageSize: 20, hasMore: false, rowCount: 20 }),
    ).toEqual({ previous: true, next: false });
    expect(
      pagingButtons({ page: 1, pageSize: 20, hasMore: false, rowCount: 7 }),
    ).toEqual({ previous: false, next: false });
  });
});
