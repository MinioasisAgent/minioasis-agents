import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { MemoryRouter } from "react-router";
import { expect, test } from "vitest";
import { Sidebar } from "@/app/Sidebar";
import {
  createBatch,
  type BatchCalls,
  type BatchState,
  type PhotoResult,
} from "@/covers/batchCovers";
import { BatchView } from "./BatchCoversPage";

/** What the page "Batch upload covers" shows for each state of its batch (brief 059, part 2). */

const blob = new Blob(["image"], { type: "image/webp" });

const waiting = (
  title: string | null,
  save: "idle" | "saving" | "failed" = "idle",
): PhotoResult => ({
  kind: "waiting",
  title: { id: "12", title },
  current: blob,
  prepared: { standard: blob, thumbnail: blob },
  save,
});

const serverFailure: PhotoResult = {
  kind: "failed",
  reason: "Minioasis could not handle this photo. Try again.",
};

/** The HTML below "Choose photos" for photos with these results. */
function view(run: BatchState["run"], ...results: PhotoResult[]) {
  const state: BatchState = {
    run,
    photos: results.map((result, key) => ({
      key,
      file: new File([], `${String(30001 + key)}.jpg`),
      result,
    })),
  };
  // The view only passes the batch on to its buttons, which nobody presses here.
  const batch = createBatch([], {} as BatchCalls, () => undefined);
  return renderToStaticMarkup(
    createElement(
      MemoryRouter,
      null,
      createElement(BatchView, { batch, state }),
    ),
  );
}

/** The opening tag of the button whose text is `text`, or undefined when the page does not show it. */
const button = (html: string, text: string) =>
  new RegExp(`(<button\\b[^>]*>)${text}</button>`).exec(html)?.[1];

const disabled = /\sdisabled[=\s>]/;

test("Batch upload covers is the last entry of the group Catalogue (step 1)", () => {
  const html = renderToStaticMarkup(
    createElement(MemoryRouter, null, createElement(Sidebar)),
  );
  const group =
    /<ul aria-labelledby="sidebar-catalogue".*?<\/ul>/s.exec(html)?.[0] ?? "";

  const links = [...group.matchAll(/<a\b[^>]*href="([^"]*)".*?<\/a>/gs)];
  expect(links.at(-1)?.[1]).toBe("/batch-covers");
  expect(links.at(-1)?.[0]).toContain("Batch upload covers</a>");
});

test("before the run, the page shows how many photos were chosen, and Upload (step 2)", () => {
  const one = view("not-started", { kind: "not-handled" });
  const two = view(
    "not-started",
    { kind: "not-handled" },
    { kind: "not-handled" },
  );

  expect(one).toContain(">1 photo chosen<");
  expect(two).toContain(">2 photos chosen<");
  expect(button(two, "Upload")).not.toMatch(disabled);
  expect(two).not.toContain("Photos: 2");
});

test("during the run, Upload is disabled, and the progress, Stop, and the numbers show, without Try the failed photos again (steps 4 and 7)", () => {
  const html = view("running", serverFailure, { kind: "not-handled" });

  expect(button(html, "Upload")).toMatch(disabled);
  expect(button(html, "Stop")).not.toMatch(disabled);
  expect(html).toContain(">Uploading photo 2 of 2…<");
  expect(html).toContain(">Failed: 1 (50.0%)<");
  expect(html).toContain("Failed photos");
  expect(button(html, "Try the failed photos again")).toBeUndefined();
  expect(button(html, "Upload the rest")).toBeUndefined();
});

test("after Stop, Upload the rest shows only while photos were not reached (step 4)", () => {
  const stopped = view("ended", { kind: "uploaded" }, { kind: "not-handled" });
  const complete = view("ended", { kind: "uploaded" });

  expect(button(stopped, "Upload the rest")).toBeDefined();
  expect(stopped).toContain(">Not uploaded: 1<");
  expect(button(complete, "Upload the rest")).toBeUndefined();
  expect(button(complete, "Stop")).toBeUndefined();
});

test("Try the failed photos again shows only when a photo failed with the last reason (step 7)", () => {
  const again = view("ended", serverFailure);
  const never = view("ended", {
    kind: "failed",
    reason: "No copy has this barcode.",
  });

  expect(button(again, "Try the failed photos again")).toBeDefined();
  expect(never).toContain("No copy has this barcode.");
  expect(button(never, "Try the failed photos again")).toBeUndefined();
});

test("a row that waits links the title's name, or Title and its number when Koha holds no name (step 6)", () => {
  const link = /<a\b[^>]*href="\/titles\/12"[^>]*>([^<]*)<\/a>/;

  expect(link.exec(view("ended", waiting("The Hobbit")))?.[1]).toBe(
    "The Hobbit",
  );
  expect(link.exec(view("ended", waiting(null)))?.[1]).toBe("Title 12");
});

test("a row shows Saving photo… while its new photo is stored, and the reason in red after a failure (step 6)", () => {
  const saving = view("ended", waiting("The Hobbit", "saving"));
  const failed = view("ended", waiting("The Hobbit", "failed"));

  expect(button(saving, "Saving photo…")).toBeDefined();
  expect(button(saving, "Use new photo")).toBeUndefined();
  expect(failed).toMatch(
    /<p role="alert" class="[^"]*text-destructive[^"]*">Minioasis could not handle this photo\. Try again\.<\/p>/,
  );
  expect(button(failed, "Use new photo")).toBeDefined();
  expect(button(failed, "Keep current cover")).toBeDefined();
});
