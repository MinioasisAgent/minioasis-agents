import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter, Route, Routes } from "react-router";
import { afterEach, expect, test, vi } from "vitest";
import { fakeStorage } from "@/test/fakeStorage";
import { AppShell } from "./AppShell";

/** Brief 052, part 2, steps 8 and 9, and rule 4: the version label in the header. */

// The notice about the sign-in reads the browser's state, which the server
// renderer cannot; it has nothing to do with the header.
vi.mock("./SignInNotice", () => ({ SignInNotice: () => null }));

afterEach(() => {
  vi.unstubAllGlobals();
});

/** The HTML of the shell around the page at `path`. */
function shellAt(path: string) {
  vi.stubGlobal("window", {
    localStorage: fakeStorage(),
    matchMedia: () => ({ matches: false }),
  });
  return renderToStaticMarkup(
    createElement(
      MemoryRouter,
      { initialEntries: [path] },
      createElement(
        Routes,
        null,
        createElement(
          Route,
          { element: createElement(AppShell) },
          createElement(Route, { path: "*", element: "A page" }),
        ),
      ),
    ),
  );
}

test.each(["/", "/patrons", "/titles/42", "/history"])(
  "the header of %s shows exactly v 0.1.0 directly to the left of the theme button, as small muted text that is no link or button",
  (path) => {
    const header = /<header\b[^>]*>(.*)<\/header>/.exec(shellAt(path))?.[1];

    expect(header).toMatch(
      /<span class="ml-auto text-small text-muted-foreground">v 0\.1\.0<\/span><button\b[^>]*aria-label="Switch to dark theme"/,
    );
    expect(header?.match(/v 0\.1\.0/g)).toHaveLength(1);
  },
);

test('the sidebar entry of /returns under "Circulation" is "Check in" (brief 046, part 2, item 1)', () => {
  const html = shellAt("/");

  expect(html).toMatch(/<a\b[^>]*href="\/returns"[^>]*>.*?Check in<\/a>/s);
  expect(html).not.toContain("Return books");
});
