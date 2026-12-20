import { createElement, type FunctionComponent } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter, Route, Routes } from "react-router";
import { afterEach, expect, test, vi } from "vitest";
import { noAnswer } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import { recentPatronsKey } from "@/home/recentPatrons";
import { patronSearchLabel, patronsMemory } from "@/patrons/patronsList";
import type { BookReturn } from "@/returns/answers";
import {
  createReturnSender,
  mayHaveBeenReturnedHomeSentence,
} from "@/returns/returns";
import { fakeStorage } from "@/test/fakeStorage";
import { titleSearchLabel, titlesMemory } from "@/titles/titlesList";
import { HomePage } from "./HomePage";
import { PatronsPage } from "./PatronsPage";
import { TitlesPage } from "./TitlesPage";

/** Brief 043: what the home page draws first, and how it hands a text to a list. */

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

test("the cursor starts in Find a patron, and not in Return a book (step 2)", () => {
  const html = firstRender("/", HomePage);

  const findPatron = inputWithPlaceholder(html, patronSearchLabel);
  const returnBook = inputWithPlaceholder(html, "Scan a barcode");
  const findTitle = inputWithPlaceholder(html, titleSearchLabel);
  expect(findPatron).toMatch(/autofocus/i);
  expect(returnBook).toBeDefined();
  expect(returnBook).not.toMatch(/autofocus/i);
  expect(findTitle).toBeDefined();
  expect(findTitle).not.toMatch(/autofocus/i);
  expect(inputs(html).filter((tag) => /autofocus/i.test(tag))).toHaveLength(1);
});

test("Find a title follows the Titles list's own field, which includes the barcode (step 2, and brief 041)", () => {
  expect(titleSearchLabel).toBe("Title, author, ISBN or barcode");
  expect(patronSearchLabel).toBe("Card number, name, IC or mobile");
});

test("Return a book has the field and Return, and no box Damaged (step 2)", () => {
  const html = firstRender("/", HomePage);

  expect(html).toMatch(/<button[^>]*type="submit"[^>]*>Return<\/button>/);
  expect(html).not.toContain('type="checkbox"');
  expect(html).not.toContain("Damaged");
});

test("the counts show a dash while they load, and the page shows no Loading message (step 3, and FE-007)", () => {
  const html = firstRender("/", HomePage);

  for (const label of [
    "Checked out today",
    "Returned today",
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
  expect(inputWithPlaceholder(html, patronSearchLabel)).toBeDefined();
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

test("Find a patron opens the Patrons list with the text in its field, from navigation state that holds no text (step 2, and part 4)", () => {
  const state = patronsMemory.handOver("tan");

  expect(JSON.stringify(state)).not.toContain("tan");
  const html = firstRender("/patrons", PatronsPage, state, "from-home");
  const field = inputs(html).find((tag) => /autofocus/i.test(tag));
  expect(field).toContain('value="tan"');
});

test("Find a title opens the Titles list with the text in its field (step 2)", () => {
  const state = titlesMemory.handOver("prince");

  const html = firstRender("/titles", TitlesPage, state, "from-home");
  const field = inputs(html).find((tag) => /autofocus/i.test(tag));
  expect(field).toContain('value="prince"');
});

test("a list opened without a text, or with an older hand-over, starts empty", () => {
  const older = patronsMemory.handOver("lim");
  patronsMemory.handOver("tan");

  for (const state of [undefined, older, { listHandOver: "1" }]) {
    const html = firstRender("/patrons", PatronsPage, state, "sidebar");
    const field = inputs(html).find((tag) => /autofocus/i.test(tag));
    expect(field).toContain('value=""');
  }
});

test("after a server failure, the home page's panel sends staff to Recent returns on the page Return books (step 2)", async () => {
  const send = (): Promise<Outcome<BookReturn>> =>
    Promise.resolve({ ok: false, failure: noAnswer });
  const press = createReturnSender(send, mayHaveBeenReturnedHomeSentence);

  const pressed = press("30001", false);
  if (pressed.kind !== "sent") throw new Error("not sent");

  expect(await pressed.answer).toEqual({
    kind: "failed",
    failure: noAnswer,
    sentence:
      "The book may have been returned. Look for it in Recent returns on the page Return books. If it is not there, scan it again.",
  });
});

test("a refusal on the home page shows the backend's title and detail only, as on Return books", async () => {
  const failure = {
    kind: "problem",
    status: 409,
    title: "Not on loan",
    detail: "The book with barcode 30001 is not on loan.",
  } as const;
  const send = (): Promise<Outcome<BookReturn>> =>
    Promise.resolve({ ok: false, failure });
  const press = createReturnSender(send, mayHaveBeenReturnedHomeSentence);

  const pressed = press("30001", false);
  if (pressed.kind !== "sent") throw new Error("not sent");

  expect(await pressed.answer).toEqual({ kind: "refused", failure });
});
