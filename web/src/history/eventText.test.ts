import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { expect, test } from "vitest";
import {
  AddTitleIcon,
  CheckInIcon,
  CheckOutIcon,
  CopyAddedIcon,
  CopyRemovedIcon,
  FoundIcon,
  LostIcon,
  PutBackIcon,
  RenewIcon,
  TitleRemovedIcon,
  WithdrawnIcon,
} from "@/components/ColourIcons";
import { iconHtml } from "@/test/iconHtml";
import { EventText } from "./EventText";
import { eventWords } from "./history";

/** Brief 015, part 2, steps 7 and 8: the icons of the column "Event". */

test.each([
  ["checkedOut", "Checked out", CheckOutIcon],
  ["returned", "Checked in", CheckInIcon],
  ["renewed", "Renewed", RenewIcon],
  ["titleAdded", "Title added", AddTitleIcon],
  ["copyAdded", "Copy added", CopyAddedIcon],
  ["copyRemoved", "Copy removed", CopyRemovedIcon],
  ["titleRemoved", "Title removed", TitleRemovedIcon],
  ["markedLost", "Marked lost", LostIcon],
  ["markedFound", "Marked found", FoundIcon],
  ["withdrawn", "Withdrawn", WithdrawnIcon],
  ["putBack", "Put back", PutBackIcon],
] as const)("the event %s shows %s after its own icon", (kind, text, icon) => {
  const html = renderToStaticMarkup(
    createElement(EventText, { kind, text: eventWords[kind] }),
  );

  expect(html).toContain(`${iconHtml(icon)}<span class="truncate">${text}<`);
});
