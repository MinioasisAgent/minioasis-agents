import { describe, expect, test, vi } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { dash } from "@/patrons/display";
import {
  isBookReturn,
  isRecentReturnPage,
  type BookReturn,
  type RecentReturn,
} from "./answers";
import {
  createReturnSender,
  formatDate,
  formatDateTime,
  loadingReturns,
  nextReturns,
  personText,
  reloadsReturns,
  reservationLine,
  returnedPanel,
  returnRows,
  returnView,
  type ReturnsList,
} from "./returns";

const bookReturn: BookReturn = {
  bibliographicRecordId: "12",
  barcode: "30001",
  title: "The Little Prince",
  returnedAt: "2026-12-08T10:15:00+08:00",
  dueDate: "2026-12-20T23:59:00+08:00",
  patron: { id: "42", cardNumber: "43", name: "Mei Ling Tan" },
  reservation: null,
};

const recent: RecentReturn = {
  bibliographicRecordId: "12",
  barcode: "30001",
  title: "The Little Prince",
  returnedAt: "2026-12-08T10:15:00+08:00",
  dueDate: "2026-12-20T23:59:00+08:00",
  patron: { id: "42", cardNumber: "1043", name: "Mei Ling Tan" },
};

const problem = (status: number, title: string, detail: string): Failure => ({
  kind: "problem",
  status,
  title,
  detail,
  code: "returns.not_on_loan",
});

/** A send whose answers the test resolves by hand. */
function controlledSend() {
  const sent: string[] = [];
  const answers: ((outcome: Outcome<BookReturn>) => void)[] = [];
  const send = vi.fn((barcode: string) => {
    sent.push(barcode);
    return new Promise<Outcome<BookReturn>>((resolve) => {
      answers.push(resolve);
    });
  });
  return { send, sent, answers };
}

describe("a press of Enter or Return", () => {
  test.each(["", " ", "\t \n"])(
    "%j sends nothing and shows the empty box message",
    (text) => {
      const { send } = controlledSend();
      const press = createReturnSender(send);

      expect(press(text).kind).toBe("empty");
      expect(send).not.toHaveBeenCalled();
    },
  );

  test("sends the barcode as staff typed it", () => {
    const { send, sent } = controlledSend();
    const press = createReturnSender(send);

    expect(press(" 30001 ").kind).toBe("sent");
    expect(sent).toEqual([" 30001 "]);
  });

  test("a second Enter before the answer arrives sends nothing", async () => {
    const { send, sent, answers } = controlledSend();
    const press = createReturnSender(send);

    const first = press("30001");
    expect(press("30002").kind).toBe("ignored");
    expect(press("").kind).toBe("ignored");
    expect(sent).toEqual(["30001"]);

    answers[0]?.({ ok: true, data: bookReturn });
    if (first.kind !== "sent") throw new Error("not sent");
    await first.answer;

    expect(press("30002").kind).toBe("sent");
    expect(sent).toEqual(["30001", "30002"]);
  });

  test("a failed return also lets the next Enter send", async () => {
    const { send, sent, answers } = controlledSend();
    const press = createReturnSender(send);

    const first = press("30001");
    answers[0]?.({ ok: false, failure: noAnswer });
    if (first.kind !== "sent") throw new Error("not sent");
    expect((await first.answer).kind).toBe("failed");

    expect(press("30001").kind).toBe("sent");
    expect(sent).toEqual(["30001", "30001"]);
  });
});

