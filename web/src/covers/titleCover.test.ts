import { expect, test } from "vitest";
import { noAnswer } from "@/api/failure";
import type { PreparedPhoto } from "./coverApi";
import {
  coverButtons,
  coverIsBusy,
  loadingCover,
  nextTitleCover,
  type TitleCoverState,
} from "./titleCover";

/** The cover of the title's page, brief 012, part 2, steps 1 to 6. */

const photo: PreparedPhoto = {
  standard: new Blob(["standard"], { type: "image/webp" }),
  thumbnail: new Blob(["thumbnail"], { type: "image/webp" }),
};
const withoutCover = nextTitleCover(loadingCover, {
  kind: "loaded",
  image: { kind: "none" },
});

test("the buttons follow the cover: add without one, replace and remove with one or when unknown", () => {
  expect(coverButtons({ kind: "loading" })).toBe("none");
  expect(coverButtons({ kind: "none" })).toBe("add");
  expect(coverButtons({ kind: "photo", image: photo.standard })).toBe(
    "replace-remove",
  );
  expect(coverButtons({ kind: "unavailable" })).toBe("replace-remove");
});

test("while a photo is saved, presses are ignored, and on success the new cover appears at once (step 4)", () => {
  const saving = nextTitleCover(withoutCover, { kind: "save-started" });
  expect(coverIsBusy(saving)).toBe(true);

  const saved = nextTitleCover(saving, {
    kind: "save-ended",
    photo,
    outcome: { ok: true, data: undefined },
  });
  expect(saved).toEqual({
    image: { kind: "photo", image: photo.standard },
    work: { kind: "idle" },
  });
  expect(coverIsBusy(saved)).toBe(false);
});

test("a failed save keeps the same images for Try again, and the box as it was (step 5)", () => {
  const failed = nextTitleCover(
    nextTitleCover(withoutCover, { kind: "save-started" }),
    { kind: "save-ended", photo, outcome: { ok: false, failure: noAnswer } },
  );

  expect(failed).toEqual({
    image: { kind: "none" },
    work: { kind: "save-failed", photo, failure: noAnswer },
  });
  expect(coverIsBusy(failed)).toBe(false);
});

test("after removal the box shows no cover photo; a failed removal can be tried again (step 6)", () => {
  const withCover: TitleCoverState = {
    image: { kind: "photo", image: photo.standard },
    work: { kind: "idle" },
  };
  const removing = nextTitleCover(withCover, { kind: "remove-started" });
  expect(coverIsBusy(removing)).toBe(true);

  expect(
    nextTitleCover(removing, {
      kind: "remove-ended",
      outcome: { ok: true, data: undefined },
    }),
  ).toEqual({ image: { kind: "none" }, work: { kind: "idle" } });
  expect(
    nextTitleCover(removing, {
      kind: "remove-ended",
      outcome: { ok: false, failure: noAnswer },
    }),
  ).toEqual({
    image: withCover.image,
    work: { kind: "remove-failed", failure: noAnswer },
  });
});
