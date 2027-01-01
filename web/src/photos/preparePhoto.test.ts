import { expect, test, vi } from "vitest";
import {
  coverPhoto,
  cutArea,
  noWebpMessage,
  portraitPhoto,
  preparePhoto,
  scaledSize,
  tooDetailedMessage,
  unreadablePhotoMessage,
  type Area,
  type Picture,
  type PhotoTools,
} from "./preparePhoto";

/** Brief 012, part 2, step 3, and brief 018, part 2, step 2. */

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
  const areas: Area[] = [];
  const encoded: [number, number][] = [];
  const release = vi.fn();
  const tools: PhotoTools<Picture> = {
    decode: () => Promise.resolve(picture),
    draw: (_, area, width, height) => {
      areas.push(area);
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
  return { tools, drawn, areas, encoded, release };
}

test("a cover is scaled to a longer side of at most 800 and 240 pixels, keeping its aspect ratio, and never enlarged", () => {
  const { standard, thumbnail } = coverPhoto;
  expect(scaledSize(4000, 3000, standard)).toEqual({ width: 800, height: 600 });
  expect(scaledSize(3000, 4000, thumbnail)).toEqual({
    width: 180,
    height: 240,
  });
  expect(scaledSize(500, 300, standard)).toEqual({ width: 500, height: 300 });
  expect(scaledSize(10000, 10, thumbnail)).toEqual({ width: 240, height: 1 });
});

/** Every quality in percent that is tried when no image fits: lossless (100), then 99, 95, 90, ..., 50. */
const allQualities = [100, 99, 95, 90, 85, 80, 75, 70, 65, 60, 55, 50];

test("creates each image lossless first and keeps it when it fits, and frees the picture", async () => {
  const { tools, drawn, encoded, release } = fakeTools(
    { width: 3000, height: 4000 },
    () => 1000,
  );

  const preparation = await preparePhoto(webp(10), coverPhoto, tools);

  expect(preparation.ok).toBe(true);
  expect(drawn).toEqual([
    [600, 800],
    [180, 240],
  ]);
  expect(encoded).toEqual([
    [800, 1],
    [240, 1],
  ]);
  expect(release).toHaveBeenCalledTimes(1);
});

test("an image over its maximum is encoded again with loss, from quality 99 down, and the first image that fits is kept", async () => {
  // The standard image fits from quality 85. The thumbnail fits at 99.
  const { tools, encoded } = fakeTools(
    { width: 800, height: 800 },
    (side, q) =>
      side === 800 ? (q > 0.85 ? 204_801 : 204_800) : q === 1 ? 20_481 : 20_480,
  );

  const preparation = await preparePhoto(webp(10), coverPhoto, tools);

  expect(preparation.ok).toBe(true);
  expect(encoded.map(([side, q]) => [side, Math.round(q * 100)])).toEqual([
    [800, 100],
    [800, 99],
    [800, 95],
    [800, 90],
    [800, 85],
    [240, 100],
    [240, 99],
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

  expect(await preparePhoto(webp(10), coverPhoto, tools)).toEqual({
    ok: false,
    message: tooDetailedMessage,
  });
  expect(encoded.map(([side, q]) => [side, Math.round(q * 100)])).toEqual([
    [800, 100],
    ...allQualities.map((q) => [240, q]),
  ]);
  expect(release).toHaveBeenCalledTimes(1);
});

test("a file that the browser cannot read is not a photo that Minioasis can read", async () => {
  const { tools } = fakeTools({ width: 1, height: 1 }, () => 1);

  expect(
    await preparePhoto(new Blob(["text"]), coverPhoto, {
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

  expect(await preparePhoto(webp(10), coverPhoto, tools)).toEqual({
    ok: false,
    message: noWebpMessage,
  });
  expect(release).toHaveBeenCalledTimes(1);
});

test("a cover is drawn whole, without cutting", async () => {
  const { tools, areas } = fakeTools({ width: 4000, height: 1000 }, () => 1);

  await preparePhoto(webp(10), coverPhoto, tools);

  expect(areas).toEqual([
    { x: 0, y: 0, width: 4000, height: 1000 },
    { x: 0, y: 0, width: 4000, height: 1000 },
  ]);
});

test("a portrait is cut to 3:4 around the centre of a wide or a tall photo", () => {
  const shape = portraitPhoto.shape;
  expect(cutArea(4000, 3000, shape)).toEqual({
    x: 875,
    y: 0,
    width: 2250,
    height: 3000,
  });
  expect(cutArea(3000, 6000, shape)).toEqual({
    x: 0,
    y: 1000,
    width: 3000,
    height: 4000,
  });
  expect(cutArea(300, 400, shape)).toEqual({
    x: 0,
    y: 0,
    width: 300,
    height: 400,
  });
});

test("a portrait's standard image is 480 × 640, and its thumbnail 120 × 160, each created lossless first", async () => {
  const { tools, drawn, areas, encoded } = fakeTools(
    { width: 4032, height: 3024 },
    () => 1000,
  );

  const preparation = await preparePhoto(webp(10), portraitPhoto, tools);

  expect(preparation.ok).toBe(true);
  const centre = { x: 882, y: 0, width: 2268, height: 3024 };
  expect(areas).toEqual([centre, centre]);
  expect(drawn).toEqual([
    [480, 640],
    [120, 160],
  ]);
  expect(encoded.map(([, q]) => q)).toEqual([1, 1]);
});

test("a portrait smaller than 480 × 640 is cut at its own size and never enlarged", async () => {
  const { tools, drawn, areas } = fakeTools(
    { width: 400, height: 400 },
    () => 1000,
  );

  await preparePhoto(webp(10), portraitPhoto, tools);

  expect(areas[0]).toEqual({ x: 50, y: 0, width: 300, height: 400 });
  expect(drawn).toEqual([
    [300, 400],
    [120, 160],
  ]);
});

test("a portrait's images may hold at most 200 KB and 20 KB, and each runs its own qualities down to 50 to fit", async () => {
  // The standard image fits from quality 90, and the thumbnail only at 50.
  const { tools, encoded } = fakeTools(
    { width: 600, height: 800 },
    (side, q) =>
      side === 640 ? (q > 0.9 ? 204_801 : 204_800) : q > 0.5 ? 20_481 : 20_480,
  );

  const preparation = await preparePhoto(webp(10), portraitPhoto, tools);

  expect(preparation.ok).toBe(true);
  expect(encoded.map(([side, q]) => [side, Math.round(q * 100)])).toEqual([
    [640, 100],
    [640, 99],
    [640, 95],
    [640, 90],
    ...allQualities.map((q) => [160, q]),
  ]);
  if (preparation.ok) {
    expect(preparation.photo.standard.size).toBe(204_800);
    expect(preparation.photo.thumbnail.size).toBe(20_480);
  }
});
