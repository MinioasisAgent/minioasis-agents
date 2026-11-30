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

/** Whether the object type has a required key. */
type HasRequiredKey<T> = Partial<T> extends T ? false : true;

/**
 * The header parameters without `X-Requested-With`, which the client sends on
 * every call. `header` stays required while another required header remains.
 */
type HeaderWithoutRequestedWith<Header> =
  HasRequiredKey<Omit<Header, typeof requestedWithHeader>> extends true
    ? { header: Omit<Header, typeof requestedWithHeader> }
    : { header?: Omit<Header, typeof requestedWithHeader> };

/**
 * An operation of the contract, without `X-Requested-With` among the
 * parameters that a caller passes.
 */
export type WithoutRequestedWith<Operation> = Operation extends {
  parameters: infer Parameters;
}
  ? Omit<Operation, "parameters"> & {
      parameters: Parameters extends { header: infer Header }
        ? Omit<Parameters, "header"> & HeaderWithoutRequestedWith<Header>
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
