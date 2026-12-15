import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { dash } from "@/patrons/display";
import type { Loan } from "./answers";
import {
  keepsRenewalBarcode,
  mayHaveBeenRenewedSentence,
  renewAll,
  renewAllButtonText,
  renewAllMessages,
  renewalMessages,
  renewedLine,
  rowButtonText,
  stopsRenewAll,
} from "./renewals";

const loan = (itemId: string, title: string, barcode: string): Loan => ({
  itemId,
  bibliographicRecordId: "1",
  barcode,
  title,
  checkoutDate: "2026-12-01T10:00:00+08:00",
  dueDate: "2026-12-15",
  overdue: false,
  renewals: 0,
  lost: false,
});

const prince = loan("1", "The Little Prince", "MO-0001");
const farm = loan("2", "Animal Farm", "MO-0002");
const dune = loan("3", "Dune", "MO-0003");

const problem = (status: number, code: string, detail?: string): Failure => ({
  kind: "problem",
  status,
  title: `Title of ${code}`,
  ...(detail === undefined ? {} : { detail }),
  code,
});

const internal: Failure = { kind: "internal", status: 502, traceId: "t-1" };

const renewed = (from: Loan): Outcome<Loan> => ({
  ok: true,
  data: { ...from, dueDate: "2026-12-29", renewals: from.renewals + 1 },
});

const refused = (failure: Failure): Outcome<Loan> => ({ ok: false, failure });

describe("one renewal, by a row's Renew or by the tab", () => {
  test("a renewal says the new due date, and the tab clears its field (step 5)", () => {
    const messages = renewalMessages(renewed(prince));

    expect(messages).toEqual({
      kind: "renewed",
      line: "Renewed: The Little Prince (MO-0001), due 2026-12-29.",
    });
    expect(keepsRenewalBarcode(messages)).toBe(false);
  });

  test("the line shows a dash for a title or barcode that Koha does not hold", () => {
    expect(renewedLine({ ...prince, title: null, barcode: "" })).toBe(
      `Renewed: ${dash} (${dash}), due 2026-12-15.`,
    );
  });

  test.each([
    [400, "renewals.invalid_barcode"],
    [404, "renewals.book_not_found"],
    [404, "renewals.not_on_loan"],
    [404, "patrons.not_found"],
    [409, "renewals.limit_reached"],
    [409, "renewals.patron_expired"],
    [409, "renewals.refused"],
    [409, "patrons.late_books_reach_deposit"],
  ])(
    "a %i %s is shown with its title and detail, and the tab keeps the barcode (step 6)",
    (status, code) => {
      const failure = problem(status, code, "Detail.");
      const messages = renewalMessages(refused(failure));

      expect(messages).toEqual({ kind: "refused", failure });
      expect(keepsRenewalBarcode(messages)).toBe(true);
    },
  );

  test.each<[string, Failure]>([
    ["a masked server failure", internal],
    ["no answer", noAnswer],
  ])(
    "after %s the book may have been renewed, so the page says to check its due date (step 7)",
    (_, failure) => {
      const messages = renewalMessages(refused(failure));

      expect(messages).toEqual({ kind: "failed", failure });
      expect(keepsRenewalBarcode(messages)).toBe(true);
    },
  );
});

describe("which answers stop Renew all (step 8)", () => {
  test.each<[string, Failure]>([
    ["a masked server failure", internal],
    ["no answer", noAnswer],
    ["patrons.not_found", problem(404, "patrons.not_found")],
    ["renewals.patron_expired", problem(409, "renewals.patron_expired")],
    ["patrons.terminated", problem(409, "patrons.terminated")],
    ["patrons.owes_deposit", problem(409, "patrons.owes_deposit")],
    [
      "patrons.late_books_reach_deposit",
      problem(409, "patrons.late_books_reach_deposit"),
    ],
    ["an ended sign-in", problem(401, "auth.unauthenticated")],
    [
      "an ended sign-in without a code",
      { kind: "problem", status: 401, title: "Unauthorized" },
    ],
  ])("%s stops it", (_, failure) => {
    expect(stopsRenewAll(failure)).toBe(true);
  });

  test.each([
    [404, "renewals.not_on_loan"],
    [409, "renewals.limit_reached"],
    [409, "renewals.reserved"],
    [409, "renewals.overdue"],
    [409, "renewals.patron_blocked"],
    [409, "renewals.patron_owes"],
    [409, "renewals.too_soon"],
    [409, "renewals.refused"],
  ])(
    "a %i %s concerns one book only, so the next book is tried",
    (status, code) => {
      expect(stopsRenewAll(problem(status, code))).toBe(false);
    },
  );
});

