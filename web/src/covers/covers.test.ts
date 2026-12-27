import { expect, test, vi } from "vitest";
import { createApiClient } from "@/api/client";
import { createSignInRecovery } from "@/api/signInRecovery";
import { fakeStorage } from "@/test/fakeStorage";
import {
  deleteCover,
  loadCover,
  loadStandardCover,
  loadThumbnail,
  putCover,
} from "./coverApi";

// Node's Request needs an absolute address. In the browser a relative one
// resolves against the page's own address.
const origin = "http://minioasis.test";
class PageRequest extends Request {
  constructor(input: RequestInfo | URL, init?: RequestInit) {
    super(typeof input === "string" ? new URL(input, origin) : input, init);
  }
}

function clientAnswering(answer: () => Promise<Response>) {
  const requests: Request[] = [];
  const storage = fakeStorage();
  const client = createApiClient({
    recovery: createSignInRecovery({ storage: () => storage, reload: vi.fn() }),
    Request: PageRequest,
    fetch: (request) => {
      requests.push(request);
      return answer();
    },
  });
  return { client, requests };
}

const problem = (status: number, code: string) =>
  new Response(
    JSON.stringify({ status, title: "Title", detail: "Detail.", code }),
    {
      status,
      headers: { "Content-Type": "application/problem+json" },
    },
  );

const signal = () => new AbortController().signal;

test("a row without a title shows no cover photo and sends no request", async () => {
  const { client, requests } = clientAnswering(() =>
    Promise.resolve(new Response(null, { status: 500 })),
  );

  expect(await loadThumbnail(null, signal(), client)).toEqual({ kind: "none" });
  expect(requests).toHaveLength(0);
});

test("a stored thumbnail is requested with X-Requested-With and returned as an image", async () => {
  const bytes = new Uint8Array([0x52, 0x49, 0x46, 0x46]);
  const { client, requests } = clientAnswering(() =>
    Promise.resolve(
      new Response(bytes, {
        status: 200,
        headers: { "Content-Type": "image/webp", "Cache-Control": "no-store" },
      }),
    ),
  );

  const thumbnail = await loadThumbnail("42", signal(), client);

  expect(requests).toHaveLength(1);
  expect(requests[0]?.method).toBe("GET");
  expect(requests[0]?.url).toBe(`${origin}/api/v1/titles/42/cover/thumbnail`);
  expect(requests[0]?.headers.get("X-Requested-With")).toBe("XMLHttpRequest");
  expect(thumbnail.kind).toBe("photo");
  if (thumbnail.kind === "photo") {
    expect(new Uint8Array(await thumbnail.image.arrayBuffer())).toEqual(bytes);
  }
});

test("a 404 covers.not_found shows no cover photo", async () => {
  const { client } = clientAnswering(() =>
    Promise.resolve(problem(404, "covers.not_found")),
  );

  expect(await loadThumbnail("42", signal(), client)).toEqual({
    kind: "none",
  });
});

test.each([
  ["a masked 500", () => Promise.resolve(problem(500, "internal_error"))],
  ["a masked 503", () => Promise.resolve(problem(503, "internal_error"))],
  [
    "a 404 that is not Problem Details",
    () => Promise.resolve(new Response("Not Found", { status: 404 })),
  ],
  ["no answer", () => Promise.reject(new TypeError("Failed to fetch"))],
])("%s makes the thumbnail unavailable", async (_, answer) => {
  const { client } = clientAnswering(answer);

  expect(await loadThumbnail("42", signal(), client)).toEqual({
    kind: "unavailable",
  });
});

test("the title's page loads the standard image, and a missing cover shows no cover photo (brief 012, part 2, step 1)", async () => {
  const { client, requests } = clientAnswering(() =>
    Promise.resolve(problem(404, "covers.not_found")),
  );

  expect(await loadCover("42", "standard", signal(), client)).toEqual({
    kind: "none",
  });
  expect(requests[0]?.url).toBe(`${origin}/api/v1/titles/42/cover/standard`);
});

test("an enlarged cover is the standard image, which a click loads (step 8)", async () => {
  const bytes = new Uint8Array([0x52, 0x49, 0x46, 0x46]);
  const { client, requests } = clientAnswering(() =>
    Promise.resolve(
      new Response(bytes, {
        status: 200,
        headers: { "Content-Type": "image/webp" },
      }),
    ),
  );

  const image = await loadStandardCover("7", signal(), client);

  expect(image.kind).toBe("photo");
  expect(requests[0]?.url).toBe(`${origin}/api/v1/titles/7/cover/standard`);
});

test("the two images are sent as the parts standard and thumbnail of one multipart body (step 4)", async () => {
  const { client, requests } = clientAnswering(() =>
    Promise.resolve(new Response(null, { status: 204 })),
  );
  const standard = new Blob(["RIFF----WEBPstandard"], { type: "image/webp" });
  const thumbnail = new Blob(["RIFF----WEBPthumb"], { type: "image/webp" });

  expect(await putCover("42", { standard, thumbnail }, client)).toEqual({
    ok: true,
    data: undefined,
  });

  const request = requests[0];
  expect(requests).toHaveLength(1);
  expect(request?.method).toBe("PUT");
  expect(request?.url).toBe(`${origin}/api/v1/titles/42/cover`);
  expect(request?.headers.get("Content-Type")).toMatch(
    /^multipart\/form-data; boundary=/,
  );
  expect(request?.headers.get("X-Requested-With")).toBe("XMLHttpRequest");
  const form = await request?.formData();
  expect([...(form?.keys() ?? [])]).toEqual(["standard", "thumbnail"]);
  expect(await (form?.get("standard") as Blob).text()).toBe(
    "RIFF----WEBPstandard",
  );
  expect(await (form?.get("thumbnail") as Blob).text()).toBe(
    "RIFF----WEBPthumb",
  );
});

test("a failed upload or removal is a failure to show, with no answer when the network fails (step 5)", async () => {
  const photo = { standard: new Blob(["a"]), thumbnail: new Blob(["b"]) };

  const masked = clientAnswering(() =>
    Promise.resolve(problem(503, "internal_error")),
  );
  expect(await putCover("42", photo, masked.client)).toEqual({
    ok: false,
    failure: { kind: "internal", status: 503 },
  });

  const lost = clientAnswering(() =>
    Promise.reject(new TypeError("Failed to fetch")),
  );
  expect(await deleteCover("42", lost.client)).toEqual({
    ok: false,
    failure: { kind: "no-answer" },
  });
});

test("Remove photo sends DELETE, and a 204 is a success (step 6)", async () => {
  const { client, requests } = clientAnswering(() =>
    Promise.resolve(new Response(null, { status: 204 })),
  );

  expect(await deleteCover("42", client)).toEqual({
    ok: true,
    data: undefined,
  });
  expect(requests[0]?.method).toBe("DELETE");
  expect(requests[0]?.url).toBe(`${origin}/api/v1/titles/42/cover`);
});
