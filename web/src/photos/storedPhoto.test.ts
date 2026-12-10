import { expect, test } from "vitest";
import { noAnswer } from "@/api/failure";
import type { PreparedPhoto } from "./preparePhoto";
import {
  loadingPhoto,
  nextStoredPhoto,
  photoButtons,
  photoIsBusy,
  type StoredPhotoState,
} from "./storedPhoto";

/**
 * A stored photo on a page: the cover of the title's page (brief 012, part 2,
 * steps 1 to 6) and the portrait of the patron's page (brief 018, part 2,
 * steps 6 and 7).
 */

const photo: PreparedPhoto = {
  standard: new Blob(["standard"], { type: "image/webp" }),
  thumbnail: new Blob(["thumbnail"], { type: "image/webp" }),
};
const withoutPhoto = nextStoredPhoto(loadingPhoto, {
  kind: "loaded",
  image: { kind: "none" },
});

test("the buttons follow the photo: add without one, replace and remove with one or when unknown", () => {
  expect(photoButtons({ kind: "loading" })).toBe("none");
  expect(photoButtons({ kind: "none" })).toBe("add");
  expect(photoButtons({ kind: "photo", image: photo.standard })).toBe(
    "replace-remove",
  );
  expect(photoButtons({ kind: "unavailable" })).toBe("replace-remove");
});

test("while a photo is saved, presses are ignored, and on success the new photo appears at once (brief 012, step 4)", () => {
  const saving = nextStoredPhoto(withoutPhoto, { kind: "save-started" });
  expect(photoIsBusy(saving)).toBe(true);

  const saved = nextStoredPhoto(saving, {
    kind: "save-ended",
    photo,
    outcome: { ok: true, data: undefined },
  });
  expect(saved).toEqual({
    image: { kind: "photo", image: photo.standard },
    work: { kind: "idle" },
  });
  expect(photoIsBusy(saved)).toBe(false);
});

test("a failed save keeps the same images for Try again, and the box as it was (brief 012, step 5)", () => {
  const failed = nextStoredPhoto(
    nextStoredPhoto(withoutPhoto, { kind: "save-started" }),
    { kind: "save-ended", photo, outcome: { ok: false, failure: noAnswer } },
  );

  expect(failed).toEqual({
    image: { kind: "none" },
    work: { kind: "save-failed", photo, failure: noAnswer },
  });
  expect(photoIsBusy(failed)).toBe(false);
});

test("after removal the box shows no photo, and a failed removal can be tried again (brief 012, step 6)", () => {
  const withPhoto: StoredPhotoState = {
    image: { kind: "photo", image: photo.standard },
    work: { kind: "idle" },
  };
  const removing = nextStoredPhoto(withPhoto, { kind: "remove-started" });
  expect(photoIsBusy(removing)).toBe(true);

  expect(
    nextStoredPhoto(removing, {
      kind: "remove-ended",
      outcome: { ok: true, data: undefined },
    }),
  ).toEqual({ image: { kind: "none" }, work: { kind: "idle" } });
  expect(
    nextStoredPhoto(removing, {
      kind: "remove-ended",
      outcome: { ok: false, failure: noAnswer },
    }),
  ).toEqual({
    image: withPhoto.image,
    work: { kind: "remove-failed", failure: noAnswer },
  });
});
