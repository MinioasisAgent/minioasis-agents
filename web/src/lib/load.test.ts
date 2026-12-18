import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import {
  isRefusal,
  nextLoaded,
  notLoaded,
  runLoad,
  shownData,
  type LoadEvent,
  type Loaded,
} from "./load";

const started = { kind: "load-started" } as const;
const ended = (outcome: Outcome<string[]>): LoadEvent<string[]> => ({
  kind: "load-ended",
  outcome,
});
const loaded: Loaded<string[]> = { state: "loaded", data: ["old"] };

describe("the state of a load", () => {
  test("before the first answer, there is no data to show", () => {
    const first: Loaded<string[]> = notLoaded;
    expect(shownData(first)).toBeUndefined();
    expect(nextLoaded(first, started)).toEqual(notLoaded);
  });

  test("an answer is shown", () => {
    const state = nextLoaded(notLoaded, ended({ ok: true, data: ["new"] }));
    expect(state).toEqual({ state: "loaded", data: ["new"] });
    expect(shownData(state)).toEqual(["new"]);
  });

  test("while a new load runs, the last data stays on screen, also after a second start", () => {
    const once = nextLoaded(loaded, started);
    expect(once).toEqual({ state: "loading", data: ["old"] });
    expect(nextLoaded(once, started)).toEqual(once);
    expect(shownData(once)).toEqual(["old"]);
  });

  test("the answer of the new load replaces the last data", () => {
    const state = nextLoaded(
      nextLoaded(loaded, started),
      ended({ ok: true, data: ["new"] }),
    );
    expect(state).toEqual({ state: "loaded", data: ["new"] });
  });

  test("a failure takes the place of the data, and Try again starts with no data", () => {
    const failed = nextLoaded(
      nextLoaded(loaded, started),
      ended({ ok: false, failure: noAnswer }),
    );
    expect(failed).toEqual({ state: "failed", failure: noAnswer });
    expect(shownData(failed)).toBeUndefined();
    expect(nextLoaded(failed, started)).toEqual(notLoaded);
  });

  test("only a 400 answer is a refusal, which a list with fields shows under them", () => {
    const problem = (status: number): Failure => ({
      kind: "problem",
      status,
      title: "Invalid dates",
    });
    expect(isRefusal(problem(400))).toBe(true);
    expect(isRefusal(problem(404))).toBe(false);
    expect(isRefusal({ kind: "internal", status: 503 })).toBe(false);
    expect(isRefusal(noAnswer)).toBe(false);
  });
});

describe("one load", () => {
  /** A load whose answer the test gives, and the events it caused. */
  function pendingLoad() {
    let answer: (outcome: Outcome<string[]>) => void = () => undefined;
    let signal: AbortSignal | undefined;
    const events: LoadEvent<string[]>[] = [];
    const abort = runLoad(
      (given) => {
        signal = given;
        return new Promise<Outcome<string[]>>((resolve) => {
          answer = resolve;
        });
      },
      (event) => {
        events.push(event);
      },
    );
    return { answer, abort, events, signal: () => signal };
  }

  test("starts at once, and its answer ends it", async () => {
    const load = pendingLoad();
    expect(load.events).toEqual([started]);

    load.answer({ ok: true, data: ["new"] });
    await Promise.resolve();
    await Promise.resolve();

    expect(load.events).toEqual([started, ended({ ok: true, data: ["new"] })]);
  });

  test("once aborted, by a newer load or by leaving the page, its answer is ignored", async () => {
    const load = pendingLoad();
    load.abort();
    expect(load.signal()?.aborted).toBe(true);

    load.answer({ ok: true, data: ["late"] });
    await Promise.resolve();
    await Promise.resolve();

    expect(load.events).toEqual([started]);
  });
});
