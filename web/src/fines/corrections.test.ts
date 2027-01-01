import { createElement } from "react";
import { afterEach, beforeEach, expect, test, vi } from "vitest";
import { cellsOf, openScreen, textOf } from "@/test/screen";
import type { Charge, Credit, PatronFines } from "./answers";
import { FinesTab, usePatronFines } from "./PatronFines";

/**
 * "Correct" on the Fines tab, from the button to the request and back (brief
 * 061, part 2, steps 6 to 9). The texts and the checks of the dialog, and
 * which entries show the button, are tested in full in `fines.test.ts`.
 */
vi.mock("react", async (importActual) => ({
  ...(await importActual<typeof import("react")>()),
  ...(await import("@/test/screen")).hooks,
}));
vi.mock("@/components/ui/dialog", async () => {
  return (await import("@/test/screenParts")).dialogParts;
});
vi.mock("@/components/ResizableTable", async () => {
  return (await import("@/test/screenParts")).tableParts;
});
vi.mock("@/lib/useWindowPageSize", async () => {
  return (await import("@/test/screenParts")).pageSizeParts;
});
const client = vi.hoisted(() => ({ GET: vi.fn(), POST: vi.fn() }));
vi.mock("@/api/api", () => ({ api: client }));

const charge = (
  id: string,
  kind: Charge["kind"],
  owed: number,
  correctable: boolean,
): Charge => ({
  id,
  date: "2026-12-31T10:15:00+08:00",
  kind,
  itemId: null,
  titleId: null,
  title: null,
  barcode: null,
  amount: 20,
  owed,
  stillOnLoan: false,
  loan: null,
  note: null,
  correctable,
});

const credit = (
  id: string,
  kind: Credit["kind"],
  amount: number,
  correctable: number,
): Credit => ({
  id,
  date: "2026-12-31T10:20:00+08:00",
  kind,
  amount,
  reason: null,
  correctable,
});

const charges = [
  charge("71", "payment_reversed", 20, false),
  charge("72", "deposit_handed_back", 20, true),
  charge("73", "donation", 0, true),
  charge("74", "deposit_collected", 20, true),
  charge("75", "deposit_kept", 0, false),
];
const credits = [
  credit("80", "payment", 30, 12.5),
  credit("81", "waiver", 5, 5),
  credit("82", "payment", 30, 0),
  credit("83", "from_deposit", 20, 0),
];

let amounts: PatronFines;

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["setTimeout", "clearTimeout"] });
  amounts = {
    owed: 60,
    payable: 40,
    unappliedCredit: 0,
    deposit: { held: 50, due: 50, unpaid: 0, unfinished: false },
  };
  client.POST.mockReset();
  client.GET.mockReset();
  client.GET.mockImplementation((path: string) =>
    Promise.resolve({
      data: path.endsWith("/charges")
        ? { total: 45, charges }
        : path.endsWith("/credits")
          ? { total: 45, credits }
          : amounts,
      response: new Response(null, { status: 200 }),
    }),
  );
});

afterEach(() => {
  vi.useRealTimers();
});

const onAnswered = vi.fn();
const noHold = () => 0;
function Page() {
  return createElement(FinesTab, {
    patronId: "42",
    payer: "Mei Ling Tan",
    terminated: false,
    state: usePatronFines("42", onAnswered, noHold),
  });
}

async function openTab() {
  const screen = openScreen(createElement(Page));
  await screen.settled();
  const row = (id: string) => {
    const found = [...screen.rows(0), ...screen.rows(1)].find(
      (each) => cellsOf(each)[0] === id,
    );
    if (found === undefined) {
      throw new Error(`There is no entry ${id}.`);
    }
    return found;
  };
  return {
    ...screen,
    row,
    /** The buttons of each entry that has one, as they stand in its last column. */
    entryButtons: () =>
      [...screen.rows(0), ...screen.rows(1)].flatMap((each) => {
        const last = each.children.at(-1);
        const texts = screen
          .all((inner) => inner.type === "button", [last ?? ""])
          .map(textOf);
        return texts.length === 0 ? [] : [[cellsOf(each)[0], ...texts]];
      }),
    dialog: () => screen.all((each) => each.type === "dialog").map(textOf),
  };
}

