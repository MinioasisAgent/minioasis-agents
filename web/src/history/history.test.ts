import { describe, expect, test } from "vitest";
import { dash } from "@/patrons/display";
import { notDigitsMessage } from "@/home/findPatron";
import type { HistoryEvent } from "./answers";
import {
  chosenEvents,
  eventChoices,
  historyRows,
  historySearch,
  historyTotalLine,
  noFilters,
  orderChoice,
  type HistoryFilters,
  orderChoices,
  sameFilters,
  enterCardNumber,
  isNoPatron,
  cardNumberHint,
} from "./history";

/** Brief 034, part 2, steps 2 to 5. */

const returned: HistoryEvent = {
  at: "2026-12-13T15:02:11+08:00",
  kind: "returned",
  titleId: "42",
  title: "The Little Prince",
  barcode: "B000123",
  patron: { id: "51", cardNumber: "123", name: "Mei Ling Tan" },
};

const titleRemoved: HistoryEvent = {
  at: "2026-12-13T14:40:00+08:00",
  kind: "titleRemoved",
  titleId: null,
  title: "Old Atlas",
  barcode: null,
  patron: null,
};

describe("the rows (steps 2 and 3)", () => {
  test("show the time in Koha's offset, the event's words, and links to the title and the patron", () => {
    expect(historyRows([returned])).toEqual([
      {
        key: "0|2026-12-13T15:02:11+08:00",
        when: "2026-12-13 15:02",
        event: "Returned",
        title: { link: "/titles/42", text: "The Little Prince" },
        barcode: { link: "/titles/42", text: "B000123" },
        patron: { link: "/patrons/51", text: "Mei Ling Tan (0123)" },
      },
    ]);
  });

  test("a value that does not apply or is no longer known is a dash, without a link", () => {
    expect(historyRows([titleRemoved])[0]).toMatchObject({
      event: "Title removed",
      title: { link: undefined, text: "Old Atlas" },
      barcode: { link: undefined, text: dash },
      patron: { link: undefined, text: dash },
    });
    expect(
      historyRows([{ ...returned, title: null, titleId: null }])[0]?.title,
    ).toEqual({ link: undefined, text: dash });
  });

  test("the barcode opens the page of the copy's title, and is plain text without a title id (brief 052, steps 2 and 3)", () => {
    expect(historyRows([returned])[0]?.barcode).toEqual({
      link: "/titles/42",
      text: "B000123",
    });
    expect(historyRows([{ ...returned, titleId: null }])[0]?.barcode).toEqual({
      link: undefined,
      text: "B000123",
    });
    // A title id with no title known: the dash is not a link.
    expect(historyRows([{ ...returned, title: null }])[0]?.title).toEqual({
      link: undefined,
      text: dash,
    });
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

  test("the patron is written as brief 049, step 1, says, and links to the patron's page unless it is a dash (rule 5)", () => {
    const [named, cardOnly, unknown] = historyRows([
      returned,
      { ...returned, patron: { id: "7", cardNumber: "9", name: null } },
      { ...returned, patron: { id: "7", cardNumber: null, name: null } },
    ]);
    expect(named?.patron).toEqual({
      link: "/patrons/51",
      text: "Mei Ling Tan (0123)",
    });
    expect(cardOnly?.patron).toEqual({ link: "/patrons/7", text: "0009" });
    expect(unknown?.patron).toEqual({ link: undefined, text: dash });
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
      cardNumber: null,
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
          cardNumber: "0123",
        },
        3,
        25,
      ),
    ).toEqual({
      events: ["lostOrFound", "returned"],
      order: "oldestFirst",
      from: "2026-12-01",
      to: "2026-12-13",
      cardNumber: "0123",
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
    expect(sameFilters(noFilters, { ...noFilters, cardNumber: "123" })).toBe(
      false,
    );
  });
});

test("the total says how many events match (step 2)", () => {
  expect(historyTotalLine(1284)).toBe("Total: 1,284 events");
  expect(historyTotalLine(1)).toBe("Total: 1 event");
  expect(historyTotalLine(0)).toBe("Total: 0 events");
});

describe("the field Card number (brief 049, part 2, steps 6 to 10)", () => {
  const chosen: HistoryFilters = {
    events: ["returned"],
    order: "oldestFirst",
    from: "2026-12-01",
    to: "2026-12-13",
    cardNumber: "",
  };

  test("the field starts empty, with its line under it (step 6)", () => {
    expect(noFilters.cardNumber).toBe("");
    expect(cardNumberHint).toBe(
      "Shows only this patron's checkouts, returns, and renewals.",
    );
  });

  test.each([
    ["123", "123"],
    ["0123", "0123"],
    ["  00123 ", "00123"],
    ["\t42\n", "42"],
  ])(
    "Enter with %j sends the trimmed text %j as cardNumber, and the backend removes the zeros (rule 6)",
    (text, cardNumber) => {
      const entered = enterCardNumber(chosen, text);
      expect(entered).toEqual({
        kind: "applied",
        filters: { ...chosen, cardNumber },
      });
      if (entered.kind !== "applied") throw new Error("not applied");
      expect(historySearch(entered.filters, 1, 20).cardNumber).toBe(cardNumber);
    },
  );

  test.each(["12a", "A-12", "12 34", "-12", "+12", "1.5", "１２"])(
    "Enter with %j, which is not digits only, sends nothing (rule 6 and step 9)",
    (text) => {
      expect(enterCardNumber(chosen, text)).toEqual({ kind: "not-digits" });
    },
  );

  test("the message for text that is not digits is the brief's (step 9)", () => {
    expect(notDigitsMessage).toBe("Type the card number in digits only.");
  });

  test("an empty field with Enter shows every patron's events again (step 8)", () => {
    for (const text of ["", "   "]) {
      const entered = enterCardNumber({ ...chosen, cardNumber: "0123" }, text);
      if (entered.kind !== "applied") throw new Error("not applied");
      expect(historySearch(entered.filters, 1, 20).cardNumber).toBeNull();
    }
  });

  test("the card number applied with Enter is sent while the other filters and the page change (rule 7)", () => {
    const entered = enterCardNumber(chosen, "0123");
    if (entered.kind !== "applied") throw new Error("not applied");
    // Enter keeps the other filters.
    expect(entered.filters).toEqual({ ...chosen, cardNumber: "0123" });
    // A change of Event, Order, or a date keeps the card number, as the page
    // makes each change on the filters that hold it.
    const later: HistoryFilters = {
      ...entered.filters,
      events: ["checkedOut", "renewed"],
      order: "newestFirst",
      to: "",
    };
    expect(historySearch(later, 1, 20).cardNumber).toBe("0123");
    expect(historySearch(later, 4, 20).cardNumber).toBe("0123");
    // Until staff press Enter again.
    const next = enterCardNumber(later, "77");
    if (next.kind !== "applied") throw new Error("not applied");
    expect(historySearch(next.filters, 1, 20)).toMatchObject({
      events: ["checkedOut", "renewed"],
      cardNumber: "77",
    });
  });

  test("only the backend's answer history.patron_not_found means that no patron has the card number (step 10)", () => {
    expect(
      isNoPatron({
        kind: "problem",
        status: 404,
        title: "Patron not found",
        detail: "No patron has this card number.",
        code: "history.patron_not_found",
      }),
    ).toBe(true);
    expect(
      isNoPatron({
        kind: "problem",
        status: 400,
        title: "Invalid dates",
        code: "history.invalid_date_range",
      }),
    ).toBe(false);
    expect(
      isNoPatron({ kind: "problem", status: 404, title: "Not found" }),
    ).toBe(false);
    expect(isNoPatron({ kind: "no-answer" })).toBe(false);
    expect(isNoPatron({ kind: "internal", status: 503 })).toBe(false);
  });
});
