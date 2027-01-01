import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { beforeEach, expect, test, vi } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import { finesAnswerView, type FinesAction } from "./fines";
import { usePatronFines } from "./PatronFines";

/**
 * When the patron's page loads the amounts and both tables again, and when it
 * hides the buttons of the Fines tab for one minute (brief 022, part 2, steps
 * 4 to 7, and brief 060, part 2, step 6).
 *
 * The server renderer runs no effect, so `useEffect` runs its function at
 * once here. The load and the timers are replaced, so that each test sees
 * what the hook asks of them.
 */
const spies = vi.hoisted(() => ({
  reload: vi.fn(),
  hold: vi.fn(),
  POST: vi.fn(),
}));
vi.mock("react", async (importActual) => ({
  ...(await importActual<typeof import("react")>()),
  useEffect: (run: () => unknown) => {
    run();
  },
}));
vi.mock("@/lib/useLoad", () => ({
  useLoad: () => ({ state: { state: "loading" }, reload: spies.reload }),
}));
vi.mock("@/lib/holds", () => ({
  useHolds: () => ({ held: new Set(), hold: spies.hold }),
}));
vi.mock("@/api/api", () => ({ api: { POST: spies.POST } }));

const onAnswered = vi.fn();

beforeEach(() => {
  vi.resetAllMocks();
});

/** What the hook gives the patron's page. */
function patronFines(firstHoldMs = 0): ReturnType<typeof usePatronFines> {
  const given: ReturnType<typeof usePatronFines>[] = [];
  function Page() {
    given.push(usePatronFines("42", onAnswered, () => firstHoldMs));
    return null;
  }
  renderToStaticMarkup(createElement(Page));
  const [fines] = given;
  if (fines === undefined) {
    throw new Error("The hook did not run.");
  }
  return fines;
}

/** Expects one hold whose end loads the amounts again. */
function expectOneHold(ms?: number) {
  expect(spies.hold).toHaveBeenCalledTimes(1);
  const [key, onEnd, time] = spies.hold.mock.calls[0] as [
    string,
    () => void,
    number | undefined,
  ];
  expect(key).toBe("fines");
  expect(time).toBe(ms);
  spies.reload.mockClear();
  onEnd();
  expect(spies.reload).toHaveBeenCalledTimes(1);
}

const refusal: Failure = { kind: "problem", status: 409, title: "Refused" };

const actions: FinesAction[] = [
  { kind: "payment", amount: 5 },
  { kind: "waiver", amount: 2.5, chargeId: "71" },
  { kind: "settlement", difference: 20 },
  { kind: "settlement", difference: -20 },
  {
    kind: "correction",
    entry: { id: "80", kind: "payment", correctable: 5, waitsForCredit: false },
  },
  { kind: "completion" },
];

test.each(actions)(
  "after a failure of %j, everything loads again at once and after the hold",
  (action) => {
    patronFines().answered(
      finesAnswerView(action, { ok: false, failure: noAnswer }),
    );

    expect(spies.reload).toHaveBeenCalledTimes(1);
    expect(onAnswered).toHaveBeenCalledTimes(1);
    expectOneHold();
  },
);

test.each(actions)(
  "after a success or a refusal of %j, everything loads again and nothing is hidden",
  (action) => {
    const fines = patronFines();
    fines.answered(finesAnswerView(action, { ok: true, data: undefined }));
    fines.answered(finesAnswerView(action, { ok: false, failure: refusal }));

    expect(spies.reload).toHaveBeenCalledTimes(2);
    expect(onAnswered).toHaveBeenCalledTimes(2);
    expect(spies.hold).not.toHaveBeenCalled();
  },
);

test("Finish hides the buttons when its request fails, and a second press while it runs sends nothing", async () => {
  spies.POST.mockRejectedValue(new Error("No connection."));
  const fines = patronFines();

  await Promise.all([fines.finish(), fines.finish()]);

  expect(spies.POST).toHaveBeenCalledTimes(1);
  expect(spies.reload).toHaveBeenCalledTimes(1);
  expectOneHold();
});

test("an action elsewhere on the page that stopped half-way hides the buttons", () => {
  patronFines().changed(true);

  expect(spies.reload).toHaveBeenCalledTimes(1);
  expectOneHold();
});

test("an action elsewhere on the page that finished only loads everything again", () => {
  patronFines().changed(false);

  expect(spies.reload).toHaveBeenCalledTimes(1);
  expect(spies.hold).not.toHaveBeenCalled();
});

test("a page that opens after an add that stopped half-way hides the buttons for the rest of the minute", () => {
  patronFines(43_000);

  expectOneHold(43_000);
});

test("a page that opens in any other way hides nothing", () => {
  patronFines();

  expect(spies.hold).not.toHaveBeenCalled();
});
