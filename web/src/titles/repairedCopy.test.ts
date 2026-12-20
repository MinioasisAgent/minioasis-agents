import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { beforeEach, expect, test, vi } from "vitest";
import { noAnswer } from "@/api/failure";
import type { Copy } from "./answers";
import { LostChangePanel, TitleCopies } from "./TitleCopies";
import { hasRepairedButton, lostChangeView } from "./lostCopy";
import { markCopyRepaired } from "./titleApi";

/** Brief 044, part 2, step 8: "Repaired" on the title's page. */

// The API client is replaced, so that each test gives the answer that the
// backend would give.
const client = vi.hoisted(() => ({ DELETE: vi.fn() }));
vi.mock("@/api/api", () => ({ api: client }));

beforeEach(() => {
  client.DELETE.mockReset();
});

const copy = (id: string, barcode: string, status: string[]): Copy => ({
  id,
  barcode,
  shelfMark: null,
  source: null,
  price: null,
  status,
  checkoutCount: 0,
  lastCheckout: null,
  dateAdded: null,
  lastModified: null,
});

test("a copy whose status includes Damaged has Repaired, also when it is on loan or lost (rule 6)", () => {
  expect(hasRepairedButton(["damaged"])).toBe(true);
  expect(hasRepairedButton(["checked_out", "damaged"])).toBe(true);
  expect(hasRepairedButton(["lost", "damaged"])).toBe(true);
  expect(hasRepairedButton(["available"])).toBe(false);
  expect(hasRepairedButton([])).toBe(false);
});

test("the copies table shows Repaired next to the other buttons of a damaged copy only", () => {
  const html = renderToStaticMarkup(
    createElement(TitleCopies, {
      titleId: "42",
      copies: [
        copy("17", "B1", ["available"]),
        copy("18", "B2", ["damaged"]),
        copy("19", "B3", ["checked_out", "damaged"]),
      ],
      busy: false,
      reloadFailure: undefined,
      onCopiesChanged: () => undefined,
    }),
  );

  const rows = html.split(/<tr\b/).slice(-3);
  expect(rows[0]).not.toContain(">Repaired</button>");
  expect(rows[1]).toMatch(
    />Mark lost<\/button>.*>Repaired<\/button>.*>Remove<\/button>/,
  );
  expect(rows[2]).toContain(">Repaired</button>");
});

test("Repaired sends DELETE .../damaged and asks nothing", async () => {
  client.DELETE.mockResolvedValue({
    data: undefined,
    error: undefined,
    response: new Response(null, { status: 204 }),
  });

  expect(await markCopyRepaired("42", "17")).toEqual({
    ok: true,
    data: undefined,
  });
  expect(client.DELETE).toHaveBeenCalledWith(
    "/api/v1/titles/{id}/copies/{copyId}/damaged",
    { params: { path: { id: "42", copyId: "17" } } },
  );
});

test("a refusal shows the backend's text under the table", async () => {
  const body = {
    title: "Copy not found",
    detail: "No copy was found with identifier 17.",
    code: "titles.copy_not_found",
  };
  client.DELETE.mockResolvedValue({
    error: body,
    response: new Response(JSON.stringify(body), {
      status: 404,
      headers: { "Content-Type": "application/problem+json" },
    }),
  });

  const view = lostChangeView(await markCopyRepaired("42", "17"));
  const html = renderToStaticMarkup(createElement(LostChangePanel, { view }));

  expect(view.kind).toBe("refused");
  expect(html).toContain("No copy was found with identifier 17.");
  expect(html).not.toContain("may not have been saved");
});

test("a failure is followed by the line that the change may not have been saved", async () => {
  client.DELETE.mockRejectedValue(new TypeError("Failed to fetch"));

  const view = lostChangeView(await markCopyRepaired("42", "17"));
  const html = renderToStaticMarkup(createElement(LostChangePanel, { view }));

  expect(view).toEqual({ kind: "unknown", failure: noAnswer });
  // The renderer writes the apostrophe as &#x27;.
  expect(html).toContain(
    "The change may not have been saved. The table now shows the copy&#x27;s current status.",
  );
});
