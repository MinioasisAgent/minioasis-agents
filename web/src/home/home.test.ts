import { afterEach, describe, expect, test, vi } from "vitest";
import { noAnswer } from "@/api/failure";
import type { HistoryEvent } from "@/history/answers";
import { dash } from "@/patrons/display";
import type { ReadyReservation } from "@/reservations/answers";
import {
  countSearch,
  countText,
  deskRows,
  deskSearch,
  findText,
  longDateText,
  readyHomeRows,
  seeAllText,
  todayText,
} from "./home";

/** Brief 043: the logic of the home page that the frontend owns (FE-006). */

afterEach(() => {
  vi.unstubAllEnvs();
});

describe("part 3, rule 1: today is the staff computer's date, YYYY-MM-DD", () => {
  test("the date is the computer's local date, not the date in UTC", () => {
    // 07:30 on 20 December in Kuala Lumpur is still 19 December in UTC.
    vi.stubEnv("TZ", "Asia/Kuala_Lumpur");
    const now = new Date("2026-12-20T07:30:00+08:00");

    expect(todayText(now)).toBe("2026-12-20");
  });

  test("a late evening west of UTC keeps the local date", () => {
    vi.stubEnv("TZ", "America/New_York");
    const now = new Date("2026-12-19T22:00:00-05:00");

    expect(todayText(now)).toBe("2026-12-19");
  });

  test("month and day have two digits", () => {
    vi.stubEnv("TZ", "UTC");

    expect(todayText(new Date("2027-01-05T12:00:00Z"))).toBe("2027-01-05");
  });

  test("each count asks the history for one event on today only, one row, and reads the total", () => {
    expect(countSearch("checkedOut", "2026-12-19")).toEqual({
      events: ["checkedOut"],
      order: "newestFirst",
      from: "2026-12-19",
      to: "2026-12-19",
      cardNumber: null,
      title: null,
      barcode: null,
      page: 1,
      pageSize: 1,
    });
    expect(countSearch("returned", "2026-12-19").events).toEqual(["returned"]);
  });

  test("Today at the desk asks for today's checkouts, returns, and renewals of every patron and every copy, newest first, at most 8 (brief 053, part 3)", () => {
    expect(deskSearch("2026-12-19")).toEqual({
      events: ["checkedOut", "returned", "renewed"],
      order: "newestFirst",
      from: "2026-12-19",
      to: "2026-12-19",
      cardNumber: null,
      title: null,
      barcode: null,
      page: 1,
      pageSize: 8,
    });
  });
});

describe("part 3, rule 3: an empty Find a title opens nothing", () => {
  test.each(["", " ", "\t \n"])("%j opens nothing", (text) => {
    expect(findText(text)).toBeUndefined();
  });

  test("a text goes to the list as staff typed it", () => {
    expect(findText(" Tan ")).toBe(" Tan ");
  });
});

test("the date under the heading names the weekday, day, month, and year (step 1)", () => {
  vi.stubEnv("TZ", "Asia/Kuala_Lumpur");

  expect(longDateText(new Date("2026-12-19T09:00:00+08:00"))).toBe(
    "Saturday, 19 December 2026",
  );
});

describe("a count (step 3)", () => {
  test("is a dash while it loads, the number once it arrives, and Not available after a failure", () => {
    expect(countText({ state: "loading", data: undefined })).toBe(dash);
    expect(countText({ state: "loaded", data: 1284 })).toBe("1,284");
    expect(countText({ state: "loaded", data: 0 })).toBe("0");
    expect(countText({ state: "failed", failure: noAnswer })).toBe(
      "Not available",
    );
  });

  test("keeps its number while it loads again after a return", () => {
    expect(countText({ state: "loading", data: 7 })).toBe("7");
  });
});

const event: HistoryEvent = {
  at: "2026-12-19T14:05:31+08:00",
  kind: "returned",
  titleId: "233",
  title: "The Little Prince",
  barcode: "MO-0001",
  patron: { id: "42", cardNumber: "43", name: "Mei Ling Tan" },
};

describe("Today at the desk (step 4)", () => {
  test('a row shows the time as Koha wrote it, the event, the title, and the patron as "{name} ({card number})", with links (brief 049, rule 5)', () => {
    expect(deskRows([event])).toEqual([
      {
        key: expect.any(String) as string,
        time: "14:05",
        kind: "returned",
        event: "Checked in",
        title: { link: "/titles/233", text: "The Little Prince" },
        patron: { link: "/patrons/42", text: "Mei Ling Tan (0043)" },
      },
    ]);
  });

  test("a value that is no longer known is a dash without a link", () => {
    const [row] = deskRows([
      { ...event, kind: "renewed", titleId: null, title: null, patron: null },
    ]);

    expect(row).toMatchObject({
      event: "Renewed",
      title: { link: undefined, text: dash },
      patron: { link: undefined, text: dash },
    });
  });
});

const reservation: ReadyReservation = {
  id: "17",
  titleId: "233",
  title: "The Little Prince",
  barcode: "MO-0001",
  patron: {
    id: "42",
    cardNumber: "1043",
    name: "Mei Ling Tan",
    mobile: "0123456789",
  },
  readySince: "2026-12-11",
  lastDay: "2026-12-14",
};

describe("Ready for pickup (step 5)", () => {
  test('a row shows the title, the patron as "{name} ({card number})", the mobile, and the last day (brief 049, rule 5)', () => {
    expect(readyHomeRows([reservation])).toEqual([
      {
        key: "17",
        title: { link: "/titles/233", text: "The Little Prince" },
        patron: { link: "/patrons/42", text: "Mei Ling Tan (1043)" },
        mobile: "0123456789",
        pickUpBy: "2026-12-14",
      },
    ]);
  });

  test("a value that Koha no longer holds is a dash", () => {
    const [row] = readyHomeRows([
      {
        ...reservation,
        titleId: null,
        title: null,
        patron: null,
        lastDay: null,
      },
    ]);

    expect(row).toMatchObject({
      title: { link: undefined, text: dash },
      patron: { link: undefined, text: dash },
      mobile: dash,
      pickUpBy: dash,
    });
  });

  test("the heading's link names the total", () => {
    expect(seeAllText(1284)).toBe("See all 1,284");
  });
});
