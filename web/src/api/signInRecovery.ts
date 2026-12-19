import {
  readItem,
  removeItem,
  writeItem,
  type StorageSource,
} from "@/lib/browserStorage";

/**
 * What the frontend does when an API call is answered 401 (FE-004).
 *
 * On a 401, the page is reloaded one time, so that Cloudflare Access can sign
 * the staff member in again. The reload is remembered in sessionStorage, which
 * outlives the reload and belongs to this tab only. While it is remembered, a
 * 401 does not reload again: the notice shows the backend's Problem Details
 * title and detail, or, when the 401 is not Problem Details, asks the staff
 * patron to sign in again. An API call that succeeds forgets the reload.
 *
 * Only a success forgets the reload, so a 401 after the reload never reloads
 * again, even when other failures come between them. When sessionStorage
 * cannot be read or written, the reload cannot be remembered, so the page is
 * not reloaded at all and the notice is shown at once. Either way the page can
 * never reload in a loop.
 */

/** The key in sessionStorage that remembers the reload. */
export const reloadedKey = "minioasis.signInReload";

/** What the staff member sees after a 401 that does not reload the page. */
export interface SignInNotice {
  title: string;
  detail?: string;
}

/** The notice for a 401 that is not Problem Details, such as Cloudflare Access's own. */
export const signInAgainNotice: SignInNotice = {
  title: "Your sign-in has ended",
  detail: "Reload the page to sign in again.",
};

export interface SignInRecovery {
  /** Takes every response of an API call. It never consumes the response's body. */
  observe: (response: Response) => Promise<void>;
  /** The notice to show, or `null`. */
  getNotice: () => SignInNotice | null;
  /** Calls the listener whenever the notice changes, and returns a function that stops it. */
  subscribe: (listener: () => void) => () => void;
}

export interface SignInRecoveryOptions {
  /** The tab's sessionStorage. */
  storage: StorageSource;
  /** Reloads the page. */
  reload: () => void;
}

export function createSignInRecovery({
  storage,
  reload,
}: SignInRecoveryOptions): SignInRecovery {
  let notice: SignInNotice | null = null;
  let reloading = false;
  const listeners = new Set<() => void>();

  function show(next: SignInNotice | null): void {
    // Each 401 is a new notice, even with the same text, so that a notice
    // that staff closed shows again (brief 040, part 2, step 5).
    notice = next === null ? null : { ...next };
    for (const listener of listeners) {
      listener();
    }
  }

  async function observe(response: Response): Promise<void> {
    if (response.ok) {
      removeItem(storage, reloadedKey);
      if (notice !== null) {
        show(null);
      }
      return;
    }

    if (response.status !== 401 || reloading) {
      return;
    }

    const reloadedBefore = readItem(storage, reloadedKey);
    if (reloadedBefore === null && writeItem(storage, reloadedKey, "1")) {
      reloading = true;
      reload();
      return;
    }

    show(await noticeFor(response));
  }

  return {
    observe,
    getNotice: () => notice,
    subscribe: (listener) => {
      listeners.add(listener);
      return () => {
        listeners.delete(listener);
      };
    },
  };
}

/** The backend's title and detail when the 401 is Problem Details, otherwise the request to sign in again. */
async function noticeFor(response: Response): Promise<SignInNotice> {
  const mediaType = response.headers
    .get("Content-Type")
    ?.split(";")[0]
    ?.trim()
    .toLowerCase();
  if (mediaType !== "application/problem+json") {
    return signInAgainNotice;
  }

  let body: unknown;
  try {
    body = await response.clone().json();
  } catch {
    return signInAgainNotice;
  }

  if (typeof body !== "object" || body === null) {
    return signInAgainNotice;
  }

  const { title, detail } = body as Record<string, unknown>;
  if (typeof title !== "string" || title.trim() === "") {
    return signInAgainNotice;
  }

  return typeof detail === "string" && detail.trim() !== ""
    ? { title, detail }
    : { title };
}