describe("the result panel", () => {
  test("a return shows the title, barcode, patron, and due date, and reloads the list", () => {
    const view = returnView({ ok: true, data: bookReturn });

    expect(view.kind).toBe("returned");
    expect(reloadsReturns(view)).toBe(true);
    expect(returnedPanel(bookReturn, "Asia/Kuala_Lumpur")).toEqual({
      rows: [
        { label: "Title", value: "The Little Prince" },
        { label: "Barcode", value: "30001" },
        { label: "Patron", value: "Mei Ling Tan (0043)" },
        { label: "Due date", value: "2026-12-20" },
      ],
      reservation: undefined,
    });
  });

  test("a value that Koha does not hold is a dash", () => {
    const panel = returnedPanel(
      { ...bookReturn, title: null, patron: null },
      "UTC",
    );

    expect(panel.rows).toEqual([
      { label: "Title", value: dash },
      { label: "Barcode", value: "30001" },
      { label: "Patron", value: dash },
      { label: "Due date", value: "2026-12-20" },
    ]);
  });

  test("a book set aside for a reader names the reader and card number", () => {
    expect(
      reservationLine({
        setAside: true,
        errorCode: null,
        traceId: null,
        reader: { id: "57", cardNumber: "219", name: "Zhi Hao Wang" },
      }),
    ).toEqual({
      kind: "set-aside",
      text: "Reserved for Zhi Hao Wang (0219). Put it on the reservation shelf.",
    });
  });

  test("a book set aside without a reader's name says only Reserved", () => {
    expect(
      reservationLine({
        setAside: true,
        errorCode: null,
        traceId: null,
        reader: null,
      }),
    ).toEqual({
      kind: "set-aside",
      text: "Reserved. Put it on the reservation shelf.",
    });
  });

  test("a reservation not set aside is an internal error with the trace identifier", () => {
    expect(
      reservationLine({
        setAside: false,
        errorCode: "returns.reservation_not_set_aside",
        traceId: "00-abc-01-00",
        reader: null,
      }),
    ).toEqual({
      kind: "not-set-aside",
      text: "Internal Error: returns.reservation_not_set_aside. Trace ID 00-abc-01-00. Tell the maintainer.",
    });
  });

  test("no reservation adds no line", () => {
    expect(reservationLine(null)).toBeUndefined();
  });

  test.each([
    problem(409, "Not on loan", "The book with barcode 30001 is not on loan."),
    problem(404, "Book not found", "No book has the barcode 30001."),
    problem(
      409,
      "Return refused",
      "Koha did not return the book with barcode 30001. Tell the maintainer.",
    ),
    problem(
      400,
      "Invalid barcode",
      "The barcode must have from 1 to 32 characters.",
    ),
  ])(
    "$title shows the title and detail and does not reload the list",
    (failure) => {
      const view = returnView({ ok: false, failure });

      expect(view).toEqual({ kind: "refused", failure });
      expect(reloadsReturns(view)).toBe(false);
    },
  );

  test.each<Failure>([
    { kind: "internal", status: 502, traceId: "00-abc-01-00" },
    { kind: "internal", status: 500 },
    noAnswer,
  ])(
    "a server failure ($kind) may have returned the book, so the list reloads",
    (failure) => {
      const view = returnView({ ok: false, failure });

      expect(view).toEqual({ kind: "failed", failure });
      expect(reloadsReturns(view)).toBe(true);
    },
  );
});

describe("names, card numbers, and dates", () => {
  test.each([
    [{ id: "1", cardNumber: "7", name: "Mei Ling Tan" }, "Mei Ling Tan (0007)"],
    [{ id: "1", cardNumber: "A-12", name: "Tan" }, "Tan (A-12)"],
    [{ id: "1", cardNumber: null, name: "Tan" }, "Tan"],
    [{ id: "1", cardNumber: "12345", name: "" }, "12345"],
    [{ id: "1", cardNumber: null, name: "" }, dash],
    [null, dash],
  ])("%j is shown as %j", (person, text) => {
    expect(personText(person)).toBe(text);
  });

  test("a date and time is shown in the browser's time zone", () => {
    expect(
      formatDateTime("2026-12-08T10:15:00+08:00", "Asia/Kuala_Lumpur"),
    ).toBe("2026-12-08 10:15");
    expect(formatDateTime("2026-12-08T01:05:00+08:00", "UTC")).toBe(
      "2026-12-07 17:05",
    );
    expect(formatDateTime("2026-12-08T00:00:00Z", "UTC")).toBe(
      "2026-12-08 00:00",
    );
  });

  test("a due date shows only the date, in the browser's time zone", () => {
    expect(formatDate("2026-12-20T23:59:00+08:00", "Asia/Kuala_Lumpur")).toBe(
      "2026-12-20",
    );
    expect(formatDate("2026-12-20T03:00:00+08:00", "UTC")).toBe("2026-12-19");
  });
});

