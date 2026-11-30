import createClient, { type Client, type Middleware } from "openapi-fetch";
import type { paths } from "./generated/schema";
import type { SignInRecovery } from "./signInRecovery";

/**
 * The one client of the Minioasis API (FE-005). It calls relative paths under
 * `/api/`, so the browser sends each call to the address the page came from,
 * and nginx, or Vite's development server, passes it to the backend (FE-004).
 * It sends no token and stores none: Cloudflare Access adds its token itself.
 */

const requestedWithHeader = "X-Requested-With";
const requestedWithValue = "XMLHttpRequest";

/**
 * The contract's operations, without the header `X-Requested-With` among the
 * parameters that a caller passes, because the client sends it on every call.
 */
type WithoutRequestedWith<Operation> = Operation extends {
  parameters: infer Parameters;
}
  ? Omit<Operation, "parameters"> & {
      parameters: Parameters extends { header: infer Header }
        ? Omit<Parameters, "header"> & {
            header?: Omit<Header, typeof requestedWithHeader>;
          }
        : Parameters;
    }
  : Operation;

export type ApiPaths = {
  [Path in keyof paths]: {
    [Method in keyof paths[Path]]: WithoutRequestedWith<paths[Path][Method]>;
  };
};

export type ApiClient = Client<ApiPaths>;

export interface ApiClientOptions {
  recovery: SignInRecovery;
  /** Replaces `globalThis.fetch`, for tests. */
  fetch?: (request: Request) => Promise<Response>;
  /** Replaces `globalThis.Request`, for tests. */
  Request?: typeof Request;
}

export function createApiClient({
  recovery,
  fetch,
  Request,
}: ApiClientOptions): ApiClient {
  const client = createClient<ApiPaths>({
    ...(fetch === undefined ? {} : { fetch }),
    ...(Request === undefined ? {} : { Request }),
  });

  const middleware: Middleware = {
    // Set here, after a caller's own headers, so that no call goes without it.
    onRequest({ request }) {
      request.headers.set(requestedWithHeader, requestedWithValue);
      return request;
    },
    async onResponse({ response }) {
      await recovery.observe(response);
      return response;
    },
  };
  client.use(middleware);

  return client;
}
