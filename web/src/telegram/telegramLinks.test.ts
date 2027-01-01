import { describe, expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { TelegramLink } from "./answers";
import {
  enterSearch,
  noLinksMessage,
  notNumberMessage,
  pageInsteadOf,
  removalView,
  telegramLinkRow,
  telegramLinkSearch,
  telegramTotalLine,
} from "./telegramLinks";

/** Brief 062, part 2, steps 2 to 9. */

const link: TelegramLink = {
  chatId: "123456789",
  patron: { id: "51", cardNumber: "415", name: "Mei Ling Tan" },
  reminder: true,
  registeredAt: "2026-12-20T15:02:11+08:00",
};

describe("a row of the list (step 2)", () => {
  test("names the patron with a link, the chat, the reminder, and the time in the library's time zone", () => {
    expect(telegramLinkRow(link)).toMatchObject({
      chatId: "123456789",
      patron: { link: "/patrons/51", text: "Mei Ling Tan (0415)" },
      reminder: "On",
      registered: "2026-12-20 15:02",
    });
    expect(telegramLinkRow({ ...link, reminder: false }).reminder).toBe("Off");
  });

  test("says Patron not found, without a link, when the patron no longer exists", () => {
    expect(telegramLinkRow({ ...link, patron: null }).patron).toEqual({
      link: undefined,
      text: "Patron not found",
    });
  });
});

describe("the texts of a removal (steps 5 and 6)", () => {
  test("name the patron and the chat", () => {
    expect(telegramLinkRow(link)).toMatchObject({
      removeText:
        "Mei Ling Tan (0415), chat 123456789, will no longer receive reminders and notices. The patron can register again with /register.",
      removedLine: "Removed: Mei Ling Tan (0415), chat 123456789.",
    });
  });

  test("name only the chat when the patron no longer exists", () => {
    expect(
      telegramLinkRow({ ...link, chatId: "-1002003", patron: null }),
    ).toMatchObject({
      removeText: "Chat -1002003 will no longer receive reminders and notices.",
      removedLine: "Removed: chat -1002003.",
    });
  });
});

describe("the search (steps 3 and 4)", () => {
  test.each([
    ["0415", "0415"],
    ["  415\t", "415"],
    ["-1002003", "-1002003"],
  ])("Enter with %j sends the text %j", (typed, text) => {
    const entered = enterSearch(typed);
    expect(entered).toEqual({ kind: "applied", text });
    expect(telegramLinkSearch(text, 2, 20)).toEqual({
      text,
      page: 2,
      pageSize: 20,
    });
  });

  test.each(["", "   "])("Enter with %j asks for every link", (typed) => {
    expect(enterSearch(typed)).toEqual({ kind: "applied", text: "" });
    expect(telegramLinkSearch("", 1, 20).text).toBeNull();
  });

  test.each(["12a", "Mei", "-", "--5", "5-", "12 34", "+12", "1.5", "１２"])(
    "Enter with %j, which is not a number, sends nothing",
    (typed) => {
      expect(enterSearch(typed)).toEqual({ kind: "not-number" });
    },
  );

  test("the messages are the brief's", () => {
    expect(notNumberMessage).toBe(
      "Type a card number or a chat ID in digits only.",
    );
    expect(noLinksMessage("")).toBe("No Telegram chat is registered yet.");
    expect(noLinksMessage("415")).toBe("No Telegram chat matches this search.");
  });
});

test("the total counts chats (step 2)", () => {
  expect(telegramTotalLine(212)).toBe("Total: 212 chats");
  expect(telegramTotalLine(1)).toBe("Total: 1 chat");
  expect(telegramTotalLine(1284)).toBe("Total: 1,284 chats");
});

describe("the answer to a removal", () => {
  const row = telegramLinkRow(link);

  test("a removal shows the green line, and the list loads again (step 6)", () => {
    expect(removalView({ ok: true, data: undefined }, row)).toEqual({
      kind: "removed",
      line: "Removed: Mei Ling Tan (0415), chat 123456789.",
      reloads: true,
    });
  });

  test("a link that is already gone shows the backend's answer, and the list loads again (step 8)", () => {
    const failure: Failure = {
      kind: "problem",
      status: 404,
      title: "Chat not found",
      detail: "This chat was already removed.",
      code: "telegram_links.not_found",
    };
    expect(removalView({ ok: false, failure }, row)).toEqual({
      kind: "failed",
      failure,
      reloads: true,
    });
  });

  test("any other failure keeps the list, so that staff can press Remove again (step 9)", () => {
    for (const failure of [
      { kind: "internal", status: 503 },
      noAnswer,
    ] satisfies Failure[]) {
      expect(removalView({ ok: false, failure }, row)).toEqual({
        kind: "failed",
        failure,
        reloads: false,
      });
    }
  });
});

test("a page past the end gives way to the last page (step 6)", () => {
  // The only link on page 3 was removed: 40 links fill two pages of 20.
  expect(pageInsteadOf({ page: 3, pageSize: 20, total: 40 })).toBe(2);
  expect(pageInsteadOf({ page: 3, pageSize: 20, total: 41 })).toBeUndefined();
  // The last link of all was removed.
  expect(pageInsteadOf({ page: 1, pageSize: 20, total: 0 })).toBeUndefined();
});
