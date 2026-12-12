import { expect, test, vi } from "vitest";
import { createApiClient } from "@/api/client";
import { createSignInRecovery } from "@/api/signInRecovery";
import { fakeStorage } from "@/test/fakeStorage";
import {
  deletePortrait,
  loadPortrait,
  loadPortraitThumbnail,
  putPortrait,
} from "./portraitApi";

/** The portrait routes of brief 018, part 3, as the patron's page uses them. */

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

test("the patron's page requests the standard image with X-Requested-With and shows it (step 6)", async () => {
  const bytes = new Uint8Array([0x52, 0x49, 0x46, 0x46]);
  const { client, requests } = clientAnswering(() =>
    Promise.resolve(
      new Response(bytes, {
        status: 200,
        headers: { "Content-Type": "image/webp", "Cache-Control": "no-store" },
      }),
    ),
  );

  const portrait = await loadPortrait("42", signal(), client);

  expect(requests).toHaveLength(1);
  expect(requests[0]?.method).toBe("GET");
  expect(requests[0]?.url).toBe(
    `${origin}/api/v1/patrons/42/portrait/standard`,
  );
  expect(requests[0]?.headers.get("X-Requested-With")).toBe("XMLHttpRequest");
  expect(portrait.kind).toBe("photo");
  if (portrait.kind === "photo") {
    expect(new Uint8Array(await portrait.image.arrayBuffer())).toEqual(bytes);
  }
});

test("a 404 portraits.not_found shows no portrait (step 6)", async () => {
  const { client } = clientAnswering(() =>
    Promise.resolve(problem(404, "portraits.not_found")),
  );

  expect(await loadPortrait("42", signal(), client)).toEqual({ kind: "none" });
});

test.each([
  ["a masked 500", () => Promise.resolve(problem(500, "internal_error"))],
  ["a masked 503", () => Promise.resolve(problem(503, "internal_error"))],
  [
    "a 404 that is not Problem Details",
    () => Promise.resolve(new Response("Not Found", { status: 404 })),
  ],
  ["no answer", () => Promise.reject(new TypeError("Failed to fetch"))],
])("%s makes the portrait unavailable (step 7)", async (_, answer) => {
  const { client } = clientAnswering(answer);

  expect(await loadPortrait("42", signal(), client)).toEqual({
    kind: "unavailable",
  });
});

test("the two images are sent as the parts standard and thumbnail of one multipart body", async () => {
  const { client, requests } = clientAnswering(() =>
    Promise.resolve(new Response(null, { status: 204 })),
  );
  const standard = new Blob(["RIFF----WEBPstandard"], { type: "image/webp" });
  const thumbnail = new Blob(["RIFF----WEBPthumb"], { type: "image/webp" });

  expect(await putPortrait("42", { standard, thumbnail }, client)).toEqual({
    ok: true,
    data: undefined,
  });

  const request = requests[0];
  expect(requests).toHaveLength(1);
  expect(request?.method).toBe("PUT");
  expect(request?.url).toBe(`${origin}/api/v1/patrons/42/portrait`);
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

test("Remove portrait sends DELETE, and a 204 is a success (step 6)", async () => {
  const { client, requests } = clientAnswering(() =>
    Promise.resolve(new Response(null, { status: 204 })),
  );

  expect(await deletePortrait("42", client)).toEqual({
    ok: true,
    data: undefined,
  });
  expect(requests[0]?.method).toBe("DELETE");
  expect(requests[0]?.url).toBe(`${origin}/api/v1/patrons/42/portrait`);
});

test("a failed save or removal is a failure to show, with no answer when the network fails (step 7)", async () => {
  const photo = { standard: new Blob(["a"]), thumbnail: new Blob(["b"]) };

  const masked = clientAnswering(() =>
    Promise.resolve(problem(503, "internal_error")),
  );
  expect(await putPortrait("42", photo, masked.client)).toEqual({
    ok: false,
    failure: { kind: "internal", status: 503 },
  });

  const refused = clientAnswering(() =>
    Promise.resolve(problem(400, "portraits.invalid_photo")),
  );
  expect(await putPortrait("42", photo, refused.client)).toEqual({
    ok: false,
    failure: {
      kind: "problem",
      status: 400,
      title: "Title",
      detail: "Detail.",
      code: "portraits.invalid_photo",
    },
  });

  const lost = clientAnswering(() =>
    Promise.reject(new TypeError("Failed to fetch")),
  );
  expect(await deletePortrait("42", lost.client)).toEqual({
    ok: false,
    failure: { kind: "no-answer" },
  });
});

test("a row of the patrons list requests the thumbnail with X-Requested-With and shows it (step 8)", async () => {
  const bytes = new Uint8Array([0x52, 0x49, 0x46, 0x46]);
  const { client, requests } = clientAnswering(() =>
    Promise.resolve(
      new Response(bytes, {
        status: 200,
        headers: { "Content-Type": "image/webp" },
      }),
    ),
  );

  const thumbnail = await loadPortraitThumbnail("42", signal(), client);

  expect(requests).toHaveLength(1);
  expect(requests[0]?.url).toBe(
    `${origin}/api/v1/patrons/42/portrait/thumbnail`,
  );
  expect(requests[0]?.headers.get("X-Requested-With")).toBe("XMLHttpRequest");
  expect(thumbnail.kind).toBe("photo");
});

test.each([
  [
    "a 404 portraits.not_found",
    () => Promise.resolve(problem(404, "portraits.not_found")),
    "none",
  ],
  [
    "a masked 503",
    () => Promise.resolve(problem(503, "internal_error")),
    "unavailable",
  ],
  [
    "no answer",
    () => Promise.reject(new TypeError("Failed to fetch")),
    "unavailable",
  ],
])(
  "%s shows the list's portrait cell as %s (step 8)",
  async (_, answer, kind) => {
    const { client } = clientAnswering(answer);

    expect(await loadPortraitThumbnail("42", signal(), client)).toEqual({
      kind,
    });
  },
);
