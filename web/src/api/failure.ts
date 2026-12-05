/**
 * How a failed API call is shown to staff (brief 003, part 2, step 9). There
 * are three kinds, and every page shows them the same way:
 *
 * - `internal`: a masked server failure, a 500, 502, or 503 as Problem
 *   Details. Staff see "Internal error" and the trace identifier.
 * - `problem`: any other Problem Details answer. Staff see its title and its
 *   detail, as the backend wrote them (FE-002).
 * - `no-answer`: no answer at all, or an answer that is not Problem Details,
 *   such as nginx's own 502 or 504, or a success whose body cannot be used.
 */
export type Failure =
  | { kind: "internal"; status: number; traceId?: string }
  | {
      kind: "problem";
      status: number;
      title: string;
      detail?: string;
      code?: string;
    }
  | { kind: "no-answer" };

/** The statuses of a masked server failure (ER-006). */
const maskedStatuses: ReadonlySet<number> = new Set([500, 502, 503]);

export const noAnswer: Failure = { kind: "no-answer" };

/**
 * The failure that an answer which is not a success stands for. `body` is
 * what openapi-fetch read from it: the parsed JSON when the body was JSON,
 * otherwise its text.
 */
export function failureFromAnswer(body: unknown, response: Response): Failure {
  if (!isProblemDetailsType(response)) {
    return noAnswer;
  }
  if (typeof body !== "object" || body === null || Array.isArray(body)) {
    return noAnswer;
  }

  const { title, detail, code, traceId } = body as Record<string, unknown>;
  if (maskedStatuses.has(response.status)) {
    return {
      kind: "internal",
      status: response.status,
      ...(nonEmptyString(traceId) ? { traceId } : {}),
    };
  }
  if (!nonEmptyString(title)) {
    return noAnswer;
  }
  return {
    kind: "problem",
    status: response.status,
    title,
    ...(nonEmptyString(detail) ? { detail } : {}),
    ...(nonEmptyString(code) ? { code } : {}),
  };
}

/** What staff see of a failure. */
export interface FailureText {
  title: string;
  detail?: string;
  traceId?: string;
}

export function failureText(failure: Failure): FailureText {
  switch (failure.kind) {
    case "internal":
      return {
        title: "Internal error",
        ...(failure.traceId === undefined ? {} : { traceId: failure.traceId }),
      };
    case "problem":
      return {
        title: failure.title,
        ...(failure.detail === undefined ? {} : { detail: failure.detail }),
      };
    case "no-answer":
      return {
        title: "No answer from Minioasis",
        detail: "Check the connection and try again.",
      };
  }
}

/**
 * Whether Minioasis may have done the work although the answer was not a
 * success: after a server failure, or when no usable answer came back
 * (brief 003, part 2, step 7).
 */
export function isServerFailureOrNoAnswer(failure: Failure): boolean {
  switch (failure.kind) {
    case "internal":
    case "no-answer":
      return true;
    case "problem":
      return failure.status >= 500;
  }
}

function isProblemDetailsType(response: Response): boolean {
  const mediaType = response.headers
    .get("Content-Type")
    ?.split(";")[0]
    ?.trim()
    .toLowerCase();
  return mediaType === "application/problem+json";
}

function nonEmptyString(value: unknown): value is string {
  return typeof value === "string" && value.trim() !== "";
}
