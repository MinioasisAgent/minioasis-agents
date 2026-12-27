import { describe, expect, test, vi } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { dash } from "@/patrons/display";
import type { BookReturn, RecentReturn } from "./answers";
import {
  createReturnSender,
  damagedAfterPress,
  formatDate,
  lateByLine,
  markedDamagedLine,
  mayHaveBeenReturnedDamagedHomeSentence,
  mayHaveBeenReturnedDamagedSentence,
  mayHaveBeenReturnedHomeSentence,
  mayHaveBeenReturnedSentence,
  formatDateTime,
  reloadsReturns,
  reservationLine,
  returnedPanel,
  returnRows,
  returnView,
  type ReturnView,
} from "./returns";

const bookReturn: BookReturn = {
  bibliographicRecordId: "12",
  barcode: "30001",
  title: "The Little Prince",
  returnedAt: "2026-12-08T10:15:00+08:00",
  dueDate: "2026-12-20T23:59:00+08:00",
  patron: { id: "42", cardNumber: "43", name: "Mei Ling Tan" },
  reservation: null,
  daysLate: 0,
  damaged: false,
};

const recent: RecentReturn = {
  bibliographicRecordId: "12",
  barcode: "30001",
  title: "The Little Prince",
  returnedAt: "2026-12-08T10:15:00+08:00",
  dueDate: "2026-12-20T23:59:00+08:00",
  patron: { id: "42", cardNumber: "1043", name: "Mei Ling Tan" },
  daysLate: 0,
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
  const damagedSent: boolean[] = [];
  const answers: ((outcome: Outcome<BookReturn>) => void)[] = [];
  const send = vi.fn((barcode: string, damaged: boolean) => {
    sent.push(barcode);
    damagedSent.push(damaged);
    return new Promise<Outcome<BookReturn>>((resolve) => {
      answers.push(resolve);
    });
  });
  return { send, sent, damagedSent, answers };
}

describe("a press of Enter or Check in", () => {
  test.each(["", " ", "\t \n"])(
    "%j sends nothing and shows the empty box message",
    (text) => {
      const { send } = controlledSend();
      const press = createReturnSender(send);

      expect(press(text, false).kind).toBe("empty");
      expect(send).not.toHaveBeenCalled();
    },
  );

  test("sends the barcode as staff typed it", () => {
    const { send, sent } = controlledSend();
    const press = createReturnSender(send);

    expect(press(" 30001 ", false).kind).toBe("sent");
    expect(sent).toEqual([" 30001 "]);
  });

  test("a second Enter before the answer arrives sends nothing", async () => {
    const { send, sent, answers } = controlledSend();
    const press = createReturnSender(send);

    const first = press("30001", false);
    expect(press("30002", false).kind).toBe("ignored");
    expect(press("", false).kind).toBe("ignored");
    expect(sent).toEqual(["30001"]);

    answers[0]?.({ ok: true, data: bookReturn });
    if (first.kind !== "sent") throw new Error("not sent");
    await first.answer;

    expect(press("30002", false).kind).toBe("sent");
    expect(sent).toEqual(["30001", "30002"]);
  });

  test("a failed return also lets the next Enter send", async () => {
    const { send, sent, answers } = controlledSend();
    const press = createReturnSender(send);

    const first = press("30001", false);
    answers[0]?.({ ok: false, failure: noAnswer });
    if (first.kind !== "sent") throw new Error("not sent");
    expect((await first.answer).kind).toBe("failed");

    expect(press("30001", false).kind).toBe("sent");
    expect(sent).toEqual(["30001", "30001"]);
  });
});

