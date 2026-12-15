import { describe, expect, test } from "vitest";
import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { TitleSearchResult } from "@/titles/answers";
import {
  isPatronReservation,
  isPatronReservations,
  isReadyReservationPage,
  type PatronReservation,
  type ReadyReservation,
} from "./answers";
import {
  actionView,
  cancelledLine,
  cancelQuestion,
  findTitlesPageSize,
  foundTitlesLine,
  foundTitlesView,
  loadingReady,
  loadingReservations,
  nextFoundTitles,
  nextReady,
  nextReservations,
  noFoundTitles,
  readyPatronCell,
  readyRows,
  readyTotalLine,
  reservationRows,
  reservationsHeading,
  reservedLine,
  searchesFor,
  stateText,
} from "./reservations";

/** Brief 023, part 2: what the tab "Reservations" and the page "Ready for pickup" show. */

const queued: PatronReservation = {
  id: "17",
  titleId: "233",
  title: "The Little Prince",
  reservedOn: "2026-12-11",
  state: "queued",
  queuePosition: 2,
  barcode: null,
  lastDay: null,
};

const ready: PatronReservation = {
  id: "18",
  titleId: "234",
  title: "Matilda",
  reservedOn: "2026-12-01",
  state: "readyForPickup",
  queuePosition: null,
  barcode: "MO-0001",
  lastDay: "2026-12-14",
};

const settingAside: PatronReservation = {
  ...ready,
  id: "19",
  state: "settingAside",
  barcode: null,
  lastDay: null,
};

const problem = (status: number, code: string): Failure => ({
  kind: "problem",
  status,
  title: "A title",
  detail: "A detail.",
  code,
});

describe("the patron's reservations (step 1)", () => {
  test("each state is shown as the brief words it", () => {
    expect(stateText(queued)).toBe("Number 2 in the queue");
    expect(stateText(ready)).toBe(
      "Ready for pickup until 2026-12-14 (MO-0001)",
    );
    expect(stateText(settingAside)).toBe("Being set aside");
  });

  test("a value that the answer does not hold is a dash", () => {
    expect(stateText({ ...queued, queuePosition: null })).toBe(
      "Number — in the queue",
    );
    expect(stateText({ ...ready, barcode: null, lastDay: null })).toBe(
      "Ready for pickup until — (—)",
    );
  });

  test("the rows keep the order of the answer, are numbered from 1, and only a queued reservation has Cancel", () => {
    expect(
      reservationRows([ready, queued, { ...settingAside, title: null }]),
    ).toEqual([
      {
        id: "18",
        number: 1,
        title: "Matilda",
        reservedOn: "2026-12-01",
        state: "Ready for pickup until 2026-12-14 (MO-0001)",
        cancellable: false,
      },
      {
        id: "17",
        number: 2,
        title: "The Little Prince",
        reservedOn: "2026-12-11",
        state: "Number 2 in the queue",
        cancellable: true,
      },
      {
        id: "19",
        number: 3,
        title: "—",
        reservedOn: "2026-12-01",
        state: "Being set aside",
        cancellable: false,
      },
    ]);
  });

  test("the heading counts the reservations once a list has loaded", () => {
    expect(reservationsHeading(loadingReservations)).toBe("Reservations");
    const loaded = nextReservations(loadingReservations, {
      kind: "load-ended",
      outcome: { ok: true, data: { reservations: [queued, ready] } },
    });
    expect(reservationsHeading(loaded)).toBe("Reservations (2)");
    expect(
      reservationsHeading(
        nextReservations(loaded, {
          kind: "load-ended",
          outcome: { ok: false, failure: { kind: "no-answer" } },
        }),
      ),
    ).toBe("Reservations");
  });

  test("while the table loads again, it keeps the rows; after a failure it starts empty", () => {
    const loaded = nextReservations(loadingReservations, {
      kind: "load-ended",
      outcome: { ok: true, data: { reservations: [queued] } },
    });
    expect(nextReservations(loaded, { kind: "load-started" })).toEqual({
      state: "loading",
      reservations: [queued],
    });
    const failed = nextReservations(loaded, {
      kind: "load-ended",
      outcome: { ok: false, failure: { kind: "internal", status: 503 } },
    });
    expect(failed).toEqual({
      state: "failed",
      failure: { kind: "internal", status: 503 },
    });
    expect(nextReservations(failed, { kind: "load-started" })).toEqual(
      loadingReservations,
    );
  });
});

