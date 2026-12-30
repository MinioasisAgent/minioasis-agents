import { createElement, type FunctionComponent } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter, Route, Routes } from "react-router";
import { afterEach, expect, test, vi } from "vitest";
import { noAnswer } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import {
  CheckInIcon,
  CheckOutIcon,
  HistoryIcon,
  PatronsIcon,
  ReadyForPickupIcon,
  TitlesIcon,
  type ColourIcon,
} from "@/components/ColourIcons";
import { recentPatronsKey } from "@/home/recentPatrons";
import type { BookReturn } from "@/returns/answers";
import { createReturnSender } from "@/returns/returns";
import { fakeStorage } from "@/test/fakeStorage";
import { titleSearchLabel, titlesMemory } from "@/titles/titlesList";
import { HomePage } from "./HomePage";
import { TitlesPage } from "./TitlesPage";

/**
 * Briefs 043 and 047: what the home page draws first, and how it hands a text
 * to the Titles list.
 */

afterEach(() => {
  vi.unstubAllGlobals();
});

/** The HTML of the page at `path` with the navigation state `state`, before any answer arrives. */
function firstRender(
  path: string,
  page: FunctionComponent,
  state?: unknown,
  key = "entry",
) {
  return renderToStaticMarkup(
    createElement(
      MemoryRouter,
      { initialEntries: [{ pathname: path, state, key }] },
      createElement(
        Routes,
        null,
        createElement(Route, { path, element: createElement(page) }),
      ),
    ),
  );
}

/** The opening tag of each input. */
const inputs = (html: string) => html.match(/<input\b[^>]*>/g) ?? [];

/** The opening tag of the input whose placeholder is `placeholder`. */
const inputWithPlaceholder = (html: string, placeholder: string) =>
  inputs(html).find((tag) => tag.includes(`placeholder="${placeholder}"`));

test("the cursor starts in Find a patron, and not in Check in (brief 043, step 2, and brief 047, step 5)", () => {
  const html = firstRender("/", HomePage);

  const findPatron = inputWithPlaceholder(html, "Card number");
  const returnBook = inputWithPlaceholder(html, "Scan a barcode");
  const findTitle = inputWithPlaceholder(html, titleSearchLabel);
  expect(findPatron).toMatch(/autofocus/i);
  expect(returnBook).toBeDefined();
  expect(returnBook).not.toMatch(/autofocus/i);
  expect(findTitle).toBeDefined();
  expect(findTitle).not.toMatch(/autofocus/i);
  expect(inputs(html).filter((tag) => /autofocus/i.test(tag))).toHaveLength(1);
});

test("Find a title follows the Titles list's own field, which includes the barcode and the ISSN but not the language (step 2, briefs 041, 048, and 050)", () => {
  expect(titleSearchLabel).toBe("Title, author, ISBN, ISSN or barcode");
});

test("each card and each count shows its own icon before its words (brief 015, part 2, step 7)", () => {
  const html = firstRender("/", HomePage);
  /** What the page draws from each `icon` of the size `className` up to the next text. */
  const wordsAfter = (icon: ColourIcon, className: string) =>
    html
      .split(renderToStaticMarkup(createElement(icon, { className })))
      .slice(1)
      .map((rest) => />([^<]+)</.exec(rest)?.[1]);

  expect(wordsAfter(PatronsIcon, "size-7")).toEqual([
    "Find a patron",
    "Patrons you opened recently",
  ]);
  expect(wordsAfter(CheckInIcon, "size-7")).toEqual(["Check in"]);
  expect(wordsAfter(TitlesIcon, "size-7")).toEqual(["Find a title"]);
  expect(wordsAfter(HistoryIcon, "size-7")).toEqual(["Today at the desk"]);
  expect(wordsAfter(ReadyForPickupIcon, "size-7")).toEqual([
    "Ready for pickup",
  ]);
  expect(wordsAfter(CheckOutIcon, "size-11")).toEqual(["Checked out today"]);
  expect(wordsAfter(CheckInIcon, "size-11")).toEqual(["Checked in today"]);
  expect(wordsAfter(ReadyForPickupIcon, "size-11")).toEqual([
    "Ready for pickup",
  ]);
});

test("Find a patron asks for a card number, and neither find box shows a help text under its field (brief 047, step 5)", () => {
  const html = firstRender("/", HomePage);

  expect(inputWithPlaceholder(html, "Card number")).toContain(
    'aria-label="Find a patron"',
  );
  expect(html).not.toContain("Opens the");
});

test("rule 1 of brief 047: the card Check in has the field, Check in, and an unticked box Damaged after the button", () => {
  const html = firstRender("/", HomePage);

  expect(html).toMatch(/<h2[^>]*>Check in<\/h2>/);
  expect(html).not.toContain("Return a book");
  const form = html.match(/<form[^>]*aria-label="Check in"[^>]*>.*?<\/form>/s);
  expect(form).not.toBeNull();
  const formHtml = form?.[0] ?? "";
  const button = formHtml.search(
    /<button[^>]*type="submit"[^>]*>Check in<\/button>/,
  );
  const box = formHtml.search(/<input[^>]*type="checkbox"[^>]*>/);
  expect(button).toBeGreaterThan(-1);
  expect(box).toBeGreaterThan(button);
  expect(formHtml).toContain("Damaged");
  expect(formHtml.match(/<input[^>]*type="checkbox"[^>]*>/)?.[0]).not.toMatch(
    /checked/,
  );
});