describe("Recent returns", () => {
  test("each row carries the title's number for the cover, and shows the date and time, title, barcode, patron, and due date", () => {
    expect(returnRows([recent], "Asia/Kuala_Lumpur")).toEqual([
      {
        key: expect.any(String) as string,
        titleId: "12",
        returnedAt: "2026-12-08 10:15",
        title: "The Little Prince",
        barcode: "30001",
        patron: "Mei Ling Tan (1043)",
        dueDate: "2026-12-20",
      },
    ]);
  });

  test("a book or patron that Koha no longer holds is shown as a dash", () => {
    const [row] = returnRows(
      [
        {
          ...recent,
          bibliographicRecordId: null,
          barcode: null,
          title: null,
          patron: null,
        },
      ],
      "UTC",
    );

    expect(row).toMatchObject({
      titleId: null,
      title: dash,
      barcode: dash,
      patron: dash,
    });
  });

  test("rows keep the order of the answer and have distinct keys", () => {
    const rows = returnRows([recent, recent], "UTC");

    expect(new Set(rows.map((row) => row.key)).size).toBe(2);
  });

  test("a new return on top leaves the keys of the earlier rows unchanged, so that their covers are not loaded again", () => {
    const earlier = returnRows([recent], "UTC");
    const newer: RecentReturn = {
      ...recent,
      barcode: "30002",
      returnedAt: "2026-12-08T10:20:00+08:00",
    };

    const after = returnRows([newer, recent], "UTC");

    expect(after[1]?.key).toBe(earlier[0]?.key);
    expect(after[0]?.key).not.toBe(earlier[0]?.key);
  });

  const query = { page: 2, pageSize: 20 };

  test("a loaded page keeps its page number and size, for the # column and the paging line", () => {
    expect(
      nextReturns(loadingReturns, {
        kind: "load-ended",
        query,
        outcome: { ok: true, data: { total: 57, returns: [recent] } },
      }),
    ).toEqual({
      state: "loaded",
      shown: { page: 2, pageSize: 20, total: 57, returns: [recent] },
    });
  });

  test("a reload keeps the page shown until the new page arrives", () => {
    const shown = { page: 2, pageSize: 20, total: 57, returns: [recent] };
    const loaded: ReturnsList = { state: "loaded", shown };

    expect(nextReturns(loaded, { kind: "load-started" })).toEqual({
      state: "loading",
      shown,
    });
    expect(
      nextReturns(loaded, {
        kind: "load-ended",
        query: { page: 1, pageSize: 20 },
        outcome: { ok: true, data: { total: 0, returns: [] } },
      }),
    ).toEqual({
      state: "loaded",
      shown: { page: 1, pageSize: 20, total: 0, returns: [] },
    });
  });

  test("a failed load shows the failure, and Try again starts from an empty table", () => {
    const failed = nextReturns(loadingReturns, {
      kind: "load-ended",
      query,
      outcome: { ok: false, failure: noAnswer },
    });

    expect(failed).toEqual({ state: "failed", failure: noAnswer });
    expect(nextReturns(failed, { kind: "load-started" })).toEqual(
      loadingReturns,
    );
  });
});

describe("the shape of the answers", () => {
  test("a return and a list of the contract's shape are usable", () => {
    expect(
      isBookReturn({
        ...bookReturn,
        reservation: {
          setAside: true,
          errorCode: null,
          traceId: null,
          reader: { id: "57", cardNumber: null, name: "Wang" },
        },
      }),
    ).toBe(true);
    expect(
      isRecentReturnPage({
        total: 2,
        returns: [recent, { ...recent, patron: null }],
      }),
    ).toBe(true);
    expect(isRecentReturnPage({ total: 0, returns: [] })).toBe(true);
  });

  test("an answer of another shape is not usable", () => {
    expect(isBookReturn({ ...bookReturn, reservation: undefined })).toBe(false);
    expect(isBookReturn({ ...bookReturn, barcode: null })).toBe(false);
    expect(isRecentReturnPage([recent])).toBe(false);
    expect(isRecentReturnPage({ returns: [] })).toBe(false);
    expect(isRecentReturnPage({ total: "1", returns: [recent] })).toBe(false);
    expect(
      isRecentReturnPage({
        total: 1,
        returns: [{ ...recent, returnedAt: null }],
      }),
    ).toBe(false);
  });
});
