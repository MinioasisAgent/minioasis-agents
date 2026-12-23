import { describe, expect, test } from "vitest";
import {
  failureFromAnswer,
  failureText,
  isServerFailureOrNoAnswer,
  noAnswer,
  type Failure,
} from "./failure";

const traceId = "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00";

function answer(status: number, contentType: string | null): Response {
  return new Response(null, {
    status,
    headers: contentType === null ? {} : { "Content-Type": contentType },
  });
}

describe("failureFromAnswer", () => {
  test.each([500, 502, 503])(
    "a masked %i as Problem Details is an internal error with its trace identifier",
    (status) => {
      const failure = failureFromAnswer(
        { status, title: "Internal error", code: "internal_error", traceId },
        answer(status, "application/problem+json"),
      );

      expect(failure).toEqual({ kind: "internal", status, traceId });
      expect(failureText(failure)).toEqual({
        title: "Internal error",
        traceId,
      });
    },
  );

  test("a masked failure without a trace identifier shows none", () => {
    const failure = failureFromAnswer(
      { status: 503, title: "Internal error", code: "internal_error" },
      answer(503, "application/problem+json; charset=utf-8"),
    );

    expect(failureText(failure)).toEqual({ title: "Internal error" });
  });

  test("any other Problem Details answer shows its title and its detail", () => {
    const failure = failureFromAnswer(
      {
        status: 403,
        title: "Access denied",
        detail: "This account may not use Minioasis.",
        code: "access_denied",
        traceId,
      },
      answer(403, "application/problem+json"),
    );

    expect(failure).toEqual({
      kind: "problem",
      status: 403,
      title: "Access denied",
      detail: "This account may not use Minioasis.",
      code: "access_denied",
    });
    expect(failureText(failure)).toEqual({
      title: "Access denied",
      detail: "This account may not use Minioasis.",
    });
  });

  test("a Problem Details answer without a detail shows its title alone", () => {
    const failure = failureFromAnswer(
      { status: 405, title: "Method not allowed" },
      answer(405, "application/problem+json"),
    );

    expect(failureText(failure)).toEqual({ title: "Method not allowed" });
  });

  test.each<[string, unknown, Response]>([
    ["nginx's own 502", "<html>Bad Gateway</html>", answer(502, "text/html")],
    [
      "nginx's own 504",
      "<html>Gateway Timeout</html>",
      answer(504, "text/html"),
    ],
    ["a 401 of Cloudflare Access", "Unauthorized", answer(401, "text/plain")],
    ["an answer without a content type", "", answer(500, null)],
    [
      "JSON that is not Problem Details",
      { title: "Internal error" },
      answer(500, "application/json"),
    ],
    [
      "Problem Details whose body is not an object",
      "not json",
      answer(503, "application/problem+json"),
    ],
    [
      "Problem Details that is an array",
      [],
      answer(400, "application/problem+json"),
    ],
    [
      "Problem Details without a title",
      { status: 400, detail: "x" },
      answer(400, "application/problem+json"),
    ],
  ])("%s is no answer", (_, body, response) => {
    const failure = failureFromAnswer(body, response);

    expect(failure).toEqual(noAnswer);
    expect(failureText(failure)).toEqual({
      title: "No answer from Minioasis",
      detail: "Check the connection and try again.",
    });
  });
});

describe("isServerFailureOrNoAnswer", () => {
  test.each<[string, Failure, boolean]>([
    ["a masked failure", { kind: "internal", status: 502 }, true],
    ["no answer", noAnswer, true],
    [
      "another server failure as Problem Details",
      { kind: "problem", status: 504, title: "Gateway timeout" },
      true,
    ],
    [
      "ID already registered",
      {
        kind: "problem",
        status: 409,
        title: "ID already registered",
        code: "patrons.id_number_already_registered",
      },
      false,
    ],
    [
      "an invalid field",
      {
        kind: "problem",
        status: 400,
        title: "Invalid ID",
        code: "patrons.invalid_id_number",
      },
      false,
    ],
    [
      "access denied",
      { kind: "problem", status: 403, title: "Access denied" },
      false,
    ],
  ])("%s: %s", (_, failure, expected) => {
    expect(isServerFailureOrNoAnswer(failure)).toBe(expected);
  });
});