test("the counts show a dash while they load, and the page shows no Loading message (step 3, and FE-007)", () => {
  const html = firstRender("/", HomePage);

  for (const label of [
    "Checked out today",
    "Checked in today",
    "Ready for pickup",
  ]) {
    expect(html).toContain(label);
  }
  expect(html.match(/>—<\/p>/g)).toHaveLength(3);
  expect(html).not.toContain("Loading");
  expect(html).toContain('href="/ready-for-pickup"');
});

test("part 3, rule 2: when localStorage cannot be read, the card says that patrons will appear, and the rest of the page draws", () => {
  vi.stubGlobal("window", {
    get localStorage(): Storage {
      throw new Error("The operation is insecure.");
    },
  });

  const html = firstRender("/", HomePage);

  expect(html).toContain("Patrons you open will appear here.");
  expect(html).toContain("Today at the desk");
  expect(inputWithPlaceholder(html, "Card number")).toBeDefined();
});

test("part 3, rule 2: the card shows one entry for each stored ID, most recent first, each opening the patron's page", () => {
  const storage = fakeStorage();
  storage.setItem(recentPatronsKey, JSON.stringify(["42", "7"]));
  vi.stubGlobal("window", { localStorage: storage });

  const html = firstRender("/", HomePage);

  expect(html).not.toContain("Patrons you open will appear here.");
  const first = html.indexOf('href="/patrons/42"');
  const second = html.indexOf('href="/patrons/7"');
  expect(first).toBeGreaterThan(-1);
  expect(second).toBeGreaterThan(first);
});

test("Find a title opens the Titles list with the text in its field, from navigation state that holds no text (step 2, and part 4)", () => {
  const state = titlesMemory.handOver("prince");

  expect(JSON.stringify(state)).not.toContain("prince");
  const html = firstRender("/titles", TitlesPage, state, "from-home");
  const field = inputs(html).find((tag) => /autofocus/i.test(tag));
  expect(field).toContain('value="prince"');
});

test("a list opened without a text, or with an older hand-over, starts empty", () => {
  const older = titlesMemory.handOver("lim");
  titlesMemory.handOver("prince");

  for (const state of [undefined, older, { listHandOver: "1" }]) {
    const html = firstRender("/titles", TitlesPage, state, "sidebar");
    const field = inputs(html).find((tag) => /autofocus/i.test(tag));
    expect(field).toContain('value=""');
  }
});

test("after a server failure, the home page's panel sends staff to Recent check-ins on the page Check in (step 2)", async () => {
  const send = (): Promise<Outcome<BookReturn>> =>
    Promise.resolve({ ok: false, failure: noAnswer });
  const press = createReturnSender(send, "home");

  const pressed = press("30001", false);
  if (pressed.kind !== "sent") throw new Error("not sent");

  expect(await pressed.answer).toEqual({
    kind: "failed",
    failure: noAnswer,
    sentence:
      "The book may have been checked in. Look for it in Recent check-ins on the page Check in. If it is not there, scan it again.",
  });
});

test("a refusal on the home page shows the backend's title and detail only, as on the page Check in", async () => {
  const failure = {
    kind: "problem",
    status: 409,
    title: "Not on loan",
    detail: "The book with barcode 30001 is not on loan.",
  } as const;
  const send = (): Promise<Outcome<BookReturn>> =>
    Promise.resolve({ ok: false, failure });
  const press = createReturnSender(send, "home");

  const pressed = press("30001", true);
  if (pressed.kind !== "sent") throw new Error("not sent");

  expect(await pressed.answer).toEqual({ kind: "refused", failure });
});

test("rule 1 of brief 047: the card Check in sends the state of Damaged with the barcode", () => {
  const sent: [string, boolean][] = [];
  const send = (barcode: string, damaged: boolean) => {
    sent.push([barcode, damaged]);
    return new Promise<Outcome<BookReturn>>(() => undefined);
  };
  const press = createReturnSender(send, "home");

  press("30001", true);

  expect(sent).toEqual([["30001", true]]);
});

test("rule 2 of brief 047: after a server failure with Damaged ticked, the home page's panel says that the book may have been marked damaged", async () => {
  const failure = {
    kind: "internal",
    status: 502,
    traceId: "00-abc-01-00",
  } as const;
  const send = (): Promise<Outcome<BookReturn>> =>
    Promise.resolve({ ok: false, failure });
  const press = createReturnSender(send, "home");

  const pressed = press("30001", true);
  if (pressed.kind !== "sent") throw new Error("not sent");

  expect(await pressed.answer).toEqual({
    kind: "failed",
    failure,
    sentence:
      "The book may have been checked in and marked damaged. Look for it in Recent check-ins on the page Check in. If it is not there, tick Damaged and scan it again.",
  });
});
