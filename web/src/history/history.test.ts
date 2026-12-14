import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import { dash } from "@/patrons/display";
import { isHistoryPage, type HistoryEvent, type HistoryPage } from "./answers";
import {
  chosenEvents,
  eventChoices,
  historyRows,
  historySearch,
  historyTotalLine,
  loadingHistory,
  nextHistory,
  noFilters,
  orderChoice,
  orderChoices,
  sameFilters,
  patronCell,
  type HistoryList,
} from "./history";

/** Brief 034, part 2, steps 2 to 5. */

const returned: HistoryEvent = {
  at: "2026-12-13T15:02:11+08:00",
  kind: "returned",
  titleId: "42",
  title: "The Little Prince",
  barcode: "B000123",
  patron: { id: "51", cardNumber: "123", name: "Tan, Mei Ling" },
};

const titleRemoved: HistoryEvent = {
  at: "2026-12-13T14:40:00+08:00",
  kind: "titleRemoved",
  titleId: null,
  title: "Old Atlas",
  barcode: null,
  patron: null,
};

const page: HistoryPage = { total: 2, events: [returned, titleRemoved] };

const problem = (status: number, code: string): Failure => ({
  kind: "problem",
  status,
  title: "Invalid dates",
  detail: 'The "from" date must not be after the "to" date.',
  code,
});

describe("the rows (steps 2 and 3)", () => {
  test("show the time in Koha's offset, the event's words, and links to the title and the patron", () => {
    expect(historyRows([returned])).toEqual([
      {
        key: "0|2026-12-13T15:02:11+08:00",
        when: "2026-12-13 15:02",
        event: "Returned",
        title: { link: "/titles/42", text: "The Little Prince" },
        barcode: "B000123",
        patron: { link: "/patrons/51", text: "0123 Tan, Mei Ling" },
      },
    ]);
  });

  test("a value that does not apply or is no longer known is a dash, without a link", () => {
    expect(historyRows([titleRemoved])[0]).toMatchObject({
      event: "Title removed",
      title: { link: undefined, text: "Old Atlas" },
      barcode: dash,
      patron: { link: undefined, text: dash },
    });
    expect(
      historyRows([{ ...returned, title: null, titleId: null }])[0]?.title,
    ).toEqual({ link: undefined, text: dash });
  });

  test.each([
    ["checkedOut", "Checked out"],
    ["returned", "Returned"],
    ["renewed", "Renewed"],
    ["titleAdded", "Title added"],
    ["copyAdded", "Copy added"],
    ["markedLost", "Marked lost"],
    ["markedFound", "Marked found"],
    ["copyRemoved", "Copy removed"],
    ["titleRemoved", "Title removed"],
  ] as const)("the event %s is shown as %s", (kind, words) => {
    expect(historyRows([{ ...returned, kind }])[0]?.event).toBe(words);
  });

  test("the patron shows the parts that Koha holds, and still links to the patron's page", () => {
    expect(
      patronCell({ id: "7", cardNumber: "12345", name: "Lim, Ah Kow" }),
    ).toEqual({ link: "/patrons/7", text: "12345 Lim, Ah Kow" });
    expect(patronCell({ id: "7", cardNumber: null, name: "Lim" }).text).toBe(
      "Lim",
    );
    expect(patronCell({ id: "7", cardNumber: "9", name: null }).text).toBe(
      "0009",
    );
    expect(patronCell({ id: "7", cardNumber: "", name: null })).toEqual({
      link: "/patrons/7",
      text: dash,
    });
  });
});

