import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { expect, test } from "vitest";
import { CheckInIcon, CheckOutIcon, RenewIcon } from "@/components/ColourIcons";
import { EventText } from "./EventText";

/** Brief 015, part 2, step 7: the icons of the column "Event". */

const html = (kind: Parameters<typeof EventText>[0]["kind"], text: string) =>
  renderToStaticMarkup(createElement(EventText, { kind, text }));

test.each([
  ["checkedOut", "Checked out", CheckOutIcon],
  ["returned", "Checked in", CheckInIcon],
  ["renewed", "Renewed", RenewIcon],
] as const)("the event %s shows its own icon and %s", (kind, text, icon) => {
  const drawing = renderToStaticMarkup(
    createElement(icon, { className: "size-5" }),
  );

  expect(html(kind, text)).toContain(drawing);
  expect(html(kind, text)).toContain(`>${text}</span>`);
});

test("an event that is not at the desk shows its words without an icon", () => {
  expect(html("titleAdded", "Title added")).not.toContain("<svg");
  expect(html("titleAdded", "Title added")).toContain(">Title added</span>");
});
