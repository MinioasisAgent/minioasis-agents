import { createApiClient } from "./client";
import { createSignInRecovery } from "./signInRecovery";

/** The application's one sign-in recovery (FE-004), over this tab's sessionStorage. */
export const signInRecovery = createSignInRecovery({
  storage: () => window.sessionStorage,
  reload: () => {
    window.location.reload();
  },
});

/** The application's one API client (FE-005). */
export const api = createApiClient({ recovery: signInRecovery });
