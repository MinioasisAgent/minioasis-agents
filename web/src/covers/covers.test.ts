import { expect, test, vi } from "vitest";
import { createApiClient } from "@/api/client";
import { createSignInRecovery } from "@/api/signInRecovery";
import { fakeStorage } from "@/test/fakeStorage";
import { loadThumbnail } from "./coverApi";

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