/** The pages of both tables that the tab has asked for since the last call. */
function askedPages() {
  const pages = client.GET.mock.calls.flatMap((call) => {
    const [path, request] = call as [
      string,
      { params: { query?: { page: number } } },
    ];
    const page = request.params.query?.page;
    return page === undefined
      ? []
      : [`${path.split("/").at(-1) ?? ""} ${String(page)}`];
  });
  const loads = client.GET.mock.calls.length;
  client.GET.mockClear();
  return { pages, loads };
}

const answer = (status: number, body?: object) => ({
  ...(body === undefined ? { data: undefined } : { error: body }),
  response: new Response(null, {
    status,
    headers: { "Content-Type": "application/problem+json" },
  }),
});

test("each entry that can be corrected has Correct in its last column, beside or in place of Waive (step 6)", async () => {
  const tab = await openTab();

  expect(tab.entryButtons()).toEqual([
    ["71", "Waive"],
    ["72", "Correct"],
    ["73", "Correct"],
    ["74", "Correct"],
    ["80", "Correct"],
    ["81", "Correct"],
  ]);
});

test("with credit that is not applied, only payments and waivers keep Correct (step 6)", async () => {
  amounts = { ...amounts, unappliedCredit: 3 };
  const tab = await openTab();

  expect(tab.entryButtons()).toEqual([
    ["80", "Correct"],
    ["81", "Correct"],
  ]);
});

test("while Finish is offered, only the entry that waits for its credit keeps Correct, and while Finish runs, none (step 6)", async () => {
  amounts = { ...amounts, deposit: { ...amounts.deposit, unfinished: true } };
  const tab = await openTab();

  expect(tab.entryButtons()).toEqual([["72", "Correct"]]);

  client.POST.mockReturnValue(new Promise(() => undefined));
  tab.press("Finish");
  expect(tab.entryButtons()).toEqual([]);
});

test("a payment is corrected in part, for a reason, and after typing confirm (step 7)", async () => {
  client.POST.mockResolvedValue(answer(204));
  const tab = await openTab();
  tab.press("Correct", tab.row("80"));

  expect(tab.dialog()[0]).toContain("Correct entry 80");
  expect(tab.dialog()[0]).toContain("Mei Ling Tan will owe the amount again.");
  expect(tab.field("Amount").props["value"]).toBe("12.50");
  const correct = () => {
    const [dialog] = tab.all((each) => each.type === "dialog");
    tab.press("Correct", dialog);
  };

  // Each field alone keeps the button disabled.
  tab.type("Reason", " Recorded twice ");
  correct();
  tab.type("Type confirm", "confirm");
  tab.type("Amount", "12.51");
  expect(tab.text()).toContain("Type an amount from 0.01 to 12.50.");
  correct();
  tab.type("Amount", "10.25");
  tab.type("Reason", " ");
  correct();
  expect(client.POST).not.toHaveBeenCalled();

  tab.type("Reason", " Recorded twice ");
  correct();
  // One press is one request (FE-007).
  correct();
  expect(tab.text()).toContain("Correcting…");
  expect(client.POST).toHaveBeenCalledExactlyOnceWith(
    "/api/v1/patrons/{id}/fines/credits/{creditId}/correction",
    {
      params: { path: { id: "42", creditId: "80" } },
      body: { reason: "Recorded twice", amount: 10.25, correctable: 12.5 },
    },
  );
});

