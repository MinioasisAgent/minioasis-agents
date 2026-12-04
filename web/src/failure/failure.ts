/**
 * How a failed API call is shown to staff (brief 003, part 2, step 9, which
 * brief 004 uses for every request of the member types page).
 *
 * - A masked server failure, which is a 500, 502, or 503 as Problem Details,
 *   shows its title, "Internal error", with the trace identifier.
 * - Any other Problem Details answer shows its title and its detail, as the
 *   backend returns them (FE-002).
 * - No answer at all, or an answer that is not Problem Details, such as
 *   nginx's own 502 or 504, shows "No answer from Minioasis" and "Check the
 *   connection and try again.", without a trace identifier.
 */
export type Failure =
  | {
      kind: "problem";
      title: string;
      detail?: string;
      /** The public error code, which can name a field of a form. */
      code?: string;
    }
  | { kind: "server"; title: string; traceId?: string }
  | { kind: "noAnswer"; title: string; detail: string };

export const noAnswer: Failure = {
  kind: "noAnswer",
  title: "No answer from Minioasis",
  detail: "Check the connection and try again.",
};

/** The statuses of a masked server failure (ER-006, and the contract's ServerFailure). */
const maskedStatuses = new Set([500, 502, 503]);

/**
 * What to show for an answer that was not a success. `body` is the answer's
 * body as the API client read it: parsed JSON when it was JSON, its text
 * otherwise. `response` is undefined when no answer came.
 */
export function describeFailure(
  response: Response | undefined,
  body: unknown,
): Failure {
  if (response === undefined || !isProblemDetails(response)) {
    return noAnswer;
  }
  if (typeof body !== "object" || body === null || Array.isArray(body)) {
    return noAnswer;
  }

  const { title, detail, code, traceId } = body as Record<string, unknown>;
  if (!isText(title)) {
    return noAnswer;
  }

  if (maskedStatuses.has(response.status)) {
    return isText(traceId)
      ? { kind: "server", title, traceId }
      : { kind: "server", title };
  }

  return {
    kind: "problem",
    title,
    ...(isText(detail) ? { detail } : {}),
    ...(isText(code) ? { code } : {}),
  };
}

/**
 * Whether the request may have changed data although it failed: after a
 * masked server failure or without a usable answer, the outcome is unknown.
 * A Problem Details answer that is not masked says that nothing was done.
 */
export function outcomeUnknown(failure: Failure): boolean {
  return failure.kind !== "problem";
}

/** The result of one API call: its data, or what to show for its failure. */
export type Settled<Data> =
  { ok: true; data: Data } | { ok: false; failure: Failure };

/**
 * Makes one API call and settles it. A call that throws, because no answer
 * came or a successful answer could not be read, is "No answer from
 * Minioasis".
 */
export async function settle<Data>(
  call: () => Promise<{ data?: Data; error?: unknown; response: Response }>,
): Promise<Settled<Data | undefined>> {
  try {
    const { data, error, response } = await call();
    if (response.ok) {
      return { ok: true, data };
    }
    return { ok: false, failure: describeFailure(response, error) };
  } catch {
    return { ok: false, failure: noAnswer };
  }
}

function isProblemDetails(response: Response): boolean {
  const mediaType = response.headers
    .get("Content-Type")
    ?.split(";")[0]
    ?.trim()
    .toLowerCase();
  return mediaType === "application/problem+json";
}

function isText(value: unknown): value is string {
  return typeof value === "string" && value.trim() !== "";
}
