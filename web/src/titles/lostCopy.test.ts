import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { beforeEach, expect, test, vi } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import type { Outcome } from "@/api/settle";
import type { Copy } from "./answers";
import { LostChangePanel, TitleCopies } from "./TitleCopies";
import {
  lostButtonOf,
  lostChangeView,
  markLostQuestion,
  type LostChangeView,
} from "./lostCopy";
import { markCopyFound, markCopyLost } from "./titleApi";
import { priceCell, priceFieldValue } from "./titlePage";
import { copyStatusText } from "./usage";

/** Brief 031, part 2: the price of a copy, and "Mark lost" and "Found" on the title's page. */

// The API client is replaced, so that each test gives the answer that the
// backend would give.
const client = vi.hoisted(() => ({ POST: vi.fn(), DELETE: vi.fn() }));
vi.mock("@/api/api", () => ({ api: client }));

beforeEach(() => {
  client.POST.mockReset();
  client.DELETE.mockReset();
});

const noContent = () => ({
  data: undefined,
  error: undefined,
  response: new Response(null, { status: 204 }),
});

const failed = (failure: Failure): Outcome<never> => ({ ok: false, failure });

const onLoan: Failure = {
  kind: "problem",
  status: 409,
  title: "Copy on loan",
  detail: "This copy is on loan. Check it in first.",
  code: "titles.copy_on_loan",
};

const serverFailures: [Failure, string][] = [
  [{ kind: "internal", status: 500, traceId: "t-1" }, "Internal error"],
  [{ kind: "internal", status: 503 }, "Internal error"],
  [noAnswer, "No answer from Minioasis"],
];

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

test("a copy neither checked out nor lost has Mark lost; a lost copy not checked out has Found; a copy on loan has neither (steps 2 and 3)", () => {
  expect(lostButtonOf(["available"])).toBe("mark-lost");
  expect(lostButtonOf(["damaged", "on_hold"])).toBe("mark-lost");
  expect(lostButtonOf([])).toBe("mark-lost");
  expect(lostButtonOf(["lost"])).toBe("found");
  expect(lostButtonOf(["lost", "damaged"])).toBe("found");
  expect(lostButtonOf(["checked_out"])).toBeUndefined();
  // A late copy that counts as lost (step 5).
  expect(lostButtonOf(["checked_out", "lost"])).toBeUndefined();
});

test("a late copy that counts as lost shows Checked out, Lost (step 5)", () => {
  expect(copyStatusText(["checked_out", "lost"])).toBe("Checked out, Lost");
  expect(copyStatusText(["lost"])).toBe("Lost");
});

test("Mark lost asks with the copy's barcode (step 2)", () => {
  expect(markLostQuestion("B000123")).toBe("Mark copy B000123 as lost?");
});

test("Mark lost sends POST .../lost, and Found sends DELETE .../lost (steps 2 and 3)", async () => {
  client.POST.mockResolvedValue(noContent());
  client.DELETE.mockResolvedValue(noContent());

  expect(await markCopyLost("42", "17")).toEqual({ ok: true, data: undefined });
  expect(client.POST).toHaveBeenCalledWith(
    "/api/v1/titles/{id}/copies/{copyId}/lost",
    { params: { path: { id: "42", copyId: "17" } } },
  );
  expect(await markCopyFound("42", "17")).toEqual({
    ok: true,
    data: undefined,
  });
  expect(client.DELETE).toHaveBeenCalledWith(
    "/api/v1/titles/{id}/copies/{copyId}/lost",
    { params: { path: { id: "42", copyId: "17" } } },
  );
});

test("a refusal of a copy on loan is a failure with the backend's text", async () => {
  const body = {
    title: "Copy on loan",
    detail: "This copy is on loan. Check it in first.",
    code: "titles.copy_on_loan",
  };
  client.POST.mockResolvedValue({
    error: body,
    response: new Response(JSON.stringify(body), {
      status: 409,
      headers: { "Content-Type": "application/problem+json" },
    }),
  });

  expect(await markCopyLost("42", "17")).toEqual({
    ok: false,
    failure: { kind: "problem", status: 409, ...body },
  });
});

test("a change whose answer is lost has no answer", async () => {
  client.DELETE.mockRejectedValue(new TypeError("Failed to fetch"));

  expect(await markCopyFound("42", "17")).toEqual({
    ok: false,
    failure: noAnswer,
  });
});

test("a success shows nothing under the list, a refusal its text, and a server failure or no usable answer the line that the change may not have been saved (step 4)", () => {
  const draw = (view: LostChangeView) =>
    renderToStaticMarkup(createElement(LostChangePanel, { view }));

  expect(lostChangeView({ ok: true, data: undefined })).toEqual({
    kind: "none",
  });
  expect(draw({ kind: "none" })).toBe("");

  const refused = lostChangeView(failed(onLoan));
  expect(refused).toEqual({ kind: "refused", failure: onLoan });
  const refusedHtml = draw(refused);
  expect(refusedHtml).toContain("This copy is on loan. Check it in first.");
  expect(refusedHtml).not.toContain("may not have been saved");

  for (const [failure, shown] of serverFailures) {
    const view = lostChangeView(failed(failure));
    expect(view).toEqual({ kind: "unknown", failure });
    const html = draw(view);
    expect(html).toContain(shown);
    // The renderer writes the apostrophe as &#x27;.
    expect(html).toContain(
      "The change may not have been saved. The table now shows the copy&#x27;s current status.",
    );
  }
});

test("a price shows with two decimals, or a dash when the copy has none; its edit field starts with the same text (step 1)", () => {
  expect(priceCell(45.9)).toBe("45.90");
  expect(priceCell(999999.99)).toBe("999999.99");
  expect(priceCell(null)).toBe("—");
  expect(priceFieldValue(45.9)).toBe("45.90");
  expect(priceFieldValue(null)).toBe("");
});

test("the copies table has Price after Source, and each row its lost button (steps 1 to 3)", () => {
  const html = renderToStaticMarkup(
    createElement(TitleCopies, {
      titleId: "42",
      copies: [
        { ...copy("17", "B1", ["available"]), price: 45.9 },
        copy("18", "B2", ["lost"]),
        copy("19", "B3", ["checked_out", "lost"]),
      ],
      busy: false,
      reloadFailure: undefined,
      onCopiesChanged: () => undefined,
    }),
  );

  const headers = [...html.matchAll(/<th\b[^>]*>(.*?)<\/th>/g)].map(
    (match) => match[1] ?? "",
  );
  const source = headers.findIndex((header) => header.includes("Source"));
  expect(headers[source + 1]).toContain("Price");
  expect(html).toContain("45.90");
  // The form "Add a copy" has its Price field.
  expect(html).toMatch(/<label\b[^>]*>Price<\/label>/);

  const rows = html.split(/<tr\b/).slice(-3);
  expect(rows[0]).toContain(">Mark lost</button>");
  expect(rows[0]).not.toContain(">Found</button>");
  expect(rows[1]).toContain(">Found</button>");
  expect(rows[1]).not.toContain(">Mark lost</button>");
  expect(rows[2]).toContain("Checked out, Lost");
  expect(rows[2]).not.toContain(">Mark lost</button>");
  expect(rows[2]).not.toContain(">Found</button>");
});
