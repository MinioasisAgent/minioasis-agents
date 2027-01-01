import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter } from "react-router";
import { afterEach, beforeEach, expect, test, vi } from "vitest";
import { Sidebar } from "@/app/Sidebar";
import { newTab } from "@/lib/links";
import { cellsOf, openScreen, textOf } from "@/test/screen";
import { screenPageSize } from "@/test/screenParts";
import { MoneyPage } from "./MoneyPage";

/** The page "Money" (brief 061, part 2, steps 1 to 5). */
vi.mock("react", async (importActual) => ({
  ...(await importActual<typeof import("react")>()),
  ...(await import("@/test/screen")).hooks,
}));
vi.mock("@/components/ResizableTable", async () => {
  return (await import("@/test/screenParts")).tableParts;
});
vi.mock("@/lib/useWindowPageSize", async () => {
  return (await import("@/test/screenParts")).pageSizeParts;
});
const post = vi.hoisted(() => vi.fn());
vi.mock("@/api/api", () => ({ api: { POST: post } }));

const moneyPath = "/api/v1/money/search";
const depositsPath = "/api/v1/money/deposits/search";

interface Request {
  path: string;
  body: Record<string, unknown>;
  signal: AbortSignal;
  answer: (data: object) => void;
  refuse: (status: number, problem?: object) => void;
}

/** The requests that the page has sent, oldest first. A test answers each itself. */
let requests: Request[];

beforeEach(() => {
  vi.useFakeTimers({
    toFake: ["setTimeout", "clearTimeout", "Date"],
    now: new Date(2027, 0, 5, 9, 30),
  });
  requests = [];
  post.mockReset();
  post.mockImplementation(
    (
      path: string,
      { body, signal }: { body: Record<string, unknown>; signal: AbortSignal },
    ) =>
      new Promise((resolve) => {
        requests.push({
          path,
          body,
          signal,
          answer: (data) => {
            resolve({ data, response: new Response(null, { status: 200 }) });
          },
          refuse: (status, problem = { title: "Internal error" }) => {
            resolve({
              error: problem,
              response: new Response(null, {
                status,
                headers: { "Content-Type": "application/problem+json" },
              }),
            });
          },
        });
      }),
  );
});

afterEach(() => {
  vi.useRealTimers();
});

const meiLing = { id: "51", cardNumber: "123", name: "Mei Ling Tan" };
const deleted = { id: "52", cardNumber: null, name: null };

/** The answer of `searchMoney`, whose total of received cash tells the answers apart. */
const money = (received: number, total = 45) => ({
  totals: {
    received,
    handedBack: 20,
    cash: received - 20,
    donated: 0,
    kept: 0,
    waived: 0,
    depositsHeld: 1250,
  },
  total,
  entries:
    total === 0
      ? []
      : [
          {
            at: "2027-01-05T09:02:11+08:00",
            kind: "deposit_handed_back",
            amount: 20,
            cash: -20,
            deposit: 0,
            patron: meiLing,
          },
          {
            at: "2027-01-05T09:00:00+08:00",
            kind: "payment",
            amount: 50,
            cash: 50,
            deposit: 0,
            patron: deleted,
          },
        ],
});

const deposits = (total = 45) => ({
  total,
  deposits: total === 0 ? [] : [{ patron: meiLing, held: 50, owes: 5 }],
});

/** The requests sent since the last call, as their path and body. */
function sent() {
  const since = requests.slice(seen).map(({ path, body }) => [path, body]);
  seen = requests.length;
  return since;
}
let seen = 0;
beforeEach(() => {
  seen = 0;
});

/** The newest request to `path`. */
function last(path: string): Request {
  const found = requests.filter((each) => each.path === path).at(-1);
  if (found === undefined) {
    throw new Error(`The page sent nothing to ${path}.`);
  }
  return found;
}

/** The page after both parts have arrived. */
async function openPage() {
  const page = openScreen(createElement(MoneyPage));
  last(moneyPath).answer(money(111));
  last(depositsPath).answer(deposits());
  await page.settled();
  sent();
  return page;
}

type Screen = ReturnType<typeof openScreen>;

/** Waits as long as the page waits after the last change of a date. */
async function afterTyping(page: Screen) {
  vi.advanceTimersByTime(300);
  await page.settled();
}

const section = (page: Screen, index: number) =>
  page.all((each) => each.type === "section")[index];

