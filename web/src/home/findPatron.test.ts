import { afterEach, describe, expect, test, vi } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type {
  PatronSearch,
  PatronSearchResult,
  PatronSummary,
} from "@/patrons/answers";
import {
  createPatronFinder,
  noPatronMessage,
  notDigitsMessage,
  showFoundPatron,
  textAfterFound,
  type FindPatronPress,
} from "./findPatron";

/** Brief 047: "Find a patron" on the home page, by card number. */

const patron: PatronSummary = {
  id: "42",
  cardNumber: "0012",
  firstName: "Mei Ling",
  lastName: "Tan",
  chineseName: null,
  idNumber: null,
  mobile: null,
  patronTypeName: "Adult",
  expiryDate: null,
  expired: false,
  gender: null,
  dateEnrolled: null,
  note: null,
  state: "active",
};

/** A search whose answers the test resolves by hand. */
function controlledSearch() {
  const requests: PatronSearch[] = [];
  const signals: AbortSignal[] = [];
  const answers: ((outcome: Outcome<PatronSearchResult>) => void)[] = [];
  const search = vi.fn((request: PatronSearch, signal: AbortSignal) => {
    requests.push(request);
    signals.push(signal);
    return new Promise<Outcome<PatronSearchResult>>((resolve) => {
      answers.push(resolve);
    });
  });
  return { search, requests, signals, answers };
}

function answerOf(pressed: FindPatronPress) {
  if (pressed.kind !== "sent") throw new Error("not sent");
  return pressed.answer;
}

const found = (total: number, patrons: PatronSummary[]) =>
  ({ ok: true, data: { total, patrons } }) as const;

/**
 * Stubs the browser's window.open and returns the stub. As in a real browser,
 * a call with "noopener" returns null even though the tab opens.
 */
function stubOpen(opened: { opener: unknown } | null) {
  const open = vi.fn((_url: string, _target?: string, features?: string) =>
    features?.includes("noopener") ? null : opened,
  );
  vi.stubGlobal("window", { open });
  return open;
}

afterEach(() => {
  vi.unstubAllGlobals();
});

test("the texts of steps 7 and 10", () => {
  expect(notDigitsMessage).toBe("Type the card number in digits only.");
  expect(noPatronMessage).toBe("No patron has this card number.");
});

describe("rule 3: a text that is not digits only sends nothing", () => {
  test.each(["12a", "Tan", "12 34", "-12", "12.0", "１２", "+60123"])(
    "%j",
    (text) => {
      const { search } = controlledSearch();
      const find = createPatronFinder(search);

      expect(find(text, new AbortController().signal).kind).toBe("not-digits");
      expect(search).not.toHaveBeenCalled();
    },
  );

  test.each(["", " ", "\t \n"])(
    "%j, empty or white space only, sends nothing and shows nothing (brief 043, rule 3)",
    (text) => {
      const { search } = controlledSearch();
      const find = createPatronFinder(search);

      expect(find(text, new AbortController().signal).kind).toBe("empty");
      expect(search).not.toHaveBeenCalled();
    },
  );
});

describe("rule 4: a text of digits sends the search by card number", () => {
  test.each([
    ["12", "12"],
    ["0012", "0012"],
    [" 012\t", "012"],
  ])(
    "%j sends %j, with the white space around it removed and its leading zeros kept",
    (text, cardNumber) => {
      const { search, requests } = controlledSearch();
      const find = createPatronFinder(search);

      expect(find(text, new AbortController().signal).kind).toBe("sent");
      expect(requests).toEqual([
        { text: "", advanced: { cardNumber }, page: 1, pageSize: 1 },
      ]);
    },
  );

  test("the search runs with the signal of the press, so that it stops when staff leave the page", () => {
    const { search, signals } = controlledSearch();
    const find = createPatronFinder(search);
    const { signal } = new AbortController();

    find("12", signal);

    expect(signals).toEqual([signal]);
  });

  test("a total of 1 finds the patron in the answer", async () => {
    const { search, answers } = controlledSearch();
    const find = createPatronFinder(search);

    const pressed = find("12", new AbortController().signal);
    answers[0]?.(found(1, [patron]));

    expect(await answerOf(pressed)).toEqual({
      kind: "found",
      patronId: "42",
    });
  });
});

