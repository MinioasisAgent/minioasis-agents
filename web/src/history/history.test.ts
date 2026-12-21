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
  enterTexts,
  noMatch,
  cardNumberHint,
  titleHint,
  barcodeHint,
  titleMaxLength,
  barcodeMaxLength,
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
      title: null,
      barcode: null,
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
          title: "harry chamber",
          barcode: "B000123",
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
      title: "harry chamber",
      barcode: "B000123",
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
    expect(sameFilters(noFilters, { ...noFilters, title: "harry" })).toBe(
      false,
    );
    expect(sameFilters(noFilters, { ...noFilters, barcode: "B1" })).toBe(false);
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
    title: "",
    barcode: "",
  };
  // Enter with only "Card number" filled in.
  const enterCardNumber = (filters: HistoryFilters, cardNumber: string) =>
    enterTexts(filters, { cardNumber, title: "", barcode: "" });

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

  test("only the backend's answer history.patron_not_found means that no patron has the card number (step 10)", () => {
    expect(
      noMatch({
        kind: "problem",
        status: 404,
        title: "Patron not found",
        detail: "No patron has this card number.",
        code: "history.patron_not_found",
      }),
    ).toEqual({ field: "card", text: "No patron has this card number." });
    expect(
      noMatch({
        kind: "problem",
        status: 400,
        title: "Invalid dates",
        code: "history.invalid_date_range",
      }),
    ).toBeUndefined();
    expect(
      noMatch({ kind: "problem", status: 404, title: "Not found" }),
    ).toBeUndefined();
    expect(noMatch({ kind: "no-answer" })).toBeUndefined();
    expect(noMatch({ kind: "internal", status: 503 })).toBeUndefined();
  });
});

describe("the fields Title and Barcode (brief 053, part 2)", () => {
  const chosen: HistoryFilters = {
    events: ["checkedOut"],
    order: "oldestFirst",
    from: "2026-12-01",
    to: "2026-12-13",
    cardNumber: "",
    title: "",
    barcode: "",
  };

  test("the fields start empty, with their lines under them and their limits (step 1)", () => {
    expect(noFilters.title).toBe("");
    expect(noFilters.barcode).toBe("");
    expect(titleHint).toBe("Every word must be in the title.");
    expect(barcodeHint).toBe("The barcode of one copy.");
    expect(titleMaxLength).toBe(100);
    expect(barcodeMaxLength).toBe(32);
  });

  test("Enter sends the trimmed text of each of the three fields, and null for an empty one (rule 6)", () => {
    const entered = enterTexts(chosen, {
      cardNumber: " 0123 ",
      title: "  harry chamber\t",
      barcode: "\nB000123 ",
    });
    if (entered.kind !== "applied") throw new Error("not applied");
    // Enter keeps the other filters.
    expect(historySearch(entered.filters, 1, 20)).toEqual({
      events: ["checkedOut"],
      order: "oldestFirst",
      from: "2026-12-01",
      to: "2026-12-13",
      cardNumber: "0123",
      title: "harry chamber",
      barcode: "B000123",
      page: 1,
      pageSize: 20,
    });

    const onlyTitle = enterTexts(chosen, {
      cardNumber: "",
      title: "harry",
      barcode: "   ",
    });
    if (onlyTitle.kind !== "applied") throw new Error("not applied");
    expect(historySearch(onlyTitle.filters, 1, 20)).toMatchObject({
      cardNumber: null,
      title: "harry",
      barcode: null,
    });
  });

  test("Enter with a card number that is not digits sends nothing, whatever the title and the barcode (brief 049, step 9)", () => {
    expect(
      enterTexts(chosen, { cardNumber: "12a", title: "harry", barcode: "B1" }),
    ).toEqual({ kind: "not-digits" });
  });

  test("the texts applied with Enter are sent while the other filters and the page change, until Enter again (rule 6 and step 6)", () => {
    const entered = enterTexts(chosen, {
      cardNumber: "0123",
      title: "harry",
      barcode: "B1",
    });
    if (entered.kind !== "applied") throw new Error("not applied");
    // A change of Event, Order, or a date keeps the texts, as the page makes
    // each change on the filters that hold them.
    const later: HistoryFilters = {
      ...entered.filters,
      events: ["checkedOut", "renewed"],
      order: "newestFirst",
      to: "",
    };
    for (const page of [1, 4]) {
      expect(historySearch(later, page, 20)).toMatchObject({
        cardNumber: "0123",
        title: "harry",
        barcode: "B1",
      });
    }
    // Enter again applies the fields as they are now; an empty one no longer filters.
    const next = enterTexts(later, {
      cardNumber: "77",
      title: "",
      barcode: "B2",
    });
    if (next.kind !== "applied") throw new Error("not applied");
    expect(historySearch(next.filters, 1, 20)).toMatchObject({
      events: ["checkedOut", "renewed"],
      cardNumber: "77",
      title: null,
      barcode: "B2",
    });
  });

  test.each([
    [
      404,
      "history.copy_not_found",
      "Copy not found",
      "No copy matches this title and barcode.",
    ],
    [
      400,
      "history.too_many_copies",
      "Too many copies",
      "More than 50 copies match. Type more words of the title.",
    ],
  ])(
    "the answer %i %s shows its detail under the filters, and no rows (rule 7, steps 7 and 8)",
    (status, code, title, detail) => {
      expect(noMatch({ kind: "problem", status, title, detail, code })).toEqual(
        { field: "copies", text: detail },
      );
      // Without a detail, the title shows.
      expect(noMatch({ kind: "problem", status, title, code })).toEqual({
        field: "copies",
        text: title,
      });
      expect(historyTotalLine(0)).toBe("Total: 0 events");
    },
  );

  test("the same codes with another status are not these answers", () => {
    expect(
      noMatch({
        kind: "problem",
        status: 400,
        title: "Copy not found",
        code: "history.copy_not_found",
      }),
    ).toBeUndefined();
    expect(
      noMatch({
        kind: "problem",
        status: 404,
        title: "Too many copies",
        code: "history.too_many_copies",
      }),
    ).toBeUndefined();
  });
});