test("Money is the last entry of the group Circulation, after History", () => {
  const sidebar = renderToStaticMarkup(
    createElement(MemoryRouter, null, createElement(Sidebar)),
  );
  const history = sidebar.indexOf('href="/history"');
  const entry = sidebar.search(/<a\b[^>]*href="\/money"[^>]*>.*?Money<\/a>/);
  const catalogue = sidebar.indexOf(">Catalogue<");

  expect(entry).toBeGreaterThan(history);
  expect(entry).toBeLessThan(catalogue);
  expect(sidebar.slice(history, catalogue).match(/<li\b/g) ?? []).toHaveLength(
    1,
  );
});

test("the page opens with today in both fields, asks for both parts, and draws its layout at once (steps 1 to 4)", () => {
  const page = openScreen(createElement(MoneyPage));

  expect(page.field("From").props["value"]).toBe("2027-01-05");
  expect(page.field("To").props["value"]).toBe("2027-01-05");
  expect(sent()).toEqual([
    [
      moneyPath,
      {
        from: "2027-01-05",
        to: "2027-01-05",
        page: 1,
        pageSize: screenPageSize,
      },
    ],
    [depositsPath, { on: "2027-01-05", page: 1, pageSize: screenPageSize }],
  ]);
  expect(
    page.all((each) => each.type === "th").map((each) => textOf(each)),
  ).toEqual([
    "When",
    "Entry",
    "Patron",
    "Amount",
    "Cash",
    "Deposit",
    "Patron",
    "Deposit held",
    "Owes today",
  ]);
  expect(page.text()).toContain("Deposits held at the end of 2027-01-05");
  expect(page.text()).toContain(
    "A deposit counts from the moment it is recorded. If the patron still owes money, open the Fines tab to see whether the deposit was paid.",
  );
  expect(page.text()).not.toContain("Total:");
});

test("both parts show their rows, and a patron opens in a new tab (steps 3 and 4)", async () => {
  const page = await openPage();

  expect(page.text()).toContain("111.00");
  expect(page.rows(0).map(cellsOf)).toEqual([
    [
      "2027-01-05 09:02",
      "Deposit handed back",
      "Mei Ling Tan (0123)",
      "20.00",
      "−20.00",
      "—",
    ],
    [
      "2027-01-05 09:00",
      "Payment",
      "Deleted patron 52",
      "50.00",
      "+50.00",
      "—",
    ],
  ]);
  expect(page.rows(1).map(cellsOf)).toEqual([
    ["Mei Ling Tan (0123)", "50.00", "5.00"],
  ]);
  const links = page.all((each) => each.props["to"] !== undefined);
  expect(links.map((link) => link.props)).toEqual([
    expect.objectContaining({ to: "/patrons/51", ...newTab }),
    expect.objectContaining({ to: "/patrons/51", ...newTab }),
  ]);
});

test("each table has its own pages (step 5)", async () => {
  const page = await openPage();

  page.press("Next", section(page, 0));
  expect(sent()).toEqual([[moneyPath, expect.objectContaining({ page: 2 })]]);
  // The rows and the totals of the same dates stay while another page loads.
  expect(page.text()).toContain("111.00");

  page.press("Next", section(page, 1));
  expect(sent()).toEqual([
    [depositsPath, { on: "2027-01-05", page: 2, pageSize: screenPageSize }],
  ]);
});

test("a change of a date loads both parts again at page 1, once staff stop typing (steps 1 and 4)", async () => {
  const page = await openPage();
  page.press("Next", section(page, 0));
  page.press("Next", section(page, 1));
  last(moneyPath).answer(money(111));
  last(depositsPath).answer(deposits());
  await page.settled();
  sent();

  page.type("From", "2026-12-01");
  vi.advanceTimersByTime(299);
  page.type("To", "2027-01-04");
  vi.advanceTimersByTime(299);
  await page.settled();
  expect(sent()).toEqual([]);
  vi.advanceTimersByTime(1);
  await page.settled();

  expect(sent()).toEqual([
    [
      moneyPath,
      {
        from: "2026-12-01",
        to: "2027-01-04",
        page: 1,
        pageSize: screenPageSize,
      },
    ],
    [depositsPath, { on: "2027-01-04", page: 1, pageSize: screenPageSize }],
  ]);
  expect(page.text()).toContain("Deposits held at the end of 2027-01-04");
});

