import { failureFromAnswer, noAnswer, type Failure } from "./failure";

/** What a page needs from one API call: the data, or the failure to show. */
export type Outcome<T> =
  { ok: true; data: T } | { ok: false; failure: Failure };

/** The shape of every openapi-fetch result. */
interface Answer<T> {
  data?: T;
  error?: unknown;
  response: Response;
}

/**
 * Runs one API call and turns its result into an outcome. A call that throws,
 * because the network failed, the answer was cut off, or a success's body is
 * not JSON, has no answer. The data of a success has the type that the
 * contract gives it (FE-005), and the page uses it as it is. The caller
 * ignores the outcome of a call it aborted.
 */
export async function settle<T>(
  call: () => Promise<Answer<T>>,
): Promise<Outcome<T>> {
  let answer: Answer<T>;
  try {
    answer = await call();
  } catch {
    return { ok: false, failure: noAnswer };
  }

  if (answer.response.ok) {
    return { ok: true, data: answer.data as T };
  }
  return {
    ok: false,
    failure: failureFromAnswer(answer.error, answer.response),
  };
}
