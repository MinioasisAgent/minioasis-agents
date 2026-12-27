import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { expect, test } from "vitest";
import { TitleCover } from "./TitleCover";

test("the cover box on the title's page is 180 × 240 pixels, the portrait's size (brief 039, part 2, step 8)", () => {
  // The server renderer runs no effect, so no load starts: this is the first render.
  const html = renderToStaticMarkup(
    createElement(TitleCover, { titleId: "1", title: undefined }),
  );

  const box = html.match(/<div aria-busy="true" class="([^"]*)"/)?.[1] ?? "";
  // h-60 and w-45 are 240 and 180 pixels, as the portrait's box.
  expect(box.split(" ")).toEqual(expect.arrayContaining(["h-60", "w-45"]));
  expect(box).not.toMatch(/\bh-80\b|\bw-60\b/);
});
