import { describe, expect, test, vi } from "vitest";
import { fakeStorage } from "@/test/fakeStorage";
import {
  createSignInRecovery,
  reloadedKey,
  signInAgainNotice,
} from "./signInRecovery";

function problem(status: number, body: object): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/problem+json" },
  });
}

const backend401 = () =>
  problem(401, {
    status: 401,
    title: "Sign-in required",
    detail: "Your sign-in could not be confirmed.",
    code: "unauthenticated",
    traceId: "00-trace-00",
  });

// Cloudflare Access's own 401 is not Problem Details.
const cloudflare401 = () =>
  new Response("Unauthorized", {
    status: 401,
    headers: { "Content-Type": "text/plain" },
  });

const success = () =>
  new Response("{}", {
    status: 200,
    headers: { "Content-Type": "application/json" },
  });

/** One page load: a recovery over the tab's storage, as after each reload. */
function pageLoad(storage: Storage) {
  const reload = vi.fn();
  const recovery = createSignInRecovery({ storage: () => storage, reload });
  return { recovery, reload };
}

describe("a 401 from an API call", () => {
  test("reloads the page one time, remembers it, and shows no notice", async () => {
    const storage = fakeStorage();
    const { recovery, reload } = pageLoad(storage);

    await recovery.observe(backend401());

    expect(reload).toHaveBeenCalledTimes(1);
    expect(storage.getItem(reloadedKey)).not.toBeNull();
    expect(recovery.getNotice()).toBeNull();
  });

  test("reloads for a 401 that is not Problem Details too", async () => {
    const { recovery, reload } = pageLoad(fakeStorage());

    await recovery.observe(cloudflare401());

    expect(reload).toHaveBeenCalledTimes(1);
  });

  test("reloads only once when several calls of the same page get 401", async () => {
    const { recovery, reload } = pageLoad(fakeStorage());

    await recovery.observe(backend401());
    await recovery.observe(backend401());
    await recovery.observe(cloudflare401());

    expect(reload).toHaveBeenCalledTimes(1);
    expect(recovery.getNotice()).toBeNull();
  });

  test("does not reload on other failures", async () => {
    const storage = fakeStorage();
    const { recovery, reload } = pageLoad(storage);

    for (const status of [400, 403, 404, 500, 503]) {
      await recovery.observe(
        problem(status, { status, title: "x", code: "x", traceId: "t" }),
      );
    }

    expect(reload).not.toHaveBeenCalled();
    expect(storage.getItem(reloadedKey)).toBeNull();
    expect(recovery.getNotice()).toBeNull();
  });
});