describe("Find a title (step 2)", () => {
  test("an empty field, or one of white space only, searches for nothing", () => {
    expect(searchesFor({ text: "" })).toBe(false);
    expect(searchesFor({ text: "   " })).toBe(false);
    expect(searchesFor({ text: "prince" })).toBe(true);
  });

  test("an advanced search with no filled box searches for nothing (brief 025, step 9)", () => {
    expect(searchesFor({ text: "", form: {} })).toBe(false);
    expect(searchesFor({ text: "", form: { title: "  " } })).toBe(false);
    expect(searchesFor({ text: "", form: { copyStatus: "lost" } })).toBe(true);
  });

  test("shows up to 50 titles (brief 025, step 9)", () => {
    expect(findTitlesPageSize).toBe(50);
  });

  const answer = (
    hasMore: boolean,
    count: number,
  ): Outcome<TitleSearchResult> => ({
    ok: true,
    data: {
      hasMore,
      titles: Array.from({ length: count }, (_, index) => ({
        id: String(index + 1),
        title: index === 0 ? null : `Title ${String(index + 1)}`,
        author: "An author",
        isbn: null,
        materialTypeName: "Book",
        copyCount: 1200,
        lastModified: null,
        checkoutCount: 0,
        lastCheckout: null,
      })),
    },
  });

  test("an emptied field forgets the earlier titles, so new text never shows them", () => {
    const earlier = nextFoundTitles(
      nextFoundTitles(noFoundTitles, { kind: "load-started" }),
      {
        kind: "load-ended",
        view: foundTitlesView("prince", answer(false, 2)),
      },
    );
    expect(earlier.view.kind).toBe("list");
    // While staff type, the earlier rows stay until the new answer arrives.
    expect(nextFoundTitles(earlier, { kind: "load-started" }).view).toBe(
      earlier.view,
    );

    const cleared = nextFoundTitles(earlier, { kind: "cleared" });
    expect(cleared).toEqual(noFoundTitles);
    expect(nextFoundTitles(cleared, { kind: "load-started" })).toEqual({
      view: { kind: "waiting" },
      loading: true,
    });
  });

  test("shows each title with its author, ISBN, and copies, and a dash for a value Koha does not hold", () => {
    const view = foundTitlesView("title", answer(false, 2));
    expect(view).toEqual({
      kind: "list",
      list: {
        text: "title",
        hasMore: false,
        titles: [
          {
            id: "1",
            title: "—",
            author: "An author",
            isbn: "—",
            copies: "1,200",
          },
          {
            id: "2",
            title: "Title 2",
            author: "An author",
            isbn: "—",
            copies: "1,200",
          },
        ],
      },
    });
  });

  test.each([
    [true, 50, "More titles match. Type more words."],
    [false, 50, undefined],
    [false, 0, "No title matches this search."],
  ])(
    "with more titles: %s and %i titles, the line below says %s",
    (hasMore, count, line) => {
      const view = foundTitlesView("t", answer(hasMore, count));
      expect(view.kind).toBe("list");
      if (view.kind === "list") {
        expect(foundTitlesLine(view.list)).toBe(line);
      }
    },
  );

  test("a 400 is shown below the field, and a server failure with Try again", () => {
    expect(
      foundTitlesView("t", {
        ok: false,
        failure: problem(400, "titles.invalid_search"),
      }).kind,
    ).toBe("invalid");
    expect(
      foundTitlesView("t", {
        ok: false,
        failure: { kind: "internal", status: 502 },
      }).kind,
    ).toBe("failed");
  });
});

describe("Reserve and Cancel (steps 3 to 6)", () => {
  test("a placed reservation names the title and the patron's place in the queue", () => {
    expect(reservedLine(queued, "Pressed title")).toBe(
      "Reserved: The Little Prince. The patron is number 2 in the queue.",
    );
    expect(reservedLine({ ...queued, title: null }, "Pressed title")).toBe(
      "Reserved: Pressed title. The patron is number 2 in the queue.",
    );
  });

  test("Cancel asks first, and says what it cancelled", () => {
    expect(cancelQuestion("Matilda")).toBe(
      "Cancel the reservation of Matilda?",
    );
    expect(cancelledLine("Matilda")).toBe("Reservation cancelled: Matilda.");
  });

  test("a success shows its line", () => {
    expect(
      actionView({ ok: true, data: queued }, (data) => reservedLine(data, "")),
    ).toEqual({
      kind: "done",
      line: "Reserved: The Little Prince. The patron is number 2 in the queue.",
    });
  });

  test.each([
    [400, "reservations.invalid_identifier"],
    [404, "reservations.title_not_found"],
    [404, "reservations.not_found"],
    [409, "reservations.copy_on_shelf"],
    [409, "reservations.already_reserved"],
    [409, "reservations.ready_for_pickup"],
    [409, "patrons.late_books_reach_deposit"],
  ])(
    "a %i %s is a refusal, shown with its title and detail",
    (status, code) => {
      const failure = problem(status, code);
      expect(actionView({ ok: false, failure }, () => "")).toEqual({
        kind: "refused",
        failure,
      });
    },
  );

  test.each<Failure>([
    { kind: "internal", status: 500, traceId: "00-abc-00" },
    { kind: "internal", status: 503 },
    { kind: "no-answer" },
  ])(
    "a server failure or no answer is a failure, after which staff check the table",
    (failure) => {
      expect(actionView({ ok: false, failure }, () => "")).toEqual({
        kind: "failed",
        failure,
      });
    },
  );
});

