import type { PreparedPhoto } from "./coverApi";

/**
 * How the browser prepares a photo before it is sent (brief 012, part 2,
 * step 3). It turns the photo upright and creates two WebP images that keep
 * its aspect ratio. Drawing on a canvas keeps no metadata of the original
 * file, such as a phone's location, and the original file is never sent.
 */

export const unreadablePhotoMessage =
  "This file is not a photo that Minioasis can read. Choose a JPEG, PNG, or WebP file.";
export const noWebpMessage =
  "This browser cannot prepare photos. Use Chrome, Edge, or Firefox.";
export const tooDetailedMessage =
  "This photo is too detailed to store. Choose another photo.";

/** The file types that the file dialog offers (step 2). */
export const photoFileTypes = "image/jpeg,image/png,image/webp";

/** The size of one image: its longer side, its first quality in percent, and its maximum in bytes (rule 2). */
interface ImageSize {
  longerSide: number;
  quality: number;
  maxBytes: number;
}

export const standardSize: ImageSize = {
  longerSide: 800,
  quality: 85,
  maxBytes: 204_800,
};
export const thumbnailSize: ImageSize = {
  longerSide: 240,
  quality: 75,
  maxBytes: 20_480,
};

/** The lowest quality, in percent, and the step by which the quality is lowered. */
const lowestQuality = 50;
const qualityStep = 5;

export type Preparation =
  { ok: true; photo: PreparedPhoto } | { ok: false; message: string };

/** A decoded photo, already upright. */
export interface Picture {
  width: number;
  height: number;
}

/** What the preparation needs from the browser, replaced in tests. */
export interface PhotoTools<P extends Picture> {
  /** Reads the file and turns it upright. Throws when the browser cannot read it. */
  decode: (file: Blob) => Promise<P>;
  /** Draws the picture at the size given, and returns the encoder of that drawing. */
  draw: (
    picture: P,
    width: number,
    height: number,
  ) => (quality: number) => Promise<Blob | null>;
  /** Frees the memory of the picture. */
  release: (picture: P) => void;
}

/** The size of an image whose longer side is at most `longerSide`. A photo is never enlarged. */
export function scaledSize(
  width: number,
  height: number,
  longerSide: number,
): { width: number; height: number } {
  const scale = Math.min(1, longerSide / Math.max(width, height));
  return {
    width: Math.max(1, Math.round(width * scale)),
    height: Math.max(1, Math.round(height * scale)),
  };
}

type Encoded = { ok: true; image: Blob } | { ok: false; message: string };

/**
 * Encodes at the first quality and, while the image exceeds its maximum,
 * lowers the quality in steps of 5, down to 50. A browser that does not
 * create WebP returns another type, such as PNG, or nothing.
 */
export async function encodeWithinLimit(
  encode: (quality: number) => Promise<Blob | null>,
  size: ImageSize,
): Promise<Encoded> {
  for (
    let quality = size.quality;
    quality >= lowestQuality;
    quality -= qualityStep
  ) {
    const image = await encode(quality / 100);
    if (image === null || image.type !== "image/webp") {
      return { ok: false, message: noWebpMessage };
    }
    if (image.size <= size.maxBytes) {
      return { ok: true, image };
    }
  }
  return { ok: false, message: tooDetailedMessage };
}

export async function preparePhoto<P extends Picture>(
  file: Blob,
  tools: PhotoTools<P>,
): Promise<Preparation> {
  let picture: P;
  try {
    picture = await tools.decode(file);
  } catch {
    return { ok: false, message: unreadablePhotoMessage };
  }

  try {
    const images: Blob[] = [];
    for (const size of [standardSize, thumbnailSize]) {
      const { width, height } = scaledSize(
        picture.width,
        picture.height,
        size.longerSide,
      );
      const encoded = await encodeWithinLimit(
        tools.draw(picture, width, height),
        size,
      );
      if (!encoded.ok) {
        return { ok: false, message: encoded.message };
      }
      images.push(encoded.image);
    }
    const [standard, thumbnail] = images;
    if (standard === undefined || thumbnail === undefined) {
      return { ok: false, message: noWebpMessage };
    }
    return { ok: true, photo: { standard, thumbnail } };
  } catch {
    // A canvas that the browser cannot create or encode.
    return { ok: false, message: noWebpMessage };
  } finally {
    tools.release(picture);
  }
}

/** The browser's own tools: `createImageBitmap` turns the photo upright from its orientation tag. */
export const browserPhotoTools: PhotoTools<ImageBitmap> = {
  decode: (file) => createImageBitmap(file, { imageOrientation: "from-image" }),
  draw: (picture, width, height) => {
    const canvas = document.createElement("canvas");
    canvas.width = width;
    canvas.height = height;
    const context = canvas.getContext("2d");
    if (context === null) {
      throw new Error("The browser cannot draw on a canvas.");
    }
    context.imageSmoothingEnabled = true;
    context.imageSmoothingQuality = "high";
    context.drawImage(picture, 0, 0, width, height);
    return (quality) =>
      new Promise((resolve) => {
        canvas.toBlob(resolve, "image/webp", quality);
      });
  },
  release: (picture) => {
    picture.close();
  },
};

/** Prepares a photo that staff chose, with the browser's own tools. */
export function preparePhotoInBrowser(file: Blob): Promise<Preparation> {
  return preparePhoto(file, browserPhotoTools);
}
