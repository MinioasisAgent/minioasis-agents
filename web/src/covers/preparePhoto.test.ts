import { expect, test, vi } from "vitest";
import {
  noWebpMessage,
  preparePhoto,
  scaledSize,
  tooDetailedMessage,
  unreadablePhotoMessage,
  type Picture,
  type PhotoTools,
} from "./preparePhoto";

/** Brief 012, part 2, step 3. */

const webp = (bytes: number) =>
  new Blob([new Uint8Array(bytes)], { type: "image/webp" });

/**
 * Tools whose encoder returns an image of `sizeAt(longerSide, quality)`
 * bytes, and record each drawing and encoding.
 */
function fakeTools(
  picture: Picture,
  sizeAt: (longerSide: number, quality: number) => number,
  type = "image/webp",
) {
  const drawn: [number, number][] = [];
  const encoded: [number, number][] = [];
  const release = vi.fn();
  const tools: PhotoTools<Picture> = {
    decode: () => Promise.resolve(picture),
    draw: (_, width, height) => {
      drawn.push([width, height]);
      const longerSide = Math.max(width, height);
      return (quality) => {
        encoded.push([longerSide, quality]);
        return Promise.resolve(
          new Blob([new Uint8Array(sizeAt(longerSide, quality))], { type }),
        );
      };
    },
    release,
  };
  return { tools, drawn, encoded, release };
}

test("a photo is scaled to a longer side of at most 800 and 240 pixels, keeping its aspect ratio, and never enlarged", () => {
  expect(scaledSize(4000, 3000, 800)).toEqual({ width: 800, height: 600 });
  expect(scaledSize(3000, 4000, 240)).toEqual({ width: 180, height: 240 });
  expect(scaledSize(500, 300, 800)).toEqual({ width: 500, height: 300 });
  expect(scaledSize(10000, 10, 240)).toEqual({ width: 240, height: 1 });
});

test("creates the standard image at quality 85 and the thumbnail at quality 75, and frees the picture", async () => {
  const { tools, drawn, encoded, release } = fakeTools(
    { width: 3000, height: 4000 },
    () => 1000,
  );

  const preparation = await preparePhoto(webp(10), tools);

  expect(preparation.ok).toBe(true);
  expect(drawn).toEqual([
    [600, 800],
    [180, 240],
  ]);
  expect(encoded).toEqual([
    [800, 0.85],
    [240, 0.75],
  ]);
  expect(release).toHaveBeenCalledTimes(1);
});

test("an image over its maximum is encoded again with the quality lowered in steps of 5 until it fits", async () => {
  // The standard image fits from quality 70, the thumbnail at 75.
  const { tools, encoded } = fakeTools(
    { width: 800, height: 800 },
    (side, q) => (side === 800 ? (q > 0.7 ? 204_801 : 204_800) : 20_480),
  );

  const preparation = await preparePhoto(webp(10), tools);

  expect(preparation.ok).toBe(true);
  expect(encoded.map(([side, q]) => [side, Math.round(q * 100)])).toEqual([
    [800, 85],
    [800, 80],
    [800, 75],
    [800, 70],
    [240, 75],
  ]);
  if (preparation.ok) {
    expect(preparation.photo.standard.size).toBe(204_800);
    expect(preparation.photo.thumbnail.size).toBe(20_480);
  }
});

test("an image that does not fit at quality 50 makes the photo too detailed, and nothing is returned to send", async () => {
  const { tools, encoded, release } = fakeTools(
    { width: 800, height: 600 },
    (side) => (side === 240 ? 20_481 : 1000),
  );

  expect(await preparePhoto(webp(10), tools)).toEqual({
    ok: false,
    message: tooDetailedMessage,
  });
  expect(
    encoded
      .filter(([side]) => side === 240)
      .map(([, q]) => Math.round(q * 100)),
  ).toEqual([75, 70, 65, 60, 55, 50]);
  expect(release).toHaveBeenCalledTimes(1);
});

test("a file that the browser cannot read is not a photo that Minioasis can read", async () => {
  const { tools } = fakeTools({ width: 1, height: 1 }, () => 1);

  expect(
    await preparePhoto(new Blob(["text"]), {
      ...tools,
      decode: () =>
        Promise.reject(new DOMException("Bad image", "InvalidStateError")),
    }),
  ).toEqual({ ok: false, message: unreadablePhotoMessage });
});

test("a browser that cannot create WebP, as Safari creates PNG instead, cannot prepare photos", async () => {
  const { tools, release } = fakeTools(
    { width: 800, height: 600 },
    () => 1000,
    "image/png",
  );

  expect(await preparePhoto(webp(10), tools)).toEqual({
    ok: false,
    message: noWebpMessage,
  });
  expect(release).toHaveBeenCalledTimes(1);
});