test.each([
  [
    "81",
    "Mei Ling Tan will owe 5.00 again.",
    "/api/v1/patrons/{id}/fines/credits/{creditId}/correction",
    {
      params: { path: { id: "42", creditId: "81" } },
      body: { reason: "Wrong patron", amount: 5, correctable: 5 },
    },
  ],
  [
    "73",
    "Use this when the entry is wrong.",
    "/api/v1/patrons/{id}/fines/charges/{chargeId}/correction",
    {
      params: { path: { id: "42", chargeId: "73" } },
      body: { reason: "Wrong patron" },
    },
  ],
])(
  "entry %s is corrected as a whole, without the field Amount (step 7)",
  async (id, text, path, request) => {
    client.POST.mockResolvedValue(answer(204));
    const tab = await openTab();
    tab.press("Correct", tab.row(id));

    expect(tab.dialog()[0]).toContain(text);
    expect(
      tab
        .all((each) => each.type === "label")
        .map(textOf)
        .some((label) => label.startsWith("Amount")),
    ).toBe(false);
    tab.type("Reason", "Wrong patron");
    tab.type("Type confirm", "confirm");
    tab.press("Correct", tab.all((each) => each.type === "dialog")[0]);

    expect(client.POST).toHaveBeenCalledExactlyOnceWith(path, request);
  },
);

/** Corrects the waiver 81, and waits for the answer. */
async function correctWaiver(tab: Awaited<ReturnType<typeof openTab>>) {
  tab.press("Correct", tab.row("81"));
  tab.type("Reason", "Wrong patron");
  tab.type("Type confirm", "confirm");
  tab.press("Correct", tab.all((each) => each.type === "dialog")[0]);
  await tab.settled();
}

test("after a correction, the tab says so and loads everything again, both tables at page 1 (step 8)", async () => {
  client.POST.mockResolvedValue(answer(204));
  const tab = await openTab();
  for (const section of tab.all((each) => each.type === "section")) {
    tab.press("Next", section);
    await tab.settled();
  }
  expect(askedPages().pages).toEqual([
    "charges 1",
    "credits 1",
    "charges 2",
    "credits 2",
  ]);

  await correctWaiver(tab);

  expect(tab.dialog()).toEqual([]);
  expect(tab.text()).toContain("Entry 81 corrected.");
  expect(onAnswered).toHaveBeenCalled();
  expect(askedPages()).toEqual({ pages: ["charges 1", "credits 1"], loads: 3 });
  expect(tab.entryButtons()).not.toEqual([]);
});

test("a refused correction shows the backend's answer, loads again, and hides nothing (step 8)", async () => {
  client.POST.mockResolvedValue(
    answer(409, {
      title: "Amount changed",
      detail: "0.00 of this entry can still be corrected. Check the entries.",
      code: "fines.correction_changed",
    }),
  );
  const tab = await openTab();
  askedPages();
  await correctWaiver(tab);

  expect(tab.dialog()).toEqual([]);
  expect(tab.text()).toContain("Amount changed");
  expect(tab.text()).toContain(
    "0.00 of this entry can still be corrected. Check the entries.",
  );
  expect(askedPages().loads).toBe(3);
  expect(tab.entryButtons()).not.toEqual([]);
});

test("a correction that failed hides every button that writes for one minute, and then loads again (step 8)", async () => {
  client.POST.mockRejectedValue(new Error("No connection."));
  const tab = await openTab();
  askedPages();
  await correctWaiver(tab);

  expect(tab.text()).toContain(
    "The correction may have been recorded. Wait one minute, then check the charges below before you try again.",
  );
  expect(tab.entryButtons()).toEqual([]);
  expect(tab.buttons().filter((text) => text.startsWith("Pay"))).toEqual([]);
  expect(askedPages().loads).toBe(3);

  vi.advanceTimersByTime(59_999);
  await tab.settled();
  expect(tab.entryButtons()).toEqual([]);
  vi.advanceTimersByTime(1);
  await tab.settled();
  expect(askedPages().loads).toBe(3);
  expect(tab.entryButtons()).not.toEqual([]);
});

test("the Waive dialog of a reversed payment warns about a deposit (step 9)", async () => {
  const tab = await openTab();
  tab.press("Waive", tab.row("71"));

  expect(tab.dialog()[0]).toContain(
    "Do not waive it if the payment was for a deposit. Use Hand back or Terminate to give back a deposit.",
  );
});
