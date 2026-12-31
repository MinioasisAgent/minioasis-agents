import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { beforeEach, expect, test, vi } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { MembershipAnswerView } from "./membership";
import { renewalAnswerView, upgradeAnswerView } from "./membership";
import { useMembershipWrite } from "./MembershipDialogs";
import { terminationAnswerView } from "./termination";

/**
 * What the dialogs "Upgrade", "Renew membership", and "Terminate" tell the
 * Fines tab after a write: `true` hides its buttons for one minute (brief 060,
 * part 2, step 6).
 *
 * The server renderer runs no effect, so `useEffect` runs its function at
 * once here.
 */
vi.mock("react", async (importActual) => ({
  ...(await importActual<typeof import("react")>()),
  useEffect: (run: () => unknown) => {
    run();
  },
}));
vi.mock("@/patrons/patronApi", () => ({
  loadPatron: () =>
    Promise.resolve({ ok: false, failure: { kind: "no-answer" } }),
}));

const onFinesChanged = vi.fn();
const reload = vi.fn();

beforeEach(() => {
  vi.resetAllMocks();
});

async function write(view: MembershipAnswerView) {
  const given: ReturnType<typeof useMembershipWrite>[] = [];
  function Dialog() {
    given.push(
      useMembershipWrite({
        patronId: "42",
        patronTypes: [],
        onRecordRead: () => undefined,
        onFinesChanged,
        onDone: () => undefined,
        reload,
      }),
    );
    return null;
  }
  renderToStaticMarkup(createElement(Dialog));
  await given[0]?.run(() => Promise.resolve(view));
}

const gold = { patronTypeName: "Gold", depositDifference: 20 };
const upgrade = (
  stoppedAt: "patron_type" | "deposit" | "payment" | null,
): MembershipAnswerView =>
  upgradeAnswerView(
    {
      ok: true,
      data: {
        patronTypeId: "GOLD",
        expiryDate: "2027-06-29",
        amount: 27.4,
        payment: stoppedAt === null ? "recorded" : "not_confirmed",
        stoppedAt,
      },
    },
    gold,
  );
const renewal = (
  stoppedAt: "next_type" | "membership" | "termination" | "deposit" | "payment",
): MembershipAnswerView =>
  renewalAnswerView(
    {
      ok: true,
      data: {
        expiryDate: "2028-06-28",
        nextPatronTypeId: null,
        nextPatronTypeFrom: null,
        fee: 100,
        payment: "not_confirmed",
        stoppedAt,
      },
    },
    gold,
  );
const amounts = { owed: 62.1, held: 50 };
const termination = (stoppedAt: "deposit" | "payment"): MembershipAnswerView =>
  terminationAnswerView(
    { ok: true, data: { payment: "not_confirmed", stoppedAt } },
    amounts,
  );
const lost = { ok: false, failure: noAnswer } as const;

test.each<[string, MembershipAnswerView]>([
  ["an upgrade that stopped at the type", upgrade("patron_type")],
  ["an upgrade that stopped at the deposit", upgrade("deposit")],
  ["an upgrade that stopped at the payment", upgrade("payment")],
  ["an upgrade whose answer was lost", upgradeAnswerView(lost, gold)],
  ["a renewal that stopped at the booked type", renewal("next_type")],
  ["a renewal that stopped at the membership", renewal("membership")],
  ["a rejoin that stopped at the termination", renewal("termination")],
  ["a renewal that stopped at the deposit", renewal("deposit")],
  ["a renewal that stopped at the payment", renewal("payment")],
  ["a renewal whose answer was lost", renewalAnswerView(lost, gold)],
  ["a termination that stopped at the deposit", termination("deposit")],
  ["a termination that stopped at the payment", termination("payment")],
  ["a termination whose answer was lost", terminationAnswerView(lost, amounts)],
])("%s hides the buttons of the Fines tab", async (_, view) => {
  await write(view);

  expect(onFinesChanged.mock.calls).toEqual([[true]]);
});

test("an action that finished only loads the amounts again", async () => {
  await write(upgrade(null));

  expect(onFinesChanged.mock.calls).toEqual([[false]]);
});

test("a 409 reads the dialog's data and the amounts again, because it can tell staff to act on the Fines tab", async () => {
  const failure: Failure = {
    kind: "problem",
    status: 409,
    title: "Deposit not finished",
    code: "deposits.unfinished",
  };
  await write(upgradeAnswerView({ ok: false, failure }, gold));

  expect(reload).toHaveBeenCalledTimes(1);
  expect(onFinesChanged.mock.calls).toEqual([[false]]);
});
