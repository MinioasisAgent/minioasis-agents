import { createElement, type ReactElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter } from "react-router";
import { expect, test, vi } from "vitest";
import { Dialog } from "@/components/ui/dialog";
import { CoverThumbnail } from "@/covers/CoverThumbnail";
import { loadStandardCover } from "@/covers/coverApi";
import { RecentPatronItem } from "@/pages/HomePage";
import { PortraitThumbnail } from "@/portraits/PortraitThumbnail";
import { loadPortrait } from "@/portraits/portraitApi";
import {
  EnlargedImage,
  EnlargedPhotoWindow,
  type EnlargedSource,
} from "./EnlargeablePhoto";
import { ThumbnailBox, type ThumbnailView } from "./StoredThumbnail";
import type { StoredImage } from "./storedPhoto";

/**
 * Enlarging a cover or a portrait (brief 012, part 2, step 8; brief 018,
 * part 2, step 10; and brief 043, part 2, step 6). The server renderer runs
 * no effect, so these are first renders, and no load starts.
 */

const neverLoads = () =>
  vi.fn<(id: string, signal: AbortSignal) => Promise<StoredImage>>(
    () => new Promise<StoredImage>(() => undefined),
  );

function thumbnailBox(view: ThumbnailView, load = neverLoads()) {
  return renderToStaticMarkup(
    createElement(ThumbnailBox, {
      view,
      enlargeFrom: { kind: "stored", id: "7", load },
      onBroken: () => undefined,
      heading: "The Hobbit",
      alt: "Cover photo",
      noPhotoText: "No cover photo",
      unavailableText: "Unavailable",
      enlargedUnavailableText: "Cover photo unavailable",
      imageClassName: "size-full object-contain",
    }),
  );
}

/** The dialog's root alone draws its parts in place, without the portal that the page uses. */
function openWindow(heading: string, source: EnlargedSource) {
  return renderToStaticMarkup(
    createElement(
      Dialog,
      { open: true },
      createElement(EnlargedPhotoWindow, {
        heading,
        source,
        alt: "Cover photo",
        unavailableText: "Cover photo unavailable",
      }),
    ),
  );
}

test("a thumbnail with a photo is a button, and the closed dialog loads nothing before a click", () => {
  const load = neverLoads();
  const html = thumbnailBox({ kind: "photo", url: "blob:thumb" }, load);

  expect(html).toMatch(
    /<button type="button" aria-haspopup="dialog"[^>]*><img src="blob:thumb" alt="Cover photo"/,
  );
  // The dialog's content, which holds the load, is not drawn while it is closed.
  expect(html).not.toContain("The Hobbit");
  expect(html).not.toContain("Loading…");
  expect(load).not.toHaveBeenCalled();
});

test("a tile that shows No cover photo, Unavailable, or nothing while it loads cannot be clicked", () => {
  for (const view of [
    { kind: "none" },
    { kind: "unavailable" },
    { kind: "loading" },
  ] as const) {
    expect(thumbnailBox(view)).not.toContain("<button");
  }
  expect(thumbnailBox({ kind: "none" })).toContain("No cover photo");
  expect(thumbnailBox({ kind: "unavailable" })).toContain("Unavailable");
});

test("the open dialog has the record's name as its heading, says Loading… while the standard image loads, and has a × button", () => {
  const html = openWindow("The Hobbit", {
    kind: "stored",
    id: "7",
    load: neverLoads(),
  });

  expect(html).toMatch(/<h2[^>]*>The Hobbit<\/h2>/);
  expect(html).toMatch(/<p role="status"[^>]*>Loading…<\/p>/);
  expect(html).not.toContain("<img");
  expect(html).toMatch(/<button[^>]*aria-label="Close"/);
});

test("a standard image that cannot be loaded shows Cover photo unavailable or Portrait unavailable, and no image", () => {
  for (const text of ["Cover photo unavailable", "Portrait unavailable"]) {
    const html = renderToStaticMarkup(
      createElement(EnlargedImage, {
        view: { kind: "unavailable" },
        alt: "Photo",
        unavailableText: text,
        onBroken: () => undefined,
      }),
    );
    expect(html).toContain(`>${text}</p>`);
    expect(html).not.toContain("<img");
  }
});

test("the standard image keeps its own size, and is only shrunk to fit the window", () => {
  const html = renderToStaticMarkup(
    createElement(EnlargedImage, {
      view: { kind: "photo", url: "blob:standard" },
      alt: "Portrait",
      unavailableText: "Portrait unavailable",
      onBroken: () => undefined,
    }),
  );

  const classes =
    /<img src="blob:standard" alt="Portrait" class="([^"]*)"/
      .exec(html)?.[1]
      ?.split(" ") ?? [];
  // No width or height of its own: the image's own size, limited by the window.
  expect(classes).toEqual(
    expect.arrayContaining([
      "w-auto",
      "h-auto",
      "max-w-full",
      "max-h-[calc(100dvh-10rem)]",
    ]),
  );
  expect(classes.filter((c) => /^(w|h|size|min-w|min-h)-/.test(c))).toEqual([
    "h-auto",
    "w-auto",
  ]);
});

test("a list's cover enlarges the title's standard cover under the title's name", () => {
  const element = CoverThumbnail({
    titleId: "7",
    title: "The Hobbit",
  }) as ReactElement<Record<string, unknown>>;

  expect(element.props).toMatchObject({
    loadStandard: loadStandardCover,
    heading: "The Hobbit",
    enlargedUnavailableText: "Cover photo unavailable",
  });
});

test("a list's portrait enlarges the patron's standard portrait under the patron's name", () => {
  const element = PortraitThumbnail({
    patronId: "42",
    name: "Ana Lim",
  }) as ReactElement<Record<string, unknown>>;

  expect(element.props).toMatchObject({
    loadStandard: loadPortrait,
    heading: "Ana Lim",
    enlargedUnavailableText: "Portrait unavailable",
  });
});

function recentPatron(view: Parameters<typeof RecentPatronItem>[0]["view"]) {
  return renderToStaticMarkup(
    createElement(
      MemoryRouter,
      null,
      createElement(RecentPatronItem, {
        id: "42",
        view,
        onTryAgain: () => undefined,
      }),
    ),
  );
}

test("brief 043, step 6: on the home page the name and the card number open the patron's page, and the portrait is outside that link", () => {
  const html = recentPatron({
    kind: "patron",
    name: "Ana Lim",
    card: "0042",
  });

  const link = /<a [^>]*href="\/patrons\/42"[^>]*>(.*?)<\/a>/.exec(html);
  expect(link?.[1]).toContain("Ana Lim");
  expect(link?.[1]).toContain("0042");
  // The portrait's box, 90 × 120 pixels, stands before the link and outside it.
  expect(link?.[1]).not.toContain("width:90px");
  expect(html.indexOf("width:90px")).toBeGreaterThan(-1);
  expect(html.indexOf("width:90px")).toBeLessThan(html.indexOf("<a "));
});

test("a recent patron who is not available still opens the patron's page from the grey tile", () => {
  const html = recentPatron({ kind: "unavailable" });

  expect(html).toMatch(/<a [^>]*href="\/patrons\/42"[^>]*>.*Not available/);
});
