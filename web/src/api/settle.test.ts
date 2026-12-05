import { expect, test } from "vitest";
import { noAnswer } from "./failure";
import { settle } from "./settle";

const isList = (data: unknown): data is unknown[] => Array.isArray(data);

test("a success whose data is usable is the data", async () => {
  const outcome = await settle(
    () =>
      Promise.resolve({
        data: [1],
        response: new Response(null, { status: 200 }),
      }),
    isList,
  );

  expect(outcome).toEqual({ ok: true, data: [1] });
});

test("a success whose data is not usable is no answer", async () => {
  const outcome = await settle(
    () =>
      Promise.resolve({
        data: { not: "a list" },
        response: new Response(null, { status: 200 }),
      }),
    isList,
  );

  expect(outcome).toEqual({ ok: false, failure: noAnswer });
});

test("a call that throws, such as a network failure, is no answer", async () => {
  const outcome = await settle(
    () => Promise.reject(new TypeError("Failed to fetch")),
    isList,
  );

  expect(outcome).toEqual({ ok: false, failure: noAnswer });
});

test("an answer that is not a success is its failure", async () => {
  const outcome = await settle(
    () =>
      Promise.resolve({
        error: {
          status: 503,
          title: "Internal error",
          code: "internal_error",
          traceId: "00-trace-00",
        },
        response: new Response(null, {
          status: 503,
          headers: { "Content-Type": "application/problem+json" },
        }),
      }),
    isList,
  );

  expect(outcome).toEqual({
    ok: false,
    failure: { kind: "internal", status: 503, traceId: "00-trace-00" },
  });
});
