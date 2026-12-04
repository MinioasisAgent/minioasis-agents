import { expect, test, vi } from "vitest";
import { createApiClient } from "@/api/client";
import { createSignInRecovery } from "@/api/signInRecovery";
import { fakeStorage } from "@/test/fakeStorage";
import { describeFailure, noAnswer, outcomeUnknown, settle } from "./failure";

const problemJson = { "Content-Type": "application/problem+json" };
const traceId = "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00";

function answer(status: number, headers: Record<string, string> = {}) {
  return new Response(null, { status, headers });
}

test.each([500, 502, 503])(
  "a masked %i as Problem Details shows its title with the trace identifier",
  (status) => {
    const body = {
      status,
      title: "Internal error",
      code: "internal_error",
      traceId,
    };
    expect(describeFailure(answer(status, problemJson), body)).toEqual({
      kind: "server",
      title: "Internal error",
      traceId,
    });
  },
);

test("a masked failure without a trace identifier shows its title alone", () => {
  expect(
    describeFailure(answer(503, problemJson), { title: "Internal error" }),
  ).toEqual({ kind: "server", title: "Internal error" });
});

test("any other Problem Details answer shows its title, its detail, and its code", () => {
  const body = {
    status: 409,
    title: "Name already used",
    detail: "Another member type already has this name.",
    code: "member_types.name_taken",
    traceId,
  };
  expect(
    describeFailure(
      answer(409, {
        "Content-Type": "Application/Problem+JSON; charset=utf-8",
      }),
      body,
    ),
  ).toEqual({
    kind: "problem",
    title: "Name already used",
    detail: "Another member type already has this name.",
    code: "member_types.name_taken",
  });
});

test("the two 403 answers of brief 002 are Problem Details with title and detail", () => {
  const body = {
    status: 403,
    title: "Access denied",
    detail: "This account may not use Minioasis.",
    code: "access_denied",
    traceId,
  };
  expect(describeFailure(answer(403, problemJson), body)).toMatchObject({
    kind: "problem",
    title: "Access denied",
    detail: "This account may not use Minioasis.",
  });
});

test("a Problem Details answer without a detail shows its title alone", () => {
  expect(
    describeFailure(answer(404, problemJson), {
      title: "Not found",
      detail: "",
    }),
  ).toEqual({ kind: "problem", title: "Not found" });
});

test("no answer at all is No answer from Minioasis", () => {
  expect(describeFailure(undefined, undefined)).toBe(noAnswer);
  expect(noAnswer).toEqual({
    kind: "noAnswer",
    title: "No answer from Minioasis",
    detail: "Check the connection and try again.",
  });
});

test.each([
  [
    "nginx's own 502 page",
    answer(502, { "Content-Type": "text/html" }),
    "<html>Bad Gateway</html>",
  ],
  ["a 504 without a content type", answer(504), ""],
  [
    "JSON that is not Problem Details",
    answer(500, { "Content-Type": "application/json" }),
    { title: "Internal error" },
  ],
  [
    "Problem Details without a title",
    answer(500, problemJson),
    { status: 500 },
  ],
  [
    "Problem Details with an empty title",
    answer(400, problemJson),
    { title: " " },
  ],
  [
    "Problem Details whose body is not an object",
    answer(400, problemJson),
    "oops",
  ],
  ["Problem Details whose body is an array", answer(400, problemJson), []],
])("%s is No answer from Minioasis", (_, response, body) => {
  expect(describeFailure(response, body)).toBe(noAnswer);
});

test("only a Problem Details answer that is not masked says that nothing changed", () => {
  expect(outcomeUnknown({ kind: "problem", title: "Invalid name" })).toBe(
    false,
  );
  expect(outcomeUnknown({ kind: "server", title: "Internal error" })).toBe(
    true,
  );
  expect(outcomeUnknown(noAnswer)).toBe(true);
});

test("settle passes on the data of a success", async () => {
  const settled = await settle(() =>
    Promise.resolve({ data: [1], response: answer(200) }),
  );
  expect(settled).toEqual({ ok: true, data: [1] });
});

test("settle describes the failure of an answer that is not a success", async () => {
  const settled = await settle(() =>
    Promise.resolve({
      error: {
        title: "Member type not found",
        detail: "No member type was found with this identifier.",
      },
      response: answer(404, problemJson),
    }),
  );
  expect(settled).toEqual({
    ok: false,
    failure: {
      kind: "problem",
      title: "Member type not found",
      detail: "No member type was found with this identifier.",
    },
  });
});

test("settle turns a call that throws into No answer from Minioasis", async () => {
  const settled = await settle(() =>
    Promise.reject(new TypeError("Failed to fetch")),
  );
  expect(settled).toEqual({ ok: false, failure: noAnswer });
});

// The calls of the member types page, through the one API client.
const origin = "http://minioasis.test";
class PageRequest extends Request {
  constructor(input: RequestInfo | URL, init?: RequestInit) {
    super(typeof input === "string" ? new URL(input, origin) : input, init);
  }
}

function clientAnswering(respond: () => Promise<Response>) {
  const storage = fakeStorage();
  return createApiClient({
    recovery: createSignInRecovery({ storage: () => storage, reload: vi.fn() }),
    Request: PageRequest,
    fetch: respond,
  });
}

const limits = {
  bookLimit: 3,
  loanDays: 21,
  renewals: 2,
  renewalDays: 14,
  finePerDay: 0.5,
};

test("a 204 to the change of the limits is a success", async () => {
  const api = clientAnswering(() =>
    Promise.resolve(new Response(null, { status: 204 })),
  );
  const settled = await settle(() =>
    api.PUT("/api/v1/member-types/{id}/limits", {
      params: { path: { id: "3BOOKMEMBE" } },
      body: limits,
    }),
  );
  expect(settled.ok).toBe(true);
});

test("a success whose body cannot be read is No answer from Minioasis", async () => {
  const api = clientAnswering(() =>
    Promise.resolve(
      new Response("{cut off", {
        status: 201,
        headers: { "Content-Type": "application/json" },
      }),
    ),
  );
  const settled = await settle(() =>
    api.POST("/api/v1/member-types", {
      body: { name: "Gold", enrolmentFee: 0, membershipMonths: 12, ...limits },
    }),
  );
  expect(settled).toEqual({ ok: false, failure: noAnswer });
});

test("a request that gets no answer is No answer from Minioasis", async () => {
  const api = clientAnswering(() =>
    Promise.reject(new TypeError("Failed to fetch")),
  );
  const settled = await settle(() => api.GET("/api/v1/member-types"));
  expect(settled).toEqual({ ok: false, failure: noAnswer });
});

test("a Problem Details answer through the client keeps its public code", async () => {
  const api = clientAnswering(() =>
    Promise.resolve(
      new Response(
        JSON.stringify({
          status: 400,
          title: "Invalid loan days",
          detail: "The loan days must be a whole number from 1 to 365.",
          code: "member_types.invalid_loan_days",
          traceId,
        }),
        { status: 400, headers: problemJson },
      ),
    ),
  );
  const settled = await settle(() =>
    api.PUT("/api/v1/member-types/{id}/limits", {
      params: { path: { id: "GOLD" } },
      body: limits,
    }),
  );
  expect(settled).toEqual({
    ok: false,
    failure: {
      kind: "problem",
      title: "Invalid loan days",
      detail: "The loan days must be a whole number from 1 to 365.",
      code: "member_types.invalid_loan_days",
    },
  });
});