test("the amounts of the old dates go as soon as a date changes", async () => {
  const page = await openPage();

  page.type("From", "2026-12-01");

  expect(page.text()).not.toContain("111.00");
  expect(page.rows(0)).toEqual([]);
  expect(page.rows(1)).toEqual([]);

  await afterTyping(page);
  expect(page.text()).not.toContain("111.00");
  last(moneyPath).answer(money(222));
  await page.settled();
  expect(page.text()).toContain("222.00");
  expect(page.rows(0)).toHaveLength(2);
});

test("a late answer for old dates does not replace a newer one", async () => {
  const page = openScreen(createElement(MoneyPage));
  const [oldMoney, oldDeposits] = requests;
  page.type("To", "2027-01-06");
  await afterTyping(page);
  expect(oldMoney?.signal.aborted).toBe(true);
  expect(oldDeposits?.signal.aborted).toBe(true);

  last(moneyPath).answer(money(222));
  last(depositsPath).answer(deposits());
  await page.settled();
  oldMoney?.answer(money(111, 0));
  oldDeposits?.answer(deposits(0));
  await page.settled();

  expect(page.text()).toContain("222.00");
  expect(page.text()).not.toContain("111.00");
  expect(page.rows(1)).toHaveLength(1);
});

test.each(["From", "To"])(
  "an empty %s sends nothing, says so, and shows no amount of other dates",
  async (field) => {
    const page = await openPage();

    page.type(field, "");
    await afterTyping(page);

    expect(sent()).toEqual([]);
    expect(page.text()).toContain("Type a date.");
    expect(page.field(field).props["aria-invalid"]).toBe(true);
    expect(page.text()).not.toContain("111.00");

    // The same date again needs no new request.
    page.type(field, "2027-01-05");
    await afterTyping(page);
    expect(sent()).toEqual([]);
    expect(page.text()).not.toContain("Type a date.");
    expect(page.text()).toContain("111.00");
  },
);

test("a From after the To shows the backend's refusal under the fields, with no amount and no Try again, until a date changes (step 1)", async () => {
  const page = await openPage();
  page.type("From", "2027-01-06");
  await afterTyping(page);
  last(moneyPath).refuse(400, {
    title: "Invalid dates",
    detail: 'The "from" date must not be after the "to" date.',
    code: "money.invalid_date_range",
  });
  last(depositsPath).answer(deposits());
  await page.settled();

  expect(page.text()).toContain(
    'Invalid dates The "from" date must not be after the "to" date.',
  );
  expect(page.field("From").props["aria-invalid"]).toBe(true);
  expect(page.buttons()).not.toContain("Try again");
  expect(page.text()).not.toContain("Not available");
  expect(page.rows(0)).toEqual([]);
  // The deposits held at the end of "To" do not depend on "From".
  expect(page.rows(1)).toHaveLength(1);

  page.type("From", "2027-01-05");
  expect(page.text()).not.toContain("Invalid dates");
});

test("each part shows its own failure, and Try again loads only that part (step 5)", async () => {
  const page = openScreen(createElement(MoneyPage));
  last(moneyPath).refuse(503);
  last(depositsPath).refuse(503);
  await page.settled();
  sent();

  expect(page.text()).toContain("Not available");
  expect(page.buttons()).toEqual(
    expect.arrayContaining(["Try again", "Try again"]),
  );

  page.press("Try again", section(page, 0));
  expect(sent()).toEqual([[moneyPath, expect.objectContaining({ page: 1 })]]);
  last(moneyPath).answer(money(111));
  await page.settled();
  expect(page.text()).toContain("111.00");
  expect(page.rows(0)).toHaveLength(2);

  page.press("Try again", section(page, 1));
  expect(sent()).toEqual([
    [depositsPath, expect.objectContaining({ on: "2027-01-05" })],
  ]);
  last(depositsPath).answer(deposits());
  await page.settled();
  expect(page.rows(1)).toHaveLength(1);
  expect(page.buttons()).not.toContain("Try again");
});

test("a period without entries, and a day without deposits, say so", async () => {
  const page = openScreen(createElement(MoneyPage));
  last(moneyPath).answer(money(0, 0));
  last(depositsPath).answer(deposits(0));
  await page.settled();

  expect(page.text()).toContain("No entries.");
  expect(page.text()).toContain("No deposits held.");
  expect(page.text()).toContain("−20.00");
});
