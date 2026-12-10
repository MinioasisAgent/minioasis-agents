/**
 * How the browser prepares a photo before it is sent (brief 012, part 2,
 * step 3, and brief 018, part 2, step 2). It turns the photo upright, cuts it
 * to a shape if the kind of photo has one, and creates two WebP images.
 * Drawing on a canvas keeps no metadata of the original file, such as a
 * phone's location, and the original file is never sent.
 */

export const unreadablePhotoMessage =
  "This file is not a photo that Minioasis can read. Choose a JPEG, PNG, or WebP file.";
export const noWebpMessage =
  "This browser cannot prepare photos. Use Chrome, Edge, or Firefox.";
export const tooDetailedMessage =
  "This photo is too detailed to store. Choose another photo.";

/** The file types that the file dialog offers (brief 012, part 2, step 2). */
export const photoFileTypes = "image/jpeg,image/png,image/webp";

/** The two images that the browser prepared from one photo. */
export interface PreparedPhoto {
  standard: Blob;
  thumbnail: Blob;
}

/**
 * The size of one image: the box that it must fit in, its first quality in
 * percent, and its maximum in bytes.
 */
interface ImageSize {
  maxWidth: number;
  maxHeight: number;
  quality: number;
  maxBytes: number;
}

/** What a kind of photo needs: an optional shape (width to height) to cut to, and its two images. */
export interface PhotoKind {
  shape?: { width: number; height: number };
  standard: ImageSize;
  thumbnail: ImageSize;
}

/**
 * A cover keeps the photo's aspect ratio. Its standard image has a longer
 * side of at most 800 pixels, and its thumbnail one of at most 240 pixels
 * (brief 012, part 2, step 3, and rule 2).
 */
export const coverPhoto: PhotoKind = {
  standard: { maxWidth: 800, maxHeight: 800, quality: 85, maxBytes: 204_800 },
  thumbnail: { maxWidth: 240, maxHeight: 240, quality: 75, maxBytes: 20_480 },
};

/**
 * A portrait is cut to 3:4 around its centre. Its standard image is at most
 * 480 × 640 pixels, and its thumbnail at most 120 × 160 pixels (brief 018,
 * part 2, step 2, and rule 2).
 */
export const portraitPhoto: PhotoKind = {
  shape: { width: 3, height: 4 },
  standard: { maxWidth: 480, maxHeight: 640, quality: 85, maxBytes: 102_400 },
  thumbnail: { maxWidth: 120, maxHeight: 160, quality: 70, maxBytes: 10_240 },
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

/** The part of a picture that is drawn, in the picture's pixels. */
export interface Area {
  x: number;
  y: number;
  width: number;
  height: number;
}

/** What the preparation needs from the browser, replaced in tests. */
export interface PhotoTools<P extends Picture> {
  /** Reads the file and turns it upright. Throws when the browser cannot read it. */
  decode: (file: Blob) => Promise<P>;
  /** Draws the area of the picture at the size given, and returns the encoder of that drawing. */
  draw: (
    picture: P,
    area: Area,
    width: number,
    height: number,
  ) => (quality: number) => Promise<Blob | null>;
  /** Frees the memory of the picture. */
  release: (picture: P) => void;
}

/**
 * The largest area of the shape that fits in the picture, around its centre.
 * Without a shape, the area is the whole picture.
 */
export function cutArea(
  width: number,
  height: number,
  shape?: { width: number; height: number },
): Area {
  if (shape === undefined) {
    return { x: 0, y: 0, width, height };
  }
  const areaWidth = Math.max(
    1,
    Math.min(width, Math.round((height * shape.width) / shape.height)),
  );
  const areaHeight = Math.max(
    1,
    Math.min(height, Math.round((width * shape.height) / shape.width)),
  );
  return {
    x: Math.floor((width - areaWidth) / 2),
    y: Math.floor((height - areaHeight) / 2),
    width: areaWidth,
    height: areaHeight,
  };
}

/** The size of an image that fits in the box of `size`, keeping its aspect ratio. A photo is never enlarged. */
export function scaledSize(
  width: number,
  height: number,
  size: Pick<ImageSize, "maxWidth" | "maxHeight">,
): { width: number; height: number } {
  const scale = Math.min(1, size.maxWidth / width, size.maxHeight / height);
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
  kind: PhotoKind,
  tools: PhotoTools<P>,
): Promise<Preparation> {
  let picture: P;
  try {
    picture = await tools.decode(file);
  } catch {
    return { ok: false, message: unreadablePhotoMessage };
  }

  try {
    const area = cutArea(picture.width, picture.height, kind.shape);
    const images: Blob[] = [];
    for (const size of [kind.standard, kind.thumbnail]) {
      const { width, height } = scaledSize(area.width, area.height, size);
      const encoded = await encodeWithinLimit(
        tools.draw(picture, area, width, height),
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
  draw: (picture, area, width, height) => {
    const canvas = document.createElement("canvas");
    canvas.width = width;
    canvas.height = height;
    const context = canvas.getContext("2d");
    if (context === null) {
      throw new Error("The browser cannot draw on a canvas.");
    }
    context.imageSmoothingEnabled = true;
    context.imageSmoothingQuality = "high";
    context.drawImage(
      picture,
      area.x,
      area.y,
      area.width,
      area.height,
      0,
      0,
      width,
      height,
    );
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
export function preparePhotoInBrowser(
  file: Blob,
  kind: PhotoKind,
): Promise<Preparation> {
  return preparePhoto(file, kind, browserPhotoTools);
}
