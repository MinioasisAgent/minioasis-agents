import { describe, expect, test } from "vitest";
import { noAnswer } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { TitleCount, TitleCountRequest } from "./answers";
import {
  countToRun,
  runCount,
  shownTotal,
  titleCountMemory,
  type CountedSearch,
} from "./titleCount";
import { totalText } from "./titlesList";

/** A page of the list for `text`: `rows` rows of a page of 20, and whether more follow. */
function page(
  text: string,
  pageNumber: number,
  rows: number,
  hasMore: boolean,
  form?: Record<string, string>,
) {
  return {
    text,
    form,
    page: pageNumber,
    pageSize: 20,
    hasMore,
    rows: Array.from({ length: rows }, (_, index) => index),
  };
}

/** The answer of the count that `run` starts for `list`, as the hook keeps it. */
function answered(
  list: ReturnType<typeof page>,
  total: number | undefined,
): CountedSearch {
  const run = countToRun(list, undefined);
  if (run === undefined) {
    throw new Error("The list needs no count.");
  }
  return { search: run.search, total };
}

describe("when the page counts (brief 010, part 2, step 6)", () => {
  test("a first page with fewer titles than the page size is the total, without a count", () => {
    const list = page("prince", 1, 7, false);
    expect(countToRun(list, undefined)).toBeUndefined();
    expect(shownTotal(list, undefined)).toBe(7);

    const none = page("zzz", 1, 0, false);
    expect(countToRun(none, undefined)).toBeUndefined();
    expect(shownTotal(none, undefined)).toBe(0);
  });

  test("a full first page with more titles after it starts a count of its text, without the page, and shows no total until it answers", () => {
    const list = page("prince", 1, 20, true);
    expect(countToRun(list, undefined)?.request).toEqual({ text: "prince" });
    expect(shownTotal(list, undefined)).toBeUndefined();
  });

  test("an advanced search counts its filled boxes", () => {
    const list = page("", 1, 20, true, { author: " Saint ", title: "" });
    expect(countToRun(list, undefined)?.request).toEqual({
      text: "",
      advanced: { author: "Saint" },
    });
  });

  test("once the count answers, the total shows on every page of the same search, and nothing counts again", () => {
    const first = page("prince", 1, 20, true);
    const counted = answered(first, 1234);

    expect(shownTotal(first, counted)).toBe(1234);
    expect(countToRun(first, counted)).toBeUndefined();

    const second = page("prince", 2, 20, true);
    expect(shownTotal(second, counted)).toBe(1234);
    expect(countToRun(second, counted)).toBeUndefined();

    // A changed window size starts the same search again at page 1.
    const resized = { ...page("prince", 1, 30, true), pageSize: 30 };
    expect(countToRun(resized, counted)).toBeUndefined();
    expect(shownTotal(resized, counted)).toBe(1234);
  });

  test("a failed count shows no total and does not count again on another page", () => {
    const first = page("prince", 1, 20, true);
    const failed = answered(first, undefined);

    expect(shownTotal(first, failed)).toBeUndefined();
    expect(countToRun(page("prince", 2, 20, true), failed)).toBeUndefined();
  });

  test("a new text or advanced search hides the old total and counts again", () => {
    const counted = answered(page("prince", 1, 20, true), 1234);

    for (const list of [
      page("little prince", 1, 20, true),
      page("", 1, 20, true),
      page("", 1, 20, true, { author: "Saint" }),
    ]) {
      expect(shownTotal(list, counted)).toBeUndefined();
      expect(countToRun(list, counted)).toBeDefined();
    }
  });

  test("white space around the text and the order of the boxes are the same search", () => {
    const counted = answered(page("prince", 1, 20, true), 1234);
    expect(countToRun(page(" prince ", 1, 20, true), counted)).toBeUndefined();

    const boxes = answered(
      page("", 1, 20, true, { author: "Saint", title: "Little" }),
      5,
    );
    const reordered = page("", 2, 20, true, {
      title: "Little",
      author: "Saint",
    });
    expect(countToRun(reordered, boxes)).toBeUndefined();
    expect(shownTotal(reordered, boxes)).toBe(5);
  });

  test("after Try again forgets the count, the same search counts again", () => {
    const list = page("prince", 2, 20, true);
    expect(countToRun(list, answered(list, 1234))).toBeUndefined();
    expect(countToRun(list, undefined)?.request).toEqual({ text: "prince" });
  });

  test("with no list, such as after a failure, nothing counts", () => {
    expect(countToRun(undefined, undefined)).toBeUndefined();
  });
});

describe("one count", () => {
  /** A count whose answer the test gives, and what it gave to the page. */
  function pendingCount() {
    let answer: (outcome: Outcome<TitleCount>) => void = () => undefined;
    let sent: TitleCountRequest | undefined;
    let signal: AbortSignal | undefined;
    const results: CountedSearch[] = [];
    const abort = runCount(
      { search: "prince", request: { text: "prince" } },
      (request, given) => {
        sent = request;
        signal = given;
        return new Promise((resolve) => {
          answer = resolve;
        });
      },
      (counted) => results.push(counted),
    );
    return {
      answer,
      abort,
      results,
      sent: () => sent,
      signal: () => signal,
    };
  }

  const settled = () => new Promise((resolve) => setTimeout(resolve, 0));

  test("sends the request and gives the total to the page", async () => {
    const count = pendingCount();
    expect(count.sent()).toEqual({ text: "prince" });
    count.answer({ ok: true, data: { total: 1234 } });
    await settled();
    expect(count.results).toEqual([{ search: "prince", total: 1234 }]);
  });

  test("a failure gives no total", async () => {
    const count = pendingCount();
    count.answer({ ok: false, failure: noAnswer });
    await settled();
    expect(count.results).toEqual([{ search: "prince", total: undefined }]);
  });

  test("the answer of an aborted count, such as for an older search, is ignored", async () => {
    const count = pendingCount();
    count.abort();
    expect(count.signal()?.aborted).toBe(true);
    count.answer({ ok: true, data: { total: 1234 } });
    await settled();
    expect(count.results).toEqual([]);
  });
});

test("Back finds the count of its own history entry only (step 8)", () => {
  const counted = { search: "prince", total: 1234 };
  titleCountMemory.remember("entry-1", counted);
  expect(titleCountMemory.recall("entry-1")).toEqual(counted);
  expect(titleCountMemory.recall("entry-2")).toBeUndefined();
});

test("the total says title for one and titles for any other number (step 2)", () => {
  expect(totalText(0)).toBe("Total: 0 titles");
  expect(totalText(1)).toBe("Total: 1 title");
  expect(totalText(1234)).toBe("Total: 1,234 titles");
});