const readyBook: ReadyReservation = {
  id: "17",
  titleId: "233",
  title: "The Little Prince",
  barcode: "MO-0001",
  patron: {
    id: "42",
    cardNumber: "43",
    name: "Mei Ling Tan",
    mobile: "0123456789",
  },
  readySince: "2026-12-11",
  lastDay: "2026-12-14",
};

describe("Ready for pickup (steps 7 to 9)", () => {
  test("the total counts books", () => {
    expect(readyTotalLine(0)).toBe("Total: 0 books");
    expect(readyTotalLine(1)).toBe("Total: 1 book");
    expect(readyTotalLine(1284)).toBe("Total: 1,284 books");
  });

  test("a row shows the patron's name as the link to the patron's page, then the card number", () => {
    expect(readyRows([readyBook])).toEqual([
      {
        key: "17",
        title: "The Little Prince",
        barcode: "MO-0001",
        patron: { link: "/patrons/42", name: "Mei Ling Tan", card: " (0043)" },
        mobile: "0123456789",
        readySince: "2026-12-11",
        lastDay: "2026-12-14",
      },
    ]);
  });

  test("a value that Koha does not hold is a dash, and a row without a patron has no link", () => {
    expect(
      readyRows([
        {
          ...readyBook,
          title: null,
          barcode: null,
          patron: null,
          readySince: null,
          lastDay: null,
        },
      ]),
    ).toEqual([
      {
        key: "17",
        title: "—",
        barcode: "—",
        patron: { link: undefined, name: "—", card: "" },
        mobile: "—",
        readySince: "—",
        lastDay: "—",
      },
    ]);
  });

  test("a patron without a name is linked by the card number; without either, by a dash", () => {
    const patron = { id: "7", cardNumber: "1043", name: " ", mobile: null };
    expect(readyPatronCell(patron)).toEqual({
      link: "/patrons/7",
      name: "1043",
      card: "",
    });
    expect(readyPatronCell({ ...patron, cardNumber: null })).toEqual({
      link: "/patrons/7",
      name: "—",
      card: "",
    });
    expect(
      readyPatronCell({ ...patron, name: "Ali", cardNumber: null }).card,
    ).toBe("");
  });

  test("a loaded page keeps its query and total; while the next loads, the table keeps it", () => {
    const loaded = nextReady(loadingReady, {
      kind: "load-ended",
      query: { page: 2, pageSize: 10 },
      outcome: { ok: true, data: { total: 11, reservations: [readyBook] } },
    });
    expect(loaded).toEqual({
      state: "loaded",
      shown: { page: 2, pageSize: 10, total: 11, reservations: [readyBook] },
    });
    expect(nextReady(loaded, { kind: "load-started" })).toEqual({
      state: "loading",
      shown: loaded.state === "loaded" ? loaded.shown : undefined,
    });
    const failed = nextReady(loaded, {
      kind: "load-ended",
      query: { page: 2, pageSize: 10 },
      outcome: { ok: false, failure: { kind: "no-answer" } },
    });
    expect(failed.state).toBe("failed");
    expect(nextReady(failed, { kind: "load-started" })).toEqual(loadingReady);
  });
});

describe("the shape of the answers", () => {
  test("the contract's examples are usable", () => {
    expect(isPatronReservations({ reservations: [queued, ready] })).toBe(true);
    expect(isPatronReservation(settingAside)).toBe(true);
    expect(
      isReadyReservationPage({ total: 1, reservations: [readyBook] }),
    ).toBe(true);
    expect(
      isReadyReservationPage({
        total: 0,
        reservations: [{ ...readyBook, patron: null }],
      }),
    ).toBe(true);
  });

  test.each([
    ["an unknown state", { ...queued, state: "suspended" }],
    ["a place that is not whole", { ...queued, queuePosition: 1.5 }],
    ["no date", { ...queued, reservedOn: null }],
  ])("a reservation with %s is no usable answer", (_, data) => {
    expect(isPatronReservation(data)).toBe(false);
  });

  test.each([
    ["no total", { reservations: [] }],
    [
      "a patron without a name",
      {
        total: 1,
        reservations: [
          { ...readyBook, patron: { id: "1", cardNumber: null, mobile: null } },
        ],
      },
    ],
  ])("a page with %s is no usable answer", (_, data) => {
    expect(isReadyReservationPage(data)).toBe(false);
  });
});
