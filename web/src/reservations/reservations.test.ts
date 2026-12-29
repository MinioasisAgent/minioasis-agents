import { describe, expect, test } from "vitest";
import type { Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { notLoaded } from "@/lib/load";
import type { TitleSearchResult } from "@/titles/answers";
import type {
  PatronReservation,
  PlacedReservation,
  ReadyReservation,
  ReservationToFetch,
} from "./answers";
import {
  actionView,
  cancelledLine,
  cancelQuestion,
  findTitlesPageSize,
  foundTitlesLine,
  foundTitlesView,
  nextFoundTitles,
  noFoundTitles,
  readyRows,
  readyTotalLine,
  reservationRows,
  reservationsHeading,
  reservedLine,
  searchesFor,
  setAsideLine,
  setAsideQuestion,
  stateText,
  toFetchRows,
  toFetchTotalLine,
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
      reservationRows([
        ready,
        queued,
        { ...settingAside, titleId: null, title: null },
      ]),
    ).toEqual([
      {
        id: "18",
        number: 1,
        title: "Matilda",
        titleLink: { link: "/titles/234", text: "Matilda" },
        reservedOn: "2026-12-01",
        state: "Ready for pickup until 2026-12-14 (MO-0001)",
        cancellable: false,
      },
      {
        id: "17",
        number: 2,
        title: "The Little Prince",
        titleLink: { link: "/titles/233", text: "The Little Prince" },
        reservedOn: "2026-12-11",
        state: "Number 2 in the queue",
        cancellable: true,
      },
      {
        id: "19",
        number: 3,
        title: "—",
        titleLink: { link: undefined, text: "—" },
        reservedOn: "2026-12-01",
        state: "Being set aside",
        cancellable: false,
      },
    ]);
  });

  test("the heading counts the reservations once a list has loaded, and not after a failure", () => {
    expect(reservationsHeading(notLoaded)).toBe("Reservations");
    expect(
      reservationsHeading({
        state: "loaded",
        data: { reservations: [queued, ready] },
      }),
    ).toBe("Reservations (2)");
    expect(
      reservationsHeading({ state: "failed", failure: { kind: "no-answer" } }),
    ).toBe("Reservations");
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
        onShelfCount: 1100,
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
            titleLink: { link: undefined, text: "—" },
            author: "An author",
            isbn: "—",
            copies: "1,200",
          },
          {
            id: "2",
            title: "Title 2",
            titleLink: { link: "/titles/2", text: "Title 2" },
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

const placed: PlacedReservation = { ...queued, copyOnShelf: false };

describe("Reserve and Cancel (steps 3 to 6)", () => {
  test("a placed reservation names the title and the patron's place in the queue", () => {
    expect(reservedLine(placed, "Pressed title")).toBe(
      "Reserved: The Little Prince. The patron is number 2 in the queue.",
    );
    expect(reservedLine({ ...placed, title: null }, "Pressed title")).toBe(
      "Reserved: Pressed title. The patron is number 2 in the queue.",
    );
  });

  test("with a copy on the shelf, the line tells staff to fetch it and press Set aside", () => {
    expect(reservedLine({ ...placed, copyOnShelf: true }, "")).toBe(
      'Reserved: The Little Prince. The patron is number 2 in the queue. A copy is on the shelf. Fetch it, then press "Set aside" on the page "Ready for pickup".',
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
      actionView({ ok: true, data: placed }, (data) => reservedLine(data, "")),
    ).toEqual({
      kind: "done",
      line: "Reserved: The Little Prince. The patron is number 2 in the queue.",
    });
  });

  test.each([
    [400, "reservations.invalid_identifier"],
    [404, "reservations.title_not_found"],
    [404, "reservations.not_found"],
    [409, "reservations.already_reserved"],
    [409, "reservations.ready_for_pickup"],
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

  test("a row's title and barcode open the title's page, and the whole \"{name} ({card number})\" opens the patron's page (brief 052, step 4)", () => {
    expect(readyRows([readyBook])).toEqual([
      {
        key: "17",
        title: { link: "/titles/233", text: "The Little Prince" },
        barcode: { link: "/titles/233", text: "MO-0001" },
        patron: { link: "/patrons/42", text: "Mei Ling Tan (0043)" },
        mobile: "0123456789",
        readySince: "2026-12-11",
        lastDay: "2026-12-14",
      },
    ]);
  });

  test("a value that Koha does not hold is a dash, and a dash is never a link (brief 052, rule 2)", () => {
    expect(
      readyRows([
        {
          ...readyBook,
          titleId: null,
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
        title: { link: undefined, text: "—" },
        barcode: { link: undefined, text: "—" },
        patron: { link: undefined, text: "—" },
        mobile: "—",
        readySince: "—",
        lastDay: "—",
      },
    ]);
  });

  test("without a title id, the title and the barcode are plain text (brief 052, rule 2)", () => {
    const [row] = readyRows([{ ...readyBook, titleId: null }]);
    expect(row?.title).toEqual({ link: undefined, text: "The Little Prince" });
    expect(row?.barcode).toEqual({ link: undefined, text: "MO-0001" });
  });
});

const toFetch: ReservationToFetch = {
  titleId: "233",
  title: "The Little Prince",
  barcodes: ["MO-0001", "MO-0002"],
  patron: { id: "42", cardNumber: "43", name: "Mei Ling Tan" },
  reservedOn: "2026-12-26",
};

describe("To fetch from the shelf (steps 11 to 13)", () => {
  test("the total counts titles", () => {
    expect(toFetchTotalLine(0)).toBe("Total: 0 titles");
    expect(toFetchTotalLine(1)).toBe("Total: 1 title");
    expect(toFetchTotalLine(2)).toBe("Total: 2 titles");
  });

  test('a row holds each barcode, and the patron as "{name} ({card number})" with at least four digits, which opens the patron\'s page', () => {
    expect(toFetchRows([toFetch])).toEqual([
      {
        key: "233",
        title: { link: "/titles/233", text: "The Little Prince" },
        copies: [
          {
            barcode: "MO-0001",
            barcodeLink: { link: "/titles/233", text: "MO-0001" },
          },
          {
            barcode: "MO-0002",
            barcodeLink: { link: "/titles/233", text: "MO-0002" },
          },
        ],
        patron: { link: "/patrons/42", text: "Mei Ling Tan (0043)" },
        reservedOn: "2026-12-26",
      },
    ]);
  });

  test("a title or patron that Koha no longer holds is a dash, which is no link", () => {
    const [row] = toFetchRows([{ ...toFetch, title: null, patron: null }]);
    expect(row?.title).toEqual({ link: undefined, text: "—" });
    expect(row?.patron).toEqual({ link: undefined, text: "—" });
  });

  test("Set aside asks with the barcode and the patron", () => {
    expect(setAsideQuestion("MO-0001", "Mei Ling Tan (0043)")).toBe(
      "Set aside MO-0001 for Mei Ling Tan (0043)?",
    );
  });

  test("a copy set aside names its patron and the barcode to put on the reservation shelf", () => {
    expect(
      setAsideLine({
        barcode: "MO-0001",
        patron: { id: "42", cardNumber: "43", name: "Mei Ling Tan" },
      }),
    ).toBe(
      "Set aside for Mei Ling Tan (0043). Put MO-0001 on the reservation shelf.",
    );
  });

  test("without a patron in the answer, the line names only the barcode", () => {
    expect(setAsideLine({ barcode: "MO-0001", patron: null })).toBe(
      "Set aside. Put MO-0001 on the reservation shelf.",
    );
  });

  test.each([
    [404, "reservations.copy_not_found"],
    [409, "reservations.cannot_set_aside"],
  ])(
    "a %i %s after Set aside is a refusal, shown with its title and detail",
    (status, code) => {
      const failure = problem(status, code);
      expect(actionView({ ok: false, failure }, setAsideLine)).toEqual({
        kind: "refused",
        failure,
      });
    },
  );

  test("a server failure after Set aside is a failure, after which staff check the lists", () => {
    const failure: Failure = { kind: "internal", status: 502 };
    expect(actionView({ ok: false, failure }, setAsideLine)).toEqual({
      kind: "failed",
      failure,
    });
  });
});