describe("the result panel", () => {
  test("a return shows the title, barcode, patron, and due date, and reloads the list", () => {
    const view = returnView({ ok: true, data: bookReturn }, false);

    expect(view.kind).toBe("returned");
    expect(reloadsReturns(view)).toBe(true);
    expect(returnedPanel(bookReturn, "Asia/Kuala_Lumpur")).toEqual({
      tone: "on-time",
      heading: "Checked in",
      notes: [],
      rows: [
        {
          label: "Title",
          value: { link: "/titles/12", text: "The Little Prince" },
        },
        { label: "Barcode", value: { link: "/titles/12", text: "30001" } },
        {
          label: "Patron",
          value: { link: "/patrons/42", text: "Mei Ling Tan (0043)" },
        },
        { label: "Due date", value: { link: undefined, text: "2026-12-20" } },
      ],
      reservation: undefined,
    });
  });

  test("a value that Koha does not hold is a dash, which is never a link (brief 052, rule 2)", () => {
    const panel = returnedPanel(
      { ...bookReturn, title: null, patron: null },
      "UTC",
    );

    expect(panel.rows).toEqual([
      { label: "Title", value: { link: undefined, text: dash } },
      { label: "Barcode", value: { link: "/titles/12", text: "30001" } },
      { label: "Patron", value: { link: undefined, text: dash } },
      { label: "Due date", value: { link: undefined, text: "2026-12-20" } },
    ]);
  });

  test("a book set aside for a reader names the reader and card number, which open the reader's page (brief 052, decision 5)", () => {
    expect(
      reservationLine({
        setAside: true,
        errorCode: null,
        traceId: null,
        reader: { id: "57", cardNumber: "219", name: "Zhi Hao Wang" },
      }),
    ).toEqual({
      kind: "set-aside",
      parts: [
        { link: undefined, text: "Reserved for " },
        { link: "/patrons/57", text: "Zhi Hao Wang (0219)" },
        { link: undefined, text: ". Put it on the reservation shelf." },
      ],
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
      parts: [
        { link: undefined, text: "Reserved. Put it on the reservation shelf." },
      ],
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
      "Check-in refused",
      "The book with barcode 30001 was not checked in. Tell the maintainer.",
    ),
    problem(
      400,
      "Invalid barcode",
      "The barcode must have from 1 to 32 characters.",
    ),
  ])(
    "$title shows the title and detail and does not reload the list",
    (failure) => {
      const view = returnView({ ok: false, failure }, false);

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
      const view = returnView({ ok: false, failure }, false);

      expect(view).toEqual({
        kind: "failed",
        failure,
        sentence: mayHaveBeenReturnedSentence,
      });
      expect(reloadsReturns(view)).toBe(true);
    },
  );
});

describe("names, card numbers, and dates", () => {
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

describe("Recent check-ins", () => {
  test("each row carries the title's number for the cover, and shows the date and time, title, barcode, patron, and due date", () => {
    expect(returnRows([recent], "Asia/Kuala_Lumpur")).toEqual([
      {
        key: expect.any(String) as string,
        titleId: "12",
        returnedAt: "2026-12-08 10:15",
        title: { link: "/titles/12", text: "The Little Prince" },
        barcode: { link: "/titles/12", text: "30001" },
        patron: { link: "/patrons/42", text: "Mei Ling Tan (1043)" },
        dueDate: "2026-12-20",
        late: false,
      },
    ]);
  });

  test("without a title id, the title and the barcode are plain text (brief 052, rule 2)", () => {
    const [row] = returnRows(
      [{ ...recent, bibliographicRecordId: null }],
      "UTC",
    );

    expect(row?.title).toEqual({ link: undefined, text: "The Little Prince" });
    expect(row?.barcode).toEqual({ link: undefined, text: "30001" });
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
      title: { link: undefined, text: dash },
      barcode: { link: undefined, text: dash },
      patron: { link: undefined, text: dash },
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
});

describe("the Damaged box (brief 044, part 2, steps 2 and 6)", () => {
  test("a press sends the barcode with the state of the box", () => {
    const { send, sent, damagedSent, answers } = controlledSend();
    const press = createReturnSender(send);

    press("30001", true);
    answers[0]?.({ ok: true, data: bookReturn });

    expect(sent).toEqual(["30001"]);
    expect(damagedSent).toEqual([true]);
  });

  test("the box unticks after every return that is sent, and keeps its state when nothing is sent", () => {
    const { send } = controlledSend();
    const press = createReturnSender(send);

    const empty = press(" ", true);
    expect(empty.kind).toBe("empty");
    expect(damagedAfterPress(empty, true)).toBe(true);

    const sent = press("30001", true);
    expect(sent.kind).toBe("sent");
    expect(damagedAfterPress(sent, true)).toBe(false);

    // A press while the return runs sends nothing, so staff's tick for the
    // next book stays.
    const ignored = press("30002", true);
    expect(ignored.kind).toBe("ignored");
    expect(damagedAfterPress(ignored, true)).toBe(true);
  });

  test.each<[string, Outcome<BookReturn>]>([
    ["a return", { ok: true, data: bookReturn }],
    [
      "a refusal",
      {
        ok: false,
        failure: problem(409, "Not on loan", "The book is not on loan."),
      },
    ],
    ["a failure", { ok: false, failure: noAnswer }],
  ])("the box unticks after %s", async (_, outcome) => {
    const { send, answers } = controlledSend();
    const press = createReturnSender(send);

    const pressed = press("30001", true);
    answers[0]?.(outcome);
    if (pressed.kind !== "sent") throw new Error("not sent");
    await pressed.answer;

    expect(damagedAfterPress(pressed, true)).toBe(false);
  });

  test.each<Failure>([
    { kind: "internal", status: 502, traceId: "00-abc-01-00" },
    noAnswer,
  ])(
    "a failure ($kind) after Damaged was ticked says that the book may have been returned and marked damaged",
    async (failure) => {
      const { send, answers } = controlledSend();
      const press = createReturnSender(send);

      const pressed = press("30001", true);
      answers[0]?.({ ok: false, failure });
      if (pressed.kind !== "sent") throw new Error("not sent");

      expect(await pressed.answer).toEqual({
        kind: "failed",
        failure,
        sentence: mayHaveBeenReturnedDamagedSentence,
      });
      expect(mayHaveBeenReturnedDamagedSentence).toBe(
        "The book may have been checked in and marked damaged. Look for it in Recent check-ins. If it is not there, tick Damaged and scan it again.",
      );
    },
  );

  test("a failure without the tick keeps the sentence of brief 008", () => {
    expect(returnView({ ok: false, failure: noAnswer }, false)).toEqual({
      kind: "failed",
      failure: noAnswer,
      sentence: mayHaveBeenReturnedSentence,
    });
  });

  test("a refusal after Damaged was ticked adds no sentence", () => {
    const failure = problem(409, "Not on loan", "The book is not on loan.");

    expect(returnView({ ok: false, failure }, true)).toEqual({
      kind: "refused",
      failure,
    });
  });
});

describe("the colour of the panel Checked in (brief 044, part 2, steps 3 and 4)", () => {
  test.each([
    [0, false, "on-time", "Checked in", []],
    [0, true, "damaged", "Checked in", ["The copy is marked damaged."]],
    [1, false, "late", "Checked in late", ["Late by 1 day."]],
    [
      3,
      true,
      "late",
      "Checked in late",
      ["Late by 3 days.", "The copy is marked damaged."],
    ],
  ])(
    "daysLate %i and damaged %s give the tone %s, the heading %s, and the lines %j",
    (daysLate, damaged, tone, heading, notes) => {
      const panel = returnedPanel(
        { ...bookReturn, daysLate, damaged },
        "Asia/Kuala_Lumpur",
      );

      expect(panel).toMatchObject({ tone, heading, notes });
      // The panel's other lines do not change.
      expect(panel.rows).toEqual(
        returnedPanel(bookReturn, "Asia/Kuala_Lumpur").rows,
      );
    },
  );

  test("the extra lines read as the brief says", () => {
    expect(lateByLine(1)).toBe("Late by 1 day.");
    expect(lateByLine(2)).toBe("Late by 2 days.");
    expect(markedDamagedLine).toBe("The copy is marked damaged.");
  });
});

describe("late rows of Recent check-ins (brief 044, part 2, step 7)", () => {
  test("only a return with daysLate above 0 is late", () => {
    const rows = returnRows(
      [
        { ...recent, daysLate: 2 },
        { ...recent, daysLate: 0 },
      ],
      "UTC",
    );

    expect(rows.map((row) => row.late)).toEqual([true, false]);
  });
});

describe("the tab Check in of the patron's page (brief 017, part 2, step 13)", () => {
  /** Presses once on the tab with `outcome` as the answer, and returns the panel's view. */
  async function pressOnTab(
    outcome: Outcome<BookReturn>,
    damaged: boolean,
  ): Promise<ReturnView> {
    const press = createReturnSender(() => Promise.resolve(outcome), "patron");
    const pressed = press("30001", damaged);
    if (pressed.kind !== "sent") throw new Error("not sent");
    return pressed.answer;
  }

  test.each([
    [false, mayHaveBeenReturnedHomeSentence],
    [true, mayHaveBeenReturnedDamagedHomeSentence],
  ])(
    "after a server failure with Damaged %s, the panel sends staff to Recent check-ins on the page Check in, and the page reloads",
    async (damaged, sentence) => {
      const failure: Failure = {
        kind: "internal",
        status: 502,
        traceId: "00-abc-01-00",
      };

      const view = await pressOnTab({ ok: false, failure }, damaged);

      expect(view).toEqual({ kind: "failed", failure, sentence });
      expect(reloadsReturns(view)).toBe(true);
    },
  );

  test("a check-in of a book lent to another patron shows that patron, and the page reloads", async () => {
    const other = { id: "77", cardNumber: "88", name: "Ah Kow Lim" };

    const view = await pressOnTab(
      { ok: true, data: { ...bookReturn, patron: other } },
      false,
    );

    expect(view).toEqual({
      kind: "returned",
      bookReturn: { ...bookReturn, patron: other },
    });
    expect(reloadsReturns(view)).toBe(true);
  });

  test("a refusal changed no loan, so the page does not reload", async () => {
    const failure = problem(
      409,
      "Not on loan",
      "The book with barcode 30001 is not on loan.",
    );

    const view = await pressOnTab({ ok: false, failure }, true);

    expect(view).toEqual({ kind: "refused", failure });
    expect(reloadsReturns(view)).toBe(false);
  });
});