describe("Renew all (step 3)", () => {
  /** Runs Renew all with the answers given for each item, in order, and records what it sent. */
  async function run(
    answers: Record<string, Outcome<Loan>>,
    loans: Loan[] = [prince, farm, dune],
    cancelled: () => boolean = () => false,
  ) {
    const sent: string[] = [];
    const progress: number[] = [];
    const result = await renewAll(
      loans,
      (each) => {
        sent.push(each.itemId);
        return Promise.resolve(answers[each.itemId] ?? renewed(each));
      },
      (n) => {
        progress.push(n);
      },
      cancelled,
    );
    return { sent, progress, result };
  }

  test("renews every book one after another in the order of the table, counting each", async () => {
    const { sent, progress, result } = await run({});

    expect(sent).toEqual(["1", "2", "3"]);
    expect(progress).toEqual([1, 2, 3]);
    expect(result).toEqual({
      total: 3,
      renewed: 3,
      notRenewed: [],
      stopped: false,
    });
    expect(renewAllMessages(result)).toEqual({
      kind: "all-ended",
      line: "Renewed 3 of 3 books.",
      notRenewed: [],
    });
  });

  test("goes on after a refusal of one book, and lists that book with the detail", async () => {
    const limit = problem(
      409,
      "renewals.limit_reached",
      "This book has been renewed as many times as the patron type allows.",
    );
    const { sent, result } = await run({ "2": refused(limit) });

    expect(sent).toEqual(["1", "2", "3"]);
    expect(renewAllMessages(result)).toEqual({
      kind: "all-ended",
      line: "Renewed 2 of 3 books.",
      notRenewed: [
        "Animal Farm (MO-0002): This book has been renewed as many times as the patron type allows.",
      ],
    });
  });

  test("lists a refusal without a detail by its title", async () => {
    const { result } = await run({
      "1": refused(problem(409, "renewals.reserved")),
    });

    expect(renewAllMessages(result)).toMatchObject({
      notRenewed: ["The Little Prince (MO-0001): Title of renewals.reserved"],
    });
  });

  test.each([
    ["patrons.not_found", 404],
    ["renewals.patron_expired", 409],
  ])(
    "stops after %s, because the next books would get the same answer",
    async (code, status) => {
      const expired = problem(status, code, "Detail of the patron.");
      const { sent, result } = await run({ "1": refused(expired) });

      expect(sent).toEqual(["1"]);
      expect(result.stopped).toBe(true);
      expect(renewAllMessages(result)).toEqual({
        kind: "all-ended",
        line: "Renewed 0 of 3 books.",
        notRenewed: ["The Little Prince (MO-0001): Detail of the patron."],
      });
    },
  );

  test.each<[string, Failure]>([
    ["a masked server failure", internal],
    ["no answer", noAnswer],
  ])(
    "stops after %s, lists the book with the sentence of step 7, and shows the failure",
    async (_, failure) => {
      const { sent, result } = await run({ "2": refused(failure) });

      expect(sent).toEqual(["1", "2"]);
      expect(renewAllMessages(result)).toEqual({
        kind: "all-ended",
        line: "Renewed 1 of 3 books.",
        notRenewed: [`Animal Farm (MO-0002): ${mayHaveBeenRenewedSentence}`],
        failure,
      });
    },
  );

  test("stops when the sign-in has ended (FE-004)", async () => {
    const { sent } = await run({
      "1": refused({ kind: "problem", status: 401, title: "Unauthorized" }),
    });

    expect(sent).toEqual(["1"]);
  });

  test("sends no further renewal once staff have left the page (decision 2)", async () => {
    let left = false;
    const sent: string[] = [];
    const result = await renewAll(
      [prince, farm, dune],
      (each) => {
        sent.push(each.itemId);
        left = true;
        return Promise.resolve(renewed(each));
      },
      () => undefined,
      () => left,
    );

    expect(sent).toEqual(["1"]);
    expect(result).toMatchObject({ renewed: 1, stopped: true });
  });
});

describe("the buttons while a renewal runs", () => {
  test("only the pressed row's button reads Renewing… (step 2)", () => {
    const busy = { kind: "row", itemId: "2" } as const;

    expect(rowButtonText(busy, "2")).toBe("Renewing…");
    expect(rowButtonText(busy, "1")).toBe("Renew");
    expect(rowButtonText({ kind: "idle" }, "2")).toBe("Renew");
  });

  test("Renew all reads Renewing {n} of {N}… while it runs (step 3)", () => {
    expect(renewAllButtonText({ kind: "all", n: 2, total: 5 })).toBe(
      "Renewing 2 of 5…",
    );
    expect(renewAllButtonText({ kind: "idle" })).toBe("Renew all");
    expect(renewAllButtonText({ kind: "tab" })).toBe("Renew all");
  });
});
