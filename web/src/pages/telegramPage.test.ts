import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter } from "react-router";
import { beforeEach, expect, test, vi } from "vitest";
import { Sidebar } from "@/app/Sidebar";
import type { Outcome } from "@/api/settle";
import { notLoaded, type Loaded } from "@/lib/load";
import type { Paged, usePagedLoad } from "@/lib/useLoad";
import type { TelegramLinkPage } from "@/telegram/answers";
import { TelegramPage } from "./TelegramPage";

/**
 * The page "Telegram" of brief 062, part 2. The server renderer runs no
 * effect, so the load is replaced: a test sets what it has brought, and
 * reads the load that the page asks for.
 */
type Found = Paged<TelegramLinkPage & { text: string }>;
const paged = vi.hoisted((): { state: unknown; load: unknown } => ({
  state: undefined,
  load: undefined,
}));
const post = vi.hoisted(() => vi.fn());
vi.mock("@/lib/useLoad", () => ({
  usePagedLoad: ((load) => {
    paged.load = load;
    return {
      state: paged.state,
      setPage: () => undefined,
      reload: () => undefined,
    };
  }) as typeof usePagedLoad,
}));
vi.mock("@/api/api", () => ({ api: { POST: post } }));

beforeEach(() => {
  post.mockReset();
});

function draw(state: Loaded<Found>): string {
  paged.state = state;
  return renderToStaticMarkup(
    createElement(MemoryRouter, null, createElement(TelegramPage)),
  );
}

const loaded = (data: Partial<Found>): Loaded<Found> => ({
  state: "loaded",
  data: { total: 0, links: [], text: "", page: 1, pageSize: 20, ...data },
});

const links: TelegramLinkPage["links"] = [
  {
    chatId: "123456789",
    patron: { id: "51", cardNumber: "415", name: "Mei Ling Tan" },
    reminder: true,
    registeredAt: "2026-12-20T15:02:11+08:00",
  },
  {
    chatId: "-1002003",
    patron: null,
    reminder: false,
    registeredAt: "2026-12-19T09:30:00+08:00",
  },
];

test("Telegram is the last entry of the group Patrons, after Add patron (step 1)", () => {
  const sidebar = renderToStaticMarkup(
    createElement(MemoryRouter, null, createElement(Sidebar)),
  );
  const addPatron = sidebar.indexOf('href="/patrons/new"');
  const telegram = sidebar.indexOf('href="/telegram"');
  expect(telegram).toBeGreaterThan(addPatron);
  expect(telegram).toBeLessThan(sidebar.indexOf(">Circulation<"));
});

test("the page draws the empty search field and the table's headings at once (steps 2 and 3)", () => {
  const html = draw(notLoaded);

  expect(html).toMatch(/<label\b[^>]*>Card number or chat ID<\/label>/);
  expect(html).toMatch(/<input\b[^>]*value=""/);
  const headings = [...html.matchAll(/<th\b[^>]*>(?:<[^>]*>)*([^<]*)/g)].map(
    (match) => match[1],
  );
  expect(headings).toEqual([
    "#",
    "Patron",
    "Chat ID",
    "Reminder",
    "Registered",
    // For a screen reader only.
    "Actions",
  ]);
  expect(html).not.toContain("Total:");
});

test("each link is a row with its number in the whole list and Remove (step 2)", () => {
  const html = draw(loaded({ total: 22, links, page: 2 }));

  const rows = html
    .split("<tr")
    .slice(2)
    .map((row) =>
      [...row.matchAll(/<td\b[^>]*>(.*?)<\/td>/g)].map((cell) =>
        cell[1]?.replace(/<[^>]*>/g, ""),
      ),
    );
  expect(rows).toEqual([
    [
      "21",
      "Mei Ling Tan (0415)",
      "123456789",
      "On",
      "2026-12-20 15:02",
      "Remove",
    ],
    ["22", "Patron not found", "-1002003", "Off", "2026-12-19 09:30", "Remove"],
  ]);
  expect(html.match(/<a\b[^>]*>/g)).toEqual([
    expect.stringMatching(
      /href="\/patrons\/51".*target="_blank"|target="_blank".*href="\/patrons\/51"/,
    ),
  ]);
  expect(html).toContain("Total: 22 chats");
  expect(html).toContain("Showing 21 to 22 of 22. Page 2 of 2.");
});

test("without a link, the page says why there is no list (steps 2 and 3)", () => {
  expect(draw(loaded({}))).toContain("No Telegram chat is registered yet.");
  const noMatch = draw(loaded({ text: "999" }));
  expect(noMatch).toContain("No Telegram chat matches this search.");
  expect(noMatch).not.toContain("<table");
});

test("a failure shows Try again (step 9)", () => {
  const html = draw({
    state: "failed",
    failure: { kind: "internal", status: 503 },
  });
  expect(html).toContain("Internal error");
  expect(html).toContain(">Try again</button>");
});

test("the list asks for every link when the page opens, in the body of a POST (step 2)", async () => {
  draw(notLoaded);
  post.mockResolvedValue({
    data: { total: 2, links },
    response: new Response(null, { status: 200 }),
  });
  const load = paged.load as (
    page: number,
    pageSize: number,
    signal: AbortSignal,
  ) => Promise<Outcome<unknown>>;
  const { signal } = new AbortController();

  expect(await load(1, 14, signal)).toEqual({
    ok: true,
    data: { total: 2, links, text: "" },
  });
  expect(post).toHaveBeenCalledExactlyOnceWith(
    "/api/v1/telegram-links/search",
    { body: { text: null, page: 1, pageSize: 14 }, signal },
  );
});