describe("a 401 on the first API call after that reload", () => {
  async function afterReload() {
    const storage = fakeStorage();
    await pageLoad(storage).recovery.observe(backend401());
    return { storage, ...pageLoad(storage) };
  }

  test("does not reload again, and shows the backend's title and detail", async () => {
    const { recovery, reload } = await afterReload();

    await recovery.observe(backend401());

    expect(reload).not.toHaveBeenCalled();
    expect(recovery.getNotice()).toEqual({
      title: "Sign-in required",
      detail: "Your sign-in could not be confirmed.",
    });
  });

  test("each further 401 is a new notice with the same text, so that a closed notice shows again (brief 040, step 5)", async () => {
    const { recovery } = await afterReload();
    const listener = vi.fn();
    recovery.subscribe(listener);

    await recovery.observe(cloudflare401());
    const first = recovery.getNotice();
    await recovery.observe(cloudflare401());

    expect(listener).toHaveBeenCalledTimes(2);
    expect(recovery.getNotice()).not.toBe(first);
    expect(recovery.getNotice()).toEqual(first);
  });

  test("shows the title alone when the Problem Details has no detail", async () => {
    const { recovery } = await afterReload();

    await recovery.observe(
      problem(401, { status: 401, title: "Sign-in required", code: "x" }),
    );

    expect(recovery.getNotice()).toEqual({ title: "Sign-in required" });
  });

  test("asks the staff member to sign in again when the 401 is not Problem Details", async () => {
    const { recovery, reload } = await afterReload();

    await recovery.observe(cloudflare401());

    expect(reload).not.toHaveBeenCalled();
    expect(recovery.getNotice()).toEqual(signInAgainNotice);
  });

  test.each([
    ["a JSON body that is not an object", "[]"],
    ["a body that is not JSON", "<html></html>"],
    ["a body without a title", '{"status":401,"detail":"d"}'],
    ["a body with an empty title", '{"title":" ","detail":"d"}'],
  ])(
    "asks the staff member to sign in again for Problem Details with %s",
    async (_, body) => {
      const { recovery } = await afterReload();

      await recovery.observe(
        new Response(body, {
          status: 401,
          headers: { "Content-Type": "application/problem+json" },
        }),
      );

      expect(recovery.getNotice()).toEqual(signInAgainNotice);
    },
  );

  test("leaves the response's body for the caller to read", async () => {
    const { recovery } = await afterReload();
    const response = backend401();

    await recovery.observe(response);

    expect(response.bodyUsed).toBe(false);
  });

  test("tells the listeners that the notice changed", async () => {
    const { recovery } = await afterReload();
    const listener = vi.fn();
    const stop = recovery.subscribe(listener);

    await recovery.observe(backend401());
    stop();
    await recovery.observe(success());

    expect(listener).toHaveBeenCalledTimes(1);
  });

  test("never reloads, however many page loads and failures follow, until a call succeeds", async () => {
    const { storage } = await afterReload();
    const reloads = vi.fn();

    for (let load = 0; load < 3; load += 1) {
      const recovery = createSignInRecovery({
        storage: () => storage,
        reload: reloads,
      });
      await recovery.observe(
        problem(503, { status: 503, title: "Internal error", code: "x" }),
      );
      await recovery.observe(backend401());
    }

    expect(reloads).not.toHaveBeenCalled();
  });
});

describe("an API call that succeeds", () => {
  test("forgets the reload, so that the next 401 reloads again", async () => {
    const storage = fakeStorage();
    await pageLoad(storage).recovery.observe(backend401());
    const { recovery, reload } = pageLoad(storage);

    await recovery.observe(success());
    await recovery.observe(backend401());

    expect(reload).toHaveBeenCalledTimes(1);
  });

  test("removes the notice", async () => {
    const storage = fakeStorage();
    await pageLoad(storage).recovery.observe(backend401());
    const { recovery } = pageLoad(storage);
    await recovery.observe(backend401());

    await recovery.observe(success());

    expect(recovery.getNotice()).toBeNull();
    expect(storage.getItem(reloadedKey)).toBeNull();
  });
});

describe("when sessionStorage cannot be used", () => {
  const refused = () => {
    throw new DOMException("The storage is not available.", "SecurityError");
  };

  test("does not reload, because the reload could not be remembered, and shows the notice", async () => {
    const reload = vi.fn();
    const recovery = createSignInRecovery({ storage: refused, reload });

    await recovery.observe(backend401());

    expect(reload).not.toHaveBeenCalled();
    expect(recovery.getNotice()).toEqual({
      title: "Sign-in required",
      detail: "Your sign-in could not be confirmed.",
    });
  });

  test("does not reload when the storage can be read but not written", async () => {
    const storage = fakeStorage();
    storage.setItem = () => {
      throw new DOMException("The quota is exceeded.", "QuotaExceededError");
    };
    const { recovery, reload } = pageLoad(storage);

    await recovery.observe(cloudflare401());

    expect(reload).not.toHaveBeenCalled();
    expect(recovery.getNotice()).toEqual(signInAgainNotice);
  });

  test("a call that succeeds still works", async () => {
    const recovery = createSignInRecovery({
      storage: refused,
      reload: vi.fn(),
    });

    await expect(recovery.observe(success())).resolves.toBeUndefined();
  });
});
