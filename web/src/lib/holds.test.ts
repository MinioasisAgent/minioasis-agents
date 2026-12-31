import { afterEach, beforeEach, expect, test, vi } from "vitest";
import { createHolds, holdAfterFailureMs } from "./holds";

beforeEach(() => {
  vi.useFakeTimers();
});

afterEach(() => {
  vi.useRealTimers();
});

function holdsWithLog() {
  let held: ReadonlySet<string> = new Set();
  const holds = createHolds<string>((next) => {
    held = next;
  });
  return { holds, held: () => held };
}

test("a held key is released after one minute, and its end runs once then (brief 022, step 7, and brief 039, step 6)", () => {
  const { holds, held } = holdsWithLog();
  const onEnd = vi.fn();

  holds.hold("232", onEnd);
  expect(held().has("232")).toBe(true);

  vi.advanceTimersByTime(holdAfterFailureMs - 1);
  expect(held().has("232")).toBe(true);
  expect(onEnd).not.toHaveBeenCalled();

  vi.advanceTimersByTime(1);
  expect(held().has("232")).toBe(false);
  expect(onEnd).toHaveBeenCalledTimes(1);
  expect(holdAfterFailureMs).toBe(60_000);
});

test("holding a held key again starts its minute again", () => {
  const { holds, held } = holdsWithLog();
  const onEnd = vi.fn();

  holds.hold("232", onEnd);
  vi.advanceTimersByTime(30_000);
  holds.hold("232", onEnd);
  vi.advanceTimersByTime(59_999);
  expect(held().has("232")).toBe(true);

  vi.advanceTimersByTime(1);
  expect(held().has("232")).toBe(false);
  expect(onEnd).toHaveBeenCalledTimes(1);
});

test("a hold can last only for the rest of the minute (brief 060, part 2, step 6)", () => {
  const { holds, held } = holdsWithLog();
  const onEnd = vi.fn();

  holds.hold("232", onEnd, 43_000);
  vi.advanceTimersByTime(42_999);
  expect(held().has("232")).toBe(true);

  vi.advanceTimersByTime(1);
  expect(held().has("232")).toBe(false);
  expect(onEnd).toHaveBeenCalledTimes(1);
});

test("each key has its own minute, so that each row's Lost returns on its own", () => {
  const { holds, held } = holdsWithLog();

  holds.hold("1", () => undefined);
  vi.advanceTimersByTime(20_000);
  holds.hold("2", () => undefined);
  vi.advanceTimersByTime(40_000);

  expect([...held()]).toEqual(["2"]);
  vi.advanceTimersByTime(20_000);
  expect(held().size).toBe(0);
});

test("after clear, which runs when the page goes, no end runs", () => {
  const { holds } = holdsWithLog();
  const onEnd = vi.fn();

  holds.hold("232", onEnd);
  holds.clear();
  vi.advanceTimersByTime(holdAfterFailureMs);

  expect(onEnd).not.toHaveBeenCalled();
});
