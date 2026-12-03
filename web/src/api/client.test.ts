import { expect, test, vi } from "vitest";
import { fakeStorage } from "@/test/fakeStorage";
import { createApiClient } from "./client";
import { createSignInRecovery } from "./signInRecovery";

// Node's Request needs an absolute address. In the browser a relative one
// resolves against the page's own address.
const origin = "http://minioasis.test";
class PageRequest extends Request {
  constructor(input: RequestInfo | URL, init?: RequestInit) {
    super(typeof input === "string" ? new URL(input, origin) : input, init);
  }
}

function clientAnswering(response: () => Response) {
  const requests: Request[] = [];
  const reload = vi.fn();
  const storage = fakeStorage();
  const api = createApiClient({
    recovery: createSignInRecovery({ storage: () => storage, reload }),
    Request: PageRequest,
    fetch: (request) => {
      requests.push(request);
      return Promise.resolve(response());
    },
  });
  return { api, requests, reload };
}

const item = () =>
  new Response(
    JSON.stringify({
      id: "12",
      bibliographicRecordId: "7",
      barcode: null,
      callNumber: null,
    }),
    { status: 200, headers: { "Content-Type": "application/json" } },
  );

test("calls a relative path under /api/, with X-Requested-With and no token", async () => {
  const { api, requests } = clientAnswering(item);

  const { data } = await api.GET("/api/v1/items/{id}", {
    params: { path: { id: "12" } },
  });

  expect(data?.id).toBe("12");
  expect(requests).toHaveLength(1);
  const [request] = requests;
  expect(request?.url).toBe(`${origin}/api/v1/items/12`);
  expect(request?.headers.get("X-Requested-With")).toBe("XMLHttpRequest");
  expect(request?.headers.get("Authorization")).toBeNull();
  expect(request?.headers.get("Cf-Access-Jwt-Assertion")).toBeNull();
});

test("sends X-Requested-With even when a caller sets another value", async () => {
  const { api, requests } = clientAnswering(item);

  await api.GET("/api/v1/items/{id}", {
    params: { path: { id: "12" } },
    headers: { "X-Requested-With": "fetch" },
  });

  expect(requests[0]?.headers.get("X-Requested-With")).toBe("XMLHttpRequest");
});

test("passes every response to the sign-in recovery, and still returns its body", async () => {
  const { api, reload } = clientAnswering(
    () =>
      new Response(
        JSON.stringify({
          status: 401,
          title: "Sign-in required",
          detail: "Your sign-in could not be confirmed.",
          code: "unauthenticated",
          traceId: "00-trace-00",
        }),
        {
          status: 401,
          headers: { "Content-Type": "application/problem+json" },
        },
      ),
  );

  const { error, response } = await api.GET("/api/v1/items/{id}", {
    params: { path: { id: "12" } },
  });

  expect(reload).toHaveBeenCalledTimes(1);
  expect(response.status).toBe(401);
  expect(error?.title).toBe("Sign-in required");
});