describe("the filters (brief 034, step 4, and brief 035, steps 7 and 8)", () => {
  test("the box Event offers the events, with Lost or found as one choice, and no All events", () => {
    expect(eventChoices.map((choice) => choice.name)).toEqual([
      "Checked out",
      "Returned",
      "Renewed",
      "Title added",
      "Copy added",
      "Lost or found",
      "Copy removed",
      "Title removed",
    ]);
    expect(chosenEvents(["returned", "checkedOut"])).toEqual([
      "returned",
      "checkedOut",
    ]);
  });

  test("the list Order offers Newest first, chosen when the page opens, and Oldest first", () => {
    expect(orderChoices.map((choice) => choice.label)).toEqual([
      "Newest first",
      "Oldest first",
    ]);
    expect(noFilters.order).toBe("newestFirst");
    expect(orderChoice("oldestFirst")).toBe("oldestFirst");
  });

  test("no event is sent as an empty list, and no dates as null", () => {
    expect(historySearch(noFilters, 1, 20)).toEqual({
      events: [],
      order: "newestFirst",
      from: null,
      to: null,
      page: 1,
      pageSize: 20,
    });
    expect(
      historySearch(
        {
          events: ["lostOrFound", "returned"],
          order: "oldestFirst",
          from: "2026-12-01",
          to: "2026-12-13",
        },
        3,
        25,
      ),
    ).toEqual({
      events: ["lostOrFound", "returned"],
      order: "oldestFirst",
      from: "2026-12-01",
      to: "2026-12-13",
      page: 3,
      pageSize: 25,
    });
  });

  test("filters with other events, another order, or other dates are not the same", () => {
    expect(sameFilters(noFilters, { ...noFilters, events: [] })).toBe(true);
    expect(
      sameFilters(
        { ...noFilters, events: ["returned", "checkedOut"] },
        { ...noFilters, events: ["returned", "checkedOut"] },
      ),
    ).toBe(true);
    expect(sameFilters(noFilters, { ...noFilters, events: ["returned"] })).toBe(
      false,
    );
    expect(
      sameFilters(
        { ...noFilters, events: ["returned", "checkedOut"] },
        { ...noFilters, events: ["returned", "renewed"] },
      ),
    ).toBe(false);
    expect(sameFilters(noFilters, { ...noFilters, order: "oldestFirst" })).toBe(
      false,
    );
    expect(sameFilters(noFilters, { ...noFilters, to: "2026-12-13" })).toBe(
      false,
    );
  });
});

test("the total says how many events match (step 2)", () => {
  expect(historyTotalLine(1284)).toBe("Total: 1,284 events");
  expect(historyTotalLine(1)).toBe("Total: 1 event");
  expect(historyTotalLine(0)).toBe("Total: 0 events");
});

describe("the state of the table (steps 4 and 5)", () => {
  const query = { page: 2, pageSize: 20 };
  const loaded = nextHistory(loadingHistory, {
    kind: "load-ended",
    query,
    outcome: { ok: true, data: page },
  });

  test("a page that arrives is shown with its place in the list", () => {
    expect(loaded).toEqual({
      state: "loaded",
      shown: { page: 2, pageSize: 20, total: 2, events: page.events },
    });
  });

  test("while the next page loads, the last page stays on screen", () => {
    expect(nextHistory(loaded, { kind: "load-started" })).toEqual({
      state: "loading",
      shown: loaded.state === "loaded" ? loaded.shown : undefined,
    });
  });

  test("the refusal of a From date after the To date is shown under the filters, not with Try again", () => {
    const failure = problem(400, "history.invalid_date_range");
    const invalid = nextHistory(loaded, {
      kind: "load-ended",
      query,
      outcome: { ok: false, failure },
    });

    expect(invalid).toEqual({ state: "invalid", failure });
    expect(nextHistory(invalid, { kind: "load-started" })).toEqual(
      loadingHistory,
    );
  });

  test.each<Failure>([
    { kind: "internal", status: 502, traceId: "t-1" },
    { kind: "internal", status: 503 },
    noAnswer,
  ])("a failure to load is shown with Try again", (failure) => {
    const failed: HistoryList = nextHistory(loaded, {
      kind: "load-ended",
      query,
      outcome: { ok: false, failure },
    });

    expect(failed).toEqual({ state: "failed", failure });
    expect(nextHistory(failed, { kind: "load-started" })).toEqual(
      loadingHistory,
    );
  });
});

describe("the answer's shape", () => {
  test("the answer of the contract is usable", () => {
    expect(isHistoryPage(page)).toBe(true);
    expect(isHistoryPage({ total: 0, events: [] })).toBe(true);
  });

  test("an answer of another shape is not", () => {
    expect(isHistoryPage({ events: [] })).toBe(false);
    expect(
      isHistoryPage({ total: 1, events: [{ ...returned, kind: "paid" }] }),
    ).toBe(false);
    expect(
      isHistoryPage({
        total: 1,
        events: [{ ...returned, patron: { id: "51" } }],
      }),
    ).toBe(false);
  });
});
