import { describe, expect, test } from "vitest";
import {
  clampSidebarWidth,
  defaultSidebarWidth,
  maxSidebarWidth,
  minSidebarWidth,
  sidebarClosedKey,
  sidebarWidthKey,
  storedSidebarClosed,
  storedSidebarWidth,
  widthAfterDrag,
  widthAfterKey,
} from "./sidebarLayout";

/** Brief 015, part 2, step 1. */

test("the sidebar is 248px wide at first, and staff can resize it from 180 to 400px", () => {
  expect(defaultSidebarWidth).toBe(248);
  expect(minSidebarWidth).toBe(180);
  expect(maxSidebarWidth).toBe(400);
});

test("the browser keeps the width and the closed state under their own keys, beside the theme", () => {
  expect(sidebarWidthKey).toBe("minioasis.sidebarWidth");
  expect(sidebarClosedKey).toBe("minioasis.sidebarClosed");
});

describe("clampSidebarWidth", () => {
  test.each([
    [179, 180],
    [180, 180],
    [300.4, 300],
    [400, 400],
    [401, 400],
  ])("%d becomes %d", (width, shown) => {
    expect(clampSidebarWidth(width)).toBe(shown);
  });
});

describe("storedSidebarWidth", () => {
  test("a stored width within the limits is used", () => {
    expect(storedSidebarWidth("320")).toBe(320);
  });

  test("a stored width beyond the limits is brought within them", () => {
    expect(storedSidebarWidth("100")).toBe(180);
    expect(storedSidebarWidth("900")).toBe(400);
  });

  test.each([null, undefined, "", "wide", "-5", "3e2", "250px"])(
    "%s gives the default width",
    (stored) => {
      expect(storedSidebarWidth(stored)).toBe(248);
    },
  );
});

describe("storedSidebarClosed", () => {
  test('only "true" keeps the sidebar closed', () => {
    expect(storedSidebarClosed("true")).toBe(true);
    for (const stored of ["false", "", "1", null, undefined]) {
      expect(storedSidebarClosed(stored)).toBe(false);
    }
  });
});

describe("widthAfterDrag", () => {
  test("the edge follows the pointer, within the limits", () => {
    expect(widthAfterDrag(248, 248, 300)).toBe(300);
    expect(widthAfterDrag(248, 248, 200)).toBe(200);
    expect(widthAfterDrag(248, 248, 50)).toBe(180);
    expect(widthAfterDrag(248, 248, 900)).toBe(400);
  });
});

describe("widthAfterKey", () => {
  test("the arrow keys move the edge by 16px, and Home and End go to the limits", () => {
    expect(widthAfterKey(248, "ArrowLeft")).toBe(232);
    expect(widthAfterKey(248, "ArrowRight")).toBe(264);
    expect(widthAfterKey(190, "ArrowLeft")).toBe(180);
    expect(widthAfterKey(390, "ArrowRight")).toBe(400);
    expect(widthAfterKey(248, "Home")).toBe(180);
    expect(widthAfterKey(248, "End")).toBe(400);
  });

  test("another key does not resize", () => {
    expect(widthAfterKey(248, "Enter")).toBeUndefined();
  });
});
