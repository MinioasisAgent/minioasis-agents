import { expect, test } from "vitest";
import { noAnswer } from "@/api/failure";
import { PaymentIcon } from "@/components/ColourIcons";
import { notLoaded, type Loaded } from "@/lib/load";
import { dash } from "@/patrons/display";
import type { MoneyEntry, MoneyTotals } from "./answers";
import {
  amountText,
  canAskFor,
  changeText,
  depositRows,
  depositsTotalLine,
  entriesTotalLine,
  entryRows,
  moneyPatron,
  stateForDates,
  todayOnly,
  totalGroups,
  type Period,
} from "./money";

/** What the page "Money" shows (brief 061, part 2, steps 1 to 4). */

const meiLing = { id: "51", cardNumber: "123", name: "Mei Ling Tan" };
const deleted = { id: "52", cardNumber: null, name: null };

const entry: MoneyEntry = {
  at: "2027-01-01T15:02:11+08:00",
  kind: "payment",
  amount: 50,
  cash: 50,
  deposit: 0,
  patron: meiLing,
};

test("both dates are today on the staff computer's clock (step 1)", () => {
  expect(todayOnly(new Date(2027, 0, 1, 0, 5))).toEqual({
    from: "2027-01-01",
    to: "2027-01-01",
  });
  expect(todayOnly(new Date(2026, 11, 31, 23, 55))).toEqual({
    from: "2026-12-31",
    to: "2026-12-31",
  });
});

test("the page asks only for two whole dates", () => {
  const day = "2027-01-01";

  expect(canAskFor({ from: day, to: day })).toBe(true);
  expect(canAskFor({ from: "", to: day })).toBe(false);
  expect(canAskFor({ from: day, to: "" })).toBe(false);
});

test.each([
  [50, "+50.00"],
  [-20, "−20.00"],
  [0, "—"],
  [-0, "—"],
  [0.5, "+0.50"],
])("the change %d shows as %s (step 3)", (change, text) => {
  expect(changeText(change)).toBe(text);
});

test.each([
  [1250, "1250.00"],
  [0, "0.00"],
  [-20.5, "−20.50"],
])("the amount %d shows as %s, with the same minus sign", (amount, text) => {
  expect(amountText(amount)).toBe(text);
});

test("each total has its words and its own number, and can be below 0 (step 2)", () => {
  const totals: MoneyTotals = {
    received: 50,
    handedBack: 70,
    cash: -20,
    donated: 10,
    kept: 30,
    waived: -5,
    depositsHeld: 1250,
  };

  expect(
    totalGroups({ state: "loaded", data: { totals } }, "2027-01-02").map(
      (group) => group.map(({ label, value }) => [label, value]),
    ),
  ).toEqual([
    [
      ["Cash received", "50.00"],
      ["Cash handed back", "70.00"],
      ["Cash in the drawer changed by", "−20.00"],
    ],
    [
      ["Donated from deposits", "10.00"],
      ["Deposits kept", "30.00"],
      ["Waived", "−5.00"],
    ],
    [["Deposits held at the end of 2027-01-02", "1250.00"]],
  ]);
});

test("the totals are empty until they arrive, and Not available after a failure", () => {
  const values = (state: Loaded<{ totals: MoneyTotals }>) =>
    new Set(
      totalGroups(state, "2027-01-02")
        .flat()
        .map(({ value }) => value),
    );

  expect(values(notLoaded)).toEqual(new Set([""]));
  expect(values({ state: "failed", failure: noAnswer })).toEqual(
    new Set(["Not available"]),
  );
});

test("an entry shows its time in Koha's offset, its words with their icon, its patron, and its signs (step 3)", () => {
  expect(entryRows([entry])).toEqual([
    {
      key: "0|2027-01-01T15:02:11+08:00",
      when: "2027-01-01 15:02",
      entry: "Payment",
      icon: PaymentIcon,
      patron: { link: "/patrons/51", text: "Mei Ling Tan (0123)" },
      amount: "50.00",
      cash: "+50.00",
      deposit: dash,
    },
  ]);
  expect(
    entryRows([{ ...entry, kind: "from_deposit", cash: 0, deposit: -20 }])[0],
  ).toMatchObject({ cash: dash, deposit: "−20.00" });
});

test.each([
  ["payment", "Payment"],
  ["waiver", "Waiver"],
  ["from_deposit", "Taken from the deposit"],
  ["opening_deposit", "Deposit held at opening"],
  ["hand_back_reversed", "Hand-back reversed"],
  ["donation_reversed", "Donation reversed"],
  ["deposit_kept_reversed", "Kept deposit reversed"],
  ["deposit_collected", "Deposit collected"],
  ["deposit_handed_back", "Deposit handed back"],
  ["donation", "Donation"],
  ["deposit_kept", "Deposit kept"],
  ["payment_reversed", "Payment reversed"],
  ["waiver_reversed", "Waiver reversed"],
] as const)(
  "the kind %s is shown as %s, as on the Fines tab",
  (kind, words) => {
    expect(entryRows([{ ...entry, kind }])[0]?.entry).toBe(words);
  },
);

test("a deleted patron shows the number and no link, and a patron without a card number or a name is not deleted (step 3)", () => {
  expect(moneyPatron(deleted)).toEqual({
    link: undefined,
    text: "Deleted patron 52",
  });
  expect(moneyPatron({ ...meiLing, cardNumber: null })).toEqual({
    link: "/patrons/51",
    text: "Mei Ling Tan",
  });
  expect(moneyPatron({ ...meiLing, name: null })).toEqual({
    link: "/patrons/51",
    text: "0123",
  });
});

test("a deposit held below 0 shows its minus sign, and a deleted patron owes a dash (step 4)", () => {
  expect(
    depositRows([
      { patron: meiLing, held: 50, owes: 0 },
      { patron: deleted, held: -30, owes: null },
    ]),
  ).toEqual([
    {
      id: "51",
      patron: { link: "/patrons/51", text: "Mei Ling Tan (0123)" },
      held: "50.00",
      owes: "0.00",
    },
    {
      id: "52",
      patron: { link: undefined, text: "Deleted patron 52" },
      held: "−30.00",
      owes: dash,
    },
  ]);
});

test("the lines above the tables count their rows (FE-008)", () => {
  expect(entriesTotalLine(1)).toBe("Total: 1 entry");
  expect(entriesTotalLine(1284)).toBe("Total: 1,284 entries");
  expect(depositsTotalLine(1)).toBe("Total: 1 patron");
  expect(depositsTotalLine(2)).toBe("Total: 2 patrons");
});

test("an answer or a failure shows only for the dates in the fields", () => {
  const old: Period = { from: "2027-01-01", to: "2027-01-01" };
  const next: Period = { from: "2026-12-01", to: "2027-01-01" };
  const loaded: Loaded<{ period: Period }> = {
    state: "loaded",
    data: { period: old },
  };
  const failed: Loaded<{ period: Period }> = {
    state: "failed",
    failure: noAnswer,
  };

  expect(stateForDates(loaded, old, old)).toBe(loaded);
  // Another page of the same dates keeps the last rows.
  const paging = { state: "loading", data: { period: old } } as const;
  expect(stateForDates(paging, old, old)).toBe(paging);
  expect(stateForDates(failed, old, old)).toBe(failed);

  // Staff changed a date, and the page has not asked yet.
  expect(stateForDates(loaded, old, next)).toBe(notLoaded);
  expect(stateForDates(failed, old, next)).toBe(notLoaded);
  // The page has asked, and the answer for the old dates is still there.
  expect(stateForDates(loaded, next, next)).toBe(notLoaded);
});
