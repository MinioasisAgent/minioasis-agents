import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { expect, test } from "vitest";
import { noAnswer, type Failure } from "@/api/failure";
import { CheckOutMessage } from "./PatronLoans";
import { mayHaveBeenCheckedOutSentence, type CheckOutView } from "./loans";

/** Brief 045, part 2: what the message below "Check out" draws. */

const reserved: Failure = {
  kind: "problem",
  status: 409,
  title: "Reserved",
  detail: "This book is reserved for another patron.",
  code: "loans.reserved",
};

function draw(view: CheckOutView, anywayRunning = false) {
  return renderToStaticMarkup(
    createElement(CheckOutMessage, {
      view,
      anywayRunning,
      onCheckOutAnyway: () => undefined,
    }),
  );
}

test("a reserved refusal shows Check out anyway below its detail (step 1)", () => {
  const html = draw({
    kind: "refused",
    failure: reserved,
    anywayBarcode: "MO-0001",
  });

  const detail = html.indexOf("This book is reserved for another patron.");
  const button = html.indexOf(">Check out anyway</button>");
  expect(html).toContain("Reserved");
  expect(detail).toBeGreaterThan(-1);
  expect(button).toBeGreaterThan(detail);
});

test("while its request runs, the button reads Checking out… (step 3)", () => {
  const html = draw(
    { kind: "refused", failure: reserved, anywayBarcode: "MO-0001" },
    true,
  );

  expect(html).toContain(">Checking out…</button>");
  expect(html).not.toContain("Check out anyway");
});

test("a refusal without the offer, such as a second loans.reserved, shows its title and detail and no button (step 4)", () => {
  const html = draw({ kind: "refused", failure: reserved });

  expect(html).toContain("Reserved");
  expect(html).toContain("This book is reserved for another patron.");
  expect(html).not.toContain("Check out anyway");
  expect(html).not.toMatch(/<button(?![^>]*aria-label="Close message")/);
});

test("a failure shows the failure and the sentence of brief 007, step 7 (step 5)", () => {
  const html = draw({ kind: "failed", failure: noAnswer });

  expect(html).toContain("No answer from Minioasis");
  expect(html).toContain(mayHaveBeenCheckedOutSentence);
  expect(html).not.toContain("Check out anyway");
});

test("a loan shows the line of brief 007, step 5", () => {
  const html = draw({
    kind: "checked-out",
    line: "Checked out: The Little Prince (MO-0001), due 2026-12-23.",
  });

  expect(html).toContain(
    "Checked out: The Little Prince (MO-0001), due 2026-12-23.",
  );
});
