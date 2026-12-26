import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter } from "react-router";
import { expect, test } from "vitest";
import { toFetchRows } from "@/reservations/reservations";
import { ToFetchTable } from "./ReadyForPickupPage";

/** The class of each opening tag named `tag`. */
const classes = (html: string, tag: string) =>
  [...html.matchAll(new RegExp(`<${tag}\\b[^>]*class="([^"]*)"`, "g"))].map(
    (match) => (match[1] ?? "").split(" "),
  );

test("each copy on the shelf has its own line with its whole Set aside button, so that a column of at most 400 pixels shows every copy (step 11)", () => {
  const barcodes = ["39000000001", "39000000002", "39000000003", "39000000004"];
  const html = renderToStaticMarkup(
    createElement(
      MemoryRouter,
      null,
      createElement(ToFetchTable, {
        rows: toFetchRows([
          {
            titleId: "233",
            title: "The Little Prince",
            barcodes,
            patron: { id: "42", cardNumber: "43", name: "Mei Ling Tan" },
            reservedOn: "2026-12-26",
          },
        ]),
        busy: false,
        pending: undefined,
        onSetAside: () => undefined,
      }),
    ),
  );

  // The copies are stacked, one below the other, not side by side.
  expect(classes(html, "ul")).toEqual([
    expect.arrayContaining(["flex", "flex-col"]),
  ]);
  const lines = html.split("<li").slice(1);
  expect(lines).toHaveLength(barcodes.length);
  lines.forEach((line, index) => {
    expect(line).toContain(`>${barcodes[index] ?? ""}</a>`);
    expect(line).toContain(">Set aside</button>");
  });
  // A narrower column cuts the barcode, never the button.
  expect(classes(html, "button")).toHaveLength(barcodes.length);
  for (const buttonClasses of classes(html, "button")) {
    expect(buttonClasses).toContain("shrink-0");
  }
  expect(html.match(/<span class="min-w-0 truncate">/g)).toHaveLength(
    barcodes.length,
  );
});