describe("rule 4: the found patron opens in a new tab, and the field becomes empty", () => {
  test("the patron's page opens in a new tab, and the home page stays and is made ready", () => {
    const tab = { opener: "the home page" as unknown };
    const open = stubOpen(tab);
    const home = { openHere: vi.fn(), makeReady: vi.fn() };

    showFoundPatron("42", home);

    expect(open).toHaveBeenCalledTimes(1);
    expect(open.mock.calls[0]?.slice(0, 2)).toEqual(["/patrons/42", "_blank"]);
    expect(home.makeReady).toHaveBeenCalledTimes(1);
    expect(home.openHere).not.toHaveBeenCalled();
    // The new tab gets no access to the home page, as with a link's "noopener".
    expect(tab.opener).toBeNull();
  });

  test.each([
    ["the card number that was searched goes", "0012", "0012", ""],
    [
      "the next card, scanned while the search ran, stays",
      "0012",
      "00120034",
      "0034",
    ],
    ["another text, typed while the search ran, stays", "0012", "34", "34"],
    ["a field that staff emptied stays empty", "0012", "", ""],
  ])("%s", (_name, searched, current, left) => {
    expect(textAfterFound(searched, current)).toBe(left);
  });
});

describe("rule 7: when the browser blocks the new tab, the patron opens in the same tab", () => {
  test("a blocked tab opens the patron's page in place of the home page", () => {
    stubOpen(null);
    const home = { openHere: vi.fn(), makeReady: vi.fn() };

    showFoundPatron("42", home);

    expect(home.openHere).toHaveBeenCalledExactlyOnceWith("/patrons/42");
    expect(home.makeReady).not.toHaveBeenCalled();
  });
});

describe("rule 5: a total that is not 1 shows No patron", () => {
  test.each([
    [0, []],
    [2, [patron, { ...patron, id: "43" }]],
  ])("a total of %i", async (total, patrons) => {
    const { search, answers } = controlledSearch();
    const find = createPatronFinder(search);

    const pressed = find("12", new AbortController().signal);
    answers[0]?.(found(total, patrons));

    expect(await answerOf(pressed)).toEqual({ kind: "no-patron" });
  });
});

describe("step 11: a search that fails or is refused shows the failure", () => {
  test.each<Failure>([
    { kind: "internal", status: 502, traceId: "00-abc-01-00" },
    { kind: "problem", status: 400, title: "Invalid search" },
    noAnswer,
  ])("$kind", async (failure) => {
    const { search, answers } = controlledSearch();
    const find = createPatronFinder(search);

    const pressed = find("12", new AbortController().signal);
    answers[0]?.({ ok: false, failure });

    expect(await answerOf(pressed)).toEqual({ kind: "failed", failure });
  });

  test("Enter then tries again", async () => {
    const { search, requests, answers } = controlledSearch();
    const find = createPatronFinder(search);

    const first = find("12", new AbortController().signal);
    answers[0]?.({ ok: false, failure: noAnswer });
    await answerOf(first);

    expect(find("12", new AbortController().signal).kind).toBe("sent");
    expect(requests).toHaveLength(2);
  });
});

describe("rule 6: one search at a time, and nothing opens after staff left", () => {
  test("a second Enter while a search runs sends nothing", async () => {
    const { search, requests, answers } = controlledSearch();
    const find = createPatronFinder(search);
    const { signal } = new AbortController();

    const first = find("12", signal);
    expect(find("12", signal).kind).toBe("ignored");
    expect(find("13", signal).kind).toBe("ignored");
    expect(requests).toHaveLength(1);

    answers[0]?.(found(0, []));
    await answerOf(first);

    expect(find("13", signal).kind).toBe("sent");
    expect(requests).toHaveLength(2);
  });

  test("an answer that arrives after staff left the home page opens nothing", async () => {
    const { search, answers } = controlledSearch();
    const find = createPatronFinder(search);
    const leaving = new AbortController();

    const pressed = find("12", leaving.signal);
    leaving.abort();
    answers[0]?.(found(1, [patron]));

    expect(await answerOf(pressed)).toEqual({ kind: "left" });
  });
});
